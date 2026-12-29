using System.Net;
using System.Net.Http.Json;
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

/// <summary>AIS-020: when the confirmation email cannot be sent, the account still exists and the answer says so.</summary>
[Collection(AisAuthIntegrationTestCollection.Name)]
public sealed class RegistrationEmailFailureTests(AisAuthWebApplicationFactory factory) : IDisposable
{
    private const string Password = "K0st@123!";
    private WebApplicationFactory<Program>? _app;

    private WebApplicationFactory<Program> App => _app ??= factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender, BrokenSmtpEmailSender>();
        }));

    [Fact]
    public async Task Register_Returns201_AndKeepsTheAccount_WhenEmailFails()
    {
        string username = $"regmail_{Guid.NewGuid():N}"[..20];

        HttpResponseMessage response = await RegisterAsync(username);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using IServiceScope scope = App.Services.CreateScope();
        UserManager<IdentityUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.NotNull(await userManager.FindByNameAsync(username));
        Assert.True(await db.Users.AnyAsync(u => u.Username == username, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Register_DoesNotLeakSmtpDetails_WhenEmailFails()
    {
        HttpResponseMessage response = await RegisterAsync($"regmail_{Guid.NewGuid():N}"[..20]);

        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain("smtp.internal", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RegisteringAgain_SaysTheUsernameIsTaken_NotThatTheFirstAttemptFailed()
    {
        string username = $"regmail_{Guid.NewGuid():N}"[..20];
        HttpResponseMessage first = await RegisterAsync(username);
        HttpResponseMessage second = await RegisterAsync(username);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
    }

    private Task<HttpResponseMessage> RegisterAsync(string username) =>
        App.CreateClient().PostAsJsonAsync(
            Routes.Auth.Register,
            new RegisterUserRequest
            {
                Username = username,
                Email = $"{username}@example.com",
                FirstName = "Register",
                LastName = "Mail",
                Password = Password,
                ConfirmPassword = Password,
                Enable2Fa = false
            },
            TestContext.Current.CancellationToken);

    public void Dispose() => _app?.Dispose();

    private sealed class BrokenSmtpEmailSender : IEmailSender
    {
        public Task SendEmailAsync(string email, string subject, string htmlMessage) =>
            throw new InvalidOperationException("SMTP relay smtp.internal:2525 refused the connection");
    }
}
