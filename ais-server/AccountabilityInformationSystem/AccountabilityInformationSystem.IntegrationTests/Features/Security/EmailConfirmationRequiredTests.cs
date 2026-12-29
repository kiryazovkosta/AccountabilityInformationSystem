using System.Net;
using System.Net.Http.Json;
using System.Text;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Register;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

// AIS-005: SignIn.RequireConfirmedEmail is on, so an account must confirm its email before it can sign in.
// Runs on the factory that keeps RequireConfirmedEmail = true (the production setting).
[Collection(AisAuthIntegrationTestCollection.Name)]
public sealed class EmailConfirmationRequiredTests(AisAuthWebApplicationFactory factory)
{
    private const string Password = "K0st@123!";

    [Fact]
    public async Task Login_ShouldReturnForbidden_WhenTheEmailIsNotConfirmed()
    {
        // Arrange
        const string username = "unconfirmed_login";
        await RegisterAsync(username);

        // Act
        HttpResponseMessage response = await LoginAsync(username, Password);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
        Assert.Equal(LoginUserRequestHandler.EmailNotConfirmedMessage, problem!.Detail);
    }

    [Fact]
    public async Task Login_ShouldNotIssueTokens_WhenTheEmailIsNotConfirmed()
    {
        // Arrange
        const string username = "unconfirmed_tokens";
        await RegisterAsync(username);

        // Act
        HttpResponseMessage response = await LoginAsync(username, Password);

        // Assert
        bool hasAuthCookie = response.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? cookies)
            && cookies.Any(cookie =>
                cookie.StartsWith("accessToken=", StringComparison.Ordinal) ||
                cookie.StartsWith("refreshToken=", StringComparison.Ordinal));
        Assert.False(hasAuthCookie);
    }

    [Fact]
    public async Task Login_ShouldNotRevealAnUnconfirmedAccount_ToSomeoneWithoutThePassword()
    {
        // Arrange
        const string username = "unconfirmed_wrongpwd";
        await RegisterAsync(username);

        // Act
        HttpResponseMessage response = await LoginAsync(username, "Wr0ng@123!");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
        Assert.Equal(LoginUserRequestHandler.InvalidCredentialsMessage, problem!.Detail);
    }

    [Fact]
    public async Task Login_ShouldSucceed_AfterTheEmailIsConfirmedThroughTheLink()
    {
        // Arrange
        const string username = "confirmed_login";
        await RegisterAsync(username);
        Assert.Equal(HttpStatusCode.Forbidden, (await LoginAsync(username, Password)).StatusCode);
        HttpResponseMessage confirm = await ConfirmThroughEndpointAsync(username);
        Assert.True(confirm.IsSuccessStatusCode, $"confirm-email returned {(int)confirm.StatusCode}");

        // Act
        HttpResponseMessage response = await LoginAsync(username, Password);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task UnconfirmedAccount_ShouldNotReachProtectedEndpoints()
    {
        // Arrange
        const string username = "unconfirmed_protected";
        await RegisterAsync(username);
        HttpClient client = factory.CreateClient();
        await client.PostAsJsonAsync(
            Routes.Auth.Login,
            new LoginUserRequest { Username = username, Password = Password },
            TestContext.Current.CancellationToken);

        // Act
        HttpResponseMessage response = await client.GetAsync(Routes.WarrantyRecords.Base, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task RegisterAsync(string username)
    {
        HttpResponseMessage response = await factory.CreateClient().PostAsJsonAsync(
            Routes.Auth.Register,
            new RegisterUserRequest
            {
                Username = username,
                Email = $"{username}@example.com",
                FirstName = "Email",
                LastName = "Check",
                Password = Password,
                ConfirmPassword = Password,
                Enable2Fa = false
            },
            TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
    }

    private Task<HttpResponseMessage> LoginAsync(string username, string password) =>
        factory.CreateClient().PostAsJsonAsync(
            Routes.Auth.Login,
            new LoginUserRequest { Username = username, Password = password },
            TestContext.Current.CancellationToken);

    private async Task<HttpResponseMessage> ConfirmThroughEndpointAsync(string username)
    {
        string userId;
        string code;
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            UserManager<IdentityUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            IdentityUser user = (await userManager.FindByNameAsync(username))!;
            userId = user.Id;
            string token = await userManager.GenerateEmailConfirmationTokenAsync(user);
            code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
        }

        return await factory.CreateClient().GetAsync(
            $"/api/identity/auth/confirm-email?userId={Uri.EscapeDataString(userId)}&code={Uri.EscapeDataString(code)}",
            TestContext.Current.CancellationToken);
    }
}
