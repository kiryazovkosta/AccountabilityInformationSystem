using System.Net;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Register;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure.Stubs;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>AIS-019: resend confirmation never tells whether an account exists and cannot flood an inbox.</summary>
[Collection(AisAuthIntegrationTestCollection.Name)]
public sealed class ResendConfirmationDisclosureTests(AisAuthWebApplicationFactory factory) : IDisposable
{
    private const string Password = "K0st@123!";
    private readonly RecordingEmailSender _emails = new();
    private WebApplicationFactory<Program>? _app;

    private WebApplicationFactory<Program> App => _app ??= factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(_emails);
        }));

    [Fact]
    public async Task UnknownEmail_Gets204_AndNoMail()
    {
        string email = $"nobody_{Guid.NewGuid():N}@example.com";

        HttpResponseMessage response = await ResendAsync(email);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0, _emails.CountFor(email));
    }

    [Fact]
    public async Task UnconfirmedAccount_Gets204_AndOneMail()
    {
        string email = await RegisterAsync();
        int afterRegister = _emails.CountFor(email);

        HttpResponseMessage response = await ResendAsync(email);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(afterRegister + 1, _emails.CountFor(email));
    }

    [Fact]
    public async Task ConfirmedAccount_Gets204_AndNoMail()
    {
        string email = await RegisterAsync();
        using (IServiceScope scope = App.Services.CreateScope())
        {
            UserManager<IdentityUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            IdentityUser user = (await userManager.FindByEmailAsync(email))!;
            string token = await userManager.GenerateEmailConfirmationTokenAsync(user);
            await userManager.ConfirmEmailAsync(user, token);
        }

        int before = _emails.CountFor(email);
        HttpResponseMessage response = await ResendAsync(email);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(before, _emails.CountFor(email));
    }

    [Fact]
    public async Task SecondRequestWithinCooldown_SendsNoSecondMail()
    {
        string email = await RegisterAsync();
        int afterRegister = _emails.CountFor(email);

        HttpResponseMessage first = await ResendAsync(email);
        HttpResponseMessage second = await ResendAsync(email.ToUpperInvariant());

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        Assert.Equal(afterRegister + 1, _emails.CountFor(email));
    }

    [Fact]
    public async Task EmailInQueryString_IsNotAccepted()
    {
        HttpClient client = App.CreateClient();

        HttpResponseMessage response = await client.GetAsync(
            $"{Routes.Auth.ResendEmailConfirmation}?email=someone@example.com",
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    private async Task<HttpResponseMessage> ResendAsync(string email)
    {
        HttpClient client = App.CreateClient();
        HttpResponseMessage response = await client.PostAsJsonAsync(
            Routes.Auth.ResendEmailConfirmation,
            new { email },
            TestContext.Current.CancellationToken);
        await App.Services.WaitForEmailsAsync();
        return response;
    }

    private async Task<string> RegisterAsync()
    {
        string username = $"resend_{Guid.NewGuid():N}"[..20];
        string email = $"{username}@example.com";
        HttpClient client = App.CreateClient();
        HttpResponseMessage register = await client.PostAsJsonAsync(
            Routes.Auth.Register,
            new RegisterUserRequest
            {
                Username = username,
                Email = email,
                FirstName = "Resend",
                LastName = "Confirmation",
                Password = Password,
                ConfirmPassword = Password,
                Enable2Fa = false
            },
            TestContext.Current.CancellationToken);
        register.EnsureSuccessStatusCode();
        await App.Services.WaitForEmailsAsync();
        return email;
    }

    public void Dispose() => _app?.Dispose();
}
