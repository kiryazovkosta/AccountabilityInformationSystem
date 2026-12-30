using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.ForgotPassword;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Register;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>AIS-067, AIS-071 and AIS-095: account emails neither reveal who has an account nor flood an inbox.</summary>
[Collection(AisAuthIntegrationTestCollection.Name)]
public sealed class AccountEmailTests(AisAuthWebApplicationFactory factory) : IDisposable
{
    private const string Password = "K0st@123!";
    private readonly SlowEmailSender _emails = new();
    private WebApplicationFactory<Program>? _app;

    private WebApplicationFactory<Program> App => _app ??= factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(_emails);
        }));

    [Fact]
    public async Task ForgotPassword_AnswersBeforeTheEmailIsSent()
    {
        string username = NewName();
        await RegisterAsync(username, $"{username}@example.com");
        await App.Services.WaitForEmailsAsync();
        _emails.Delay = TimeSpan.FromSeconds(3);

        Stopwatch watch = Stopwatch.StartNew();
        HttpResponseMessage response = await ForgotAsync(username);
        watch.Stop();
        await App.Services.WaitForEmailsAsync();

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"The answer took {watch.Elapsed}.");
        Assert.Single(_emails.Sent, e => e.Subject == "AIS Password Reset" && e.To == $"{username}@example.com");
    }

    [Fact]
    public async Task ForgotPassword_SendsOneEmail_ForManyRequestsInARow()
    {
        string username = NewName();
        await RegisterAsync(username, $"{username}@example.com");

        await ForgotAsync(username);
        await ForgotAsync(username.ToUpperInvariant());
        await ForgotAsync($" {username} ");
        await App.Services.WaitForEmailsAsync();

        Assert.Single(_emails.Sent, e => e.Subject == "AIS Password Reset");
    }

    [Fact]
    public async Task Register_WithAnAddressThatIsTaken_AnswersTheSame_AndTellsOnlyTheOwner()
    {
        string owner = NewName();
        string email = $"{owner}@example.com";
        HttpResponseMessage first = await RegisterAsync(owner, email);
        await App.Services.WaitForEmailsAsync();
        string intruder = NewName();

        HttpResponseMessage second = await RegisterAsync(intruder, email.ToUpperInvariant());
        await App.Services.WaitForEmailsAsync();

        Assert.Equal(HttpStatusCode.Created, second.StatusCode);
        Assert.Equal(
            await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            await second.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        SentEmail notice = Assert.Single(_emails.Sent, e => e.Subject == "AIS You already have an account");
        Assert.Equal(email, notice.To);
        Assert.Contains(owner, notice.Body, StringComparison.Ordinal);
        Assert.DoesNotContain(intruder, notice.Body, StringComparison.Ordinal);

        using IServiceScope scope = App.Services.CreateScope();
        Assert.Null(await scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>().FindByNameAsync(intruder));
        Assert.False(await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Users
            .AnyAsync(u => u.Username == intruder, TestContext.Current.CancellationToken));
    }

    private static string NewName() => $"mail_{Guid.NewGuid():N}"[..20];

    private Task<HttpResponseMessage> ForgotAsync(string username) =>
        App.CreateClient().PostAsJsonAsync(
            Routes.Auth.ForgotPassword,
            new ForgotPasswordRequest { Username = username },
            TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> RegisterAsync(string username, string email) =>
        App.CreateClient().PostAsJsonAsync(
            Routes.Auth.Register,
            new RegisterUserRequest
            {
                Username = username,
                Email = email,
                FirstName = "Mail",
                LastName = "Owner",
                Password = Password,
                ConfirmPassword = Password,
                Enable2Fa = false
            },
            TestContext.Current.CancellationToken);

    public void Dispose() => _app?.Dispose();

    private sealed record SentEmail(string To, string Subject, string Body);

    private sealed class SlowEmailSender : IEmailSender
    {
        private readonly System.Collections.Concurrent.ConcurrentQueue<SentEmail> _sent = new();

        public TimeSpan Delay { get; set; }

        public IReadOnlyList<SentEmail> Sent => [.. _sent];

        public async Task SendEmailAsync(string email, string subject, string htmlMessage)
        {
            await Task.Delay(Delay);
            _sent.Enqueue(new SentEmail(email, subject, htmlMessage));
        }
    }
}
