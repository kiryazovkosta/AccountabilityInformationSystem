using System.Net;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.ForgotPassword;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Register;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure.Stubs;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

// AIS-009: when the SMTP server fails, the client must not see the exception, and forgot-password must not
// tell an existing username apart from an unknown one.
[Collection(AisFailingEmailIntegrationTestCollection.Name)]
public sealed class EmailFailureDisclosureTests(AisFailingEmailWebApplicationFactory factory)
{
    private const string Password = "K0st@123!";

    [Fact]
    public async Task ForgotPassword_ShouldReturnNoContent_ForAnExistingUser_EvenWhenSendingFails()
    {
        // Arrange
        await RegisterAsync("smtpfail_forgot");

        // Act
        HttpResponseMessage response = await ForgotPasswordAsync("smtpfail_forgot");

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ForgotPassword_ShouldAnswerTheSame_ForKnownAndUnknownUsers()
    {
        // Arrange
        await RegisterAsync("smtpfail_known");

        // Act
        HttpResponseMessage known = await ForgotPasswordAsync("smtpfail_known");
        HttpResponseMessage unknown = await ForgotPasswordAsync("smtpfail_unknown");

        // Assert
        Assert.Equal(unknown.StatusCode, known.StatusCode);
        Assert.Equal(
            await unknown.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            await known.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ResendConfirmation_ShouldAnswerTheSame_WhenSendingFails()
    {
        // Arrange
        await RegisterAsync("smtpfail_resend");

        // Act: since AIS-019 resend always answers 204, so a failed send reveals nothing either
        HttpResponseMessage response = await factory.CreateClient().PostAsJsonAsync(
            "/api/identity/auth/resend-email-confirmation",
            new { email = "smtpfail_resend@example.com" },
            TestContext.Current.CancellationToken);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        AssertNoDetails(body);
    }

    [Fact]
    public async Task Register_ShouldNotExposeTheSmtpError_WhenSendingFails()
    {
        // Act
        HttpResponseMessage response = await RegisterAsync("smtpfail_register");
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        // Assert
        AssertNoDetails(body);
    }

    private static void AssertNoDetails(string body)
    {
        Assert.DoesNotContain("secret-host", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(FailingEmailSender.SecretDetail, body, StringComparison.Ordinal);
        Assert.DoesNotContain("InvalidOperationException", body, StringComparison.Ordinal);
        Assert.DoesNotContain("   at ", body, StringComparison.Ordinal);
    }

    private Task<HttpResponseMessage> RegisterAsync(string username) =>
        factory.CreateClient().PostAsJsonAsync(
            Routes.Auth.Register,
            new RegisterUserRequest
            {
                Username = username,
                Email = $"{username}@example.com",
                FirstName = "Smtp",
                LastName = "Failure",
                Password = Password,
                ConfirmPassword = Password,
                Enable2Fa = false
            },
            TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> ForgotPasswordAsync(string username) =>
        factory.CreateClient().PostAsJsonAsync(
            Routes.Auth.ForgotPassword,
            new ForgotPasswordRequest { Username = username },
            TestContext.Current.CancellationToken);
}
