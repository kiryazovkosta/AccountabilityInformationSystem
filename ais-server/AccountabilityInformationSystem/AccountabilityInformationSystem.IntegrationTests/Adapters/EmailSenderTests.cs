using System.Net.Http.Json;
using System.Text.Json;
using AccountabilityInformationSystem.Api.Settings;
using AccountabilityInformationSystem.Api.Shared.Services.Messaging;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace AccountabilityInformationSystem.IntegrationTests.Adapters;

/// <summary>AIS-056: the real email adapters against MailPit, the mail server used in local development.</summary>
public sealed class EmailSenderTests
{
    private const int SmtpPort = 1025;
    private const int HttpPort = 8025;
    private const string Subject = "Потвърдете имейла си";
    private const string Html = "<p>Здравей, <a href=\"https://example.com/?a=1&amp;b=2\">link</a></p>";

    [Theory]
    [InlineData(false)] // Smtp:Host and Smtp:Port
    [InlineData(true)] // the connection string that Aspire passes
    public async Task MailKit_DeliversTheMessage(bool fromConnectionString)
    {
        await using IContainer mailpit = await StartAsync();
        ushort port = mailpit.GetMappedPublicPort(SmtpPort);
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(fromConnectionString
                ? new Dictionary<string, string?> { ["ConnectionStrings:mailpit"] = $"Endpoint=smtp://127.0.0.1:{port}" }
                : [])
            .Build();
        SmtpOptions options = fromConnectionString ? Smtp(1) : Smtp(port); // port 1 must not be used

        await new MailKitEmailSender(Options.Create(options), configuration).SendEmailAsync("user@example.com", Subject, Html);

        JsonElement message = Assert.Single(await MessagesAsync(mailpit));
        Assert.Equal("ais@example.com", message.GetProperty("From").GetProperty("Address").GetString());
        Assert.Equal("user@example.com", message.GetProperty("To")[0].GetProperty("Address").GetString());
        Assert.Equal(Subject, message.GetProperty("Subject").GetString());
        using HttpClient http = new();
        JsonElement full = await http.GetFromJsonAsync<JsonElement>(
            $"{Api(mailpit)}/message/{message.GetProperty("ID").GetString()}", TestContext.Current.CancellationToken);
        Assert.Contains(Html, full.GetProperty("HTML").GetString(), StringComparison.Ordinal);
    }

    /// <summary>The production sender must never fall back to plain text, or the login would go over the wire.</summary>
    [Fact]
    public async Task Brevo_SendsNothing_WhenTheServerHasNoTls()
    {
        await using IContainer mailpit = await StartAsync();

        await Assert.ThrowsAsync<NotSupportedException>(() => BrevoSendAsync(mailpit));

        Assert.Empty(await MessagesAsync(mailpit));
    }

    [Fact]
    public async Task Brevo_SendsNothing_WhenTheCertificateIsNotTrusted()
    {
        await using IContainer mailpit = await StartAsync(selfSignedTls: true);

        await Assert.ThrowsAsync<SslHandshakeException>(() => BrevoSendAsync(mailpit));

        Assert.Empty(await MessagesAsync(mailpit));
    }

    private static Task BrevoSendAsync(IContainer mailpit) =>
        new BrevoSmtpEmailSender(Options.Create(Smtp(mailpit.GetMappedPublicPort(SmtpPort)))).SendEmailAsync("user@example.com", Subject, Html);

    private static SmtpOptions Smtp(int port) => new() { Host = "127.0.0.1", Port = port, From = "ais@example.com" };

    private static string Api(IContainer mailpit) => $"http://127.0.0.1:{mailpit.GetMappedPublicPort(HttpPort)}/api/v1";

    private static async Task<IReadOnlyList<JsonElement>> MessagesAsync(IContainer mailpit)
    {
        using HttpClient http = new();
        JsonElement list = await http.GetFromJsonAsync<JsonElement>($"{Api(mailpit)}/messages", TestContext.Current.CancellationToken);
        return [.. list.GetProperty("messages").EnumerateArray()];
    }

    private static async Task<IContainer> StartAsync(bool selfSignedTls = false)
    {
        ContainerBuilder builder = new ContainerBuilder("axllent/mailpit:v1.35.1")
            .WithEnvironment("MP_DISABLE_VERSION_CHECK", "true")
            .WithPortBinding(SmtpPort, assignRandomHostPort: true)
            .WithPortBinding(HttpPort, assignRandomHostPort: true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(HttpPort).ForPath("/readyz")));
        if (selfSignedTls)
        {
            builder = builder
                .WithEnvironment("MP_SMTP_TLS_CERT", "sans:localhost")
                .WithEnvironment("MP_SMTP_TLS_KEY", "sans:localhost");
        }

        IContainer container = builder.Build();
        await container.StartAsync(TestContext.Current.CancellationToken);
        return container;
    }
}
