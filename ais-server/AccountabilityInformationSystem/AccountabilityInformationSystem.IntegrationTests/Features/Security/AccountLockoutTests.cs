using System.Net;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.ChangePassword;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

// AIS-004: five wrong passwords in a row lock the account for 15 minutes, even for the right password.
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class AccountLockoutTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private const string Password = "K0st@123!";
    private const string WrongPassword = "Wr0ng@123!";
    private const int MaxFailedAttempts = 5;

    [Fact]
    public async Task Login_ShouldRefuseTheRightPassword_AfterFiveWrongOnes()
    {
        // Arrange
        const string username = "lockout_login";
        await factory.CreateAuthenticatedClientWithout2FaAsync(username, Password);
        HttpClient client = factory.CreateClient();
        for (int attempt = 0; attempt < MaxFailedAttempts; attempt++)
        {
            await LoginAsync(client, username, WrongPassword);
        }

        // Act
        HttpResponseMessage response = await LoginAsync(client, username, Password);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
        Assert.Equal(AccountLockoutExtensions.LockedOutMessage, problem!.Detail);
        Assert.False(response.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? cookies)
            && cookies.Any(cookie => cookie.StartsWith("accessToken=", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Login_ShouldStillWork_AfterFourWrongPasswords()
    {
        // Arrange
        const string username = "lockout_four";
        await factory.CreateAuthenticatedClientWithout2FaAsync(username, Password);
        HttpClient client = factory.CreateClient();
        for (int attempt = 0; attempt < MaxFailedAttempts - 1; attempt++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client, username, WrongPassword)).StatusCode);
        }

        // Act
        HttpResponseMessage response = await LoginAsync(client, username, Password);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Login_ShouldResetTheCount_AfterASuccessfulSignIn()
    {
        // Arrange
        const string username = "lockout_reset";
        await factory.CreateAuthenticatedClientWithout2FaAsync(username, Password);
        HttpClient client = factory.CreateClient();
        for (int attempt = 0; attempt < MaxFailedAttempts - 1; attempt++)
        {
            await LoginAsync(client, username, WrongPassword);
        }

        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client, username, Password)).StatusCode);
        for (int attempt = 0; attempt < MaxFailedAttempts - 1; attempt++)
        {
            await LoginAsync(client, username, WrongPassword);
        }

        // Act
        HttpResponseMessage response = await LoginAsync(client, username, Password);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Lockout_ShouldOnlyAffectTheGuessedAccount()
    {
        // Arrange
        const string victim = "lockout_victim";
        const string bystander = "lockout_bystander";
        await factory.CreateAuthenticatedClientWithout2FaAsync(victim, Password);
        await factory.CreateAuthenticatedClientWithout2FaAsync(bystander, Password);
        HttpClient client = factory.CreateClient();
        for (int attempt = 0; attempt < MaxFailedAttempts; attempt++)
        {
            await LoginAsync(client, victim, WrongPassword);
        }

        // Act
        HttpResponseMessage response = await LoginAsync(client, bystander, Password);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Lockout_ShouldBeStoredOnTheIdentityUser()
    {
        // Arrange
        const string username = "lockout_stored";
        await factory.CreateAuthenticatedClientWithout2FaAsync(username, Password);
        HttpClient client = factory.CreateClient();

        // Act
        for (int attempt = 0; attempt < MaxFailedAttempts; attempt++)
        {
            await LoginAsync(client, username, WrongPassword);
        }

        // Assert
        using IServiceScope scope = factory.Services.CreateScope();
        UserManager<IdentityUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        IdentityUser user = (await userManager.FindByNameAsync(username))!;
        Assert.True(await userManager.IsLockedOutAsync(user));
        DateTimeOffset lockoutEnd = Assert.NotNull(await userManager.GetLockoutEndDateAsync(user));
        Assert.InRange(lockoutEnd - DateTimeOffset.UtcNow, TimeSpan.FromMinutes(14), TimeSpan.FromMinutes(16));
    }

    [Fact]
    public async Task UnknownUser_ShouldGetTheSameAnswer_AsAWrongPassword()
    {
        // Arrange
        HttpClient client = factory.CreateClient();

        // Act
        HttpResponseMessage response = await LoginAsync(client, "lockout_nobody", WrongPassword);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
        Assert.Equal(LoginUserRequestHandler.InvalidCredentialsMessage, problem!.Detail);
    }

    [Fact]
    public async Task ChangePassword_ShouldCountAWrongCurrentPassword_TowardsTheLockout()
    {
        // Arrange
        const string username = "lockout_changepwd";
        HttpClient client = await factory.CreateAuthenticatedClientWithout2FaAsync(username, Password);
        ChangePasswordRequest wrong = new(WrongPassword, "N3w@Passw0rd!", "N3w@Passw0rd!", null);
        for (int attempt = 0; attempt < MaxFailedAttempts - 1; attempt++)
        {
            HttpResponseMessage mismatch = await client.PostAsJsonAsync(Routes.Auth.ChangePassword, wrong, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);
        }

        // Act
        HttpResponseMessage response = await client.PostAsJsonAsync(Routes.Auth.ChangePassword, wrong, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(factory.CreateClient(), username, Password)).StatusCode);
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string username, string password) =>
        client.PostAsJsonAsync(
            Routes.Auth.Login,
            new LoginUserRequest { Username = username, Password = password },
            TestContext.Current.CancellationToken);
}
