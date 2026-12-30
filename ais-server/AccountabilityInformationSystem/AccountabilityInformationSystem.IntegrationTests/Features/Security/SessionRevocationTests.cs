using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.ChangePassword;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Register;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.ResetPassword;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Shared.Services.Tokenizing;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

// AIS-011: changing or resetting the password ends the other sessions, so a stolen refresh token stops working.
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class SessionRevocationTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private const string Password = "K0st@123!";
    private const string NewPassword = "N3w@Passw0rd!";

    [Fact]
    public async Task ChangePassword_ShouldEndOtherSessions_AndKeepTheCurrentOne()
    {
        // Arrange
        string username = await RegisterAsync();
        Session current = await LoginAsync(username, Password);
        Session stolen = await LoginAsync(username, Password);

        // Act
        HttpResponseMessage change = await ChangePasswordAsync(current, Password, NewPassword);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(stolen)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await RefreshAsync(current)).StatusCode);
    }

    // AIS-066: the access token stops together with its session, not when it expires.
    [Fact]
    public async Task ChangePassword_ShouldStopTheAccessTokenOfOtherSessionsAtOnce()
    {
        string username = await RegisterAsync();
        Session current = await LoginAsync(username, Password);
        Session stolen = await LoginAsync(username, Password);
        Assert.Equal(HttpStatusCode.OK, await GetMeAsync(stolen.AccessToken));

        (await ChangePasswordAsync(current, Password, NewPassword)).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Unauthorized, await GetMeAsync(stolen.AccessToken));
        Assert.Equal(HttpStatusCode.OK, await GetMeAsync(current.AccessToken));
    }

    [Fact]
    public async Task Logout_ShouldStopOnlyItsOwnAccessTokenAtOnce()
    {
        string username = await RegisterAsync();
        Session left = await LoginAsync(username, Password);
        Session other = await LoginAsync(username, Password);
        Assert.Equal(HttpStatusCode.OK, await GetMeAsync(left.AccessToken));

        using HttpRequestMessage logout = new(HttpMethod.Post, Routes.Auth.Logout);
        logout.Headers.Add("Cookie", $"refreshToken={Uri.EscapeDataString(left.RefreshToken)}");
        HttpResponseMessage response = await NewClient().SendAsync(logout, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await GetMeAsync(left.AccessToken));
        Assert.Equal(HttpStatusCode.OK, await GetMeAsync(other.AccessToken));
    }

    [Fact]
    public async Task ResetPassword_ShouldStopEveryAccessTokenAtOnce()
    {
        string username = await RegisterAsync();
        Session session = await LoginAsync(username, Password);
        Assert.Equal(HttpStatusCode.OK, await GetMeAsync(session.AccessToken));
        (string userId, string code) = await CreateResetCodeAsync(username);

        HttpResponseMessage reset = await NewClient().PostAsJsonAsync(
            Routes.Auth.ResetPassword,
            new ResetPasswordRequest { UserId = userId, Code = code, NewPassword = NewPassword, ConfirmPassword = NewPassword },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await GetMeAsync(session.AccessToken));
    }

    [Fact]
    public async Task ARefreshedAccessToken_BelongsToTheSameSession()
    {
        string username = await RegisterAsync();
        Session session = await LoginAsync(username, Password);

        HttpResponseMessage refreshed = await RefreshAsync(session);

        Assert.Equal(HttpStatusCode.OK, await GetMeAsync(refreshed.GetCookieValue("accessToken")));
    }

    [Fact]
    public async Task ACorrectlySignedToken_ForASessionOfSomeoneElse_IsRefused()
    {
        string username = await RegisterAsync();
        Session session = await LoginAsync(username, Password);
        using IServiceScope scope = factory.Services.CreateScope();
        UserManager<IdentityUser> users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        string otherId = (await users.FindByNameAsync(await RegisterAsync()))!.Id;
        string sessionId = new Microsoft.IdentityModel.JsonWebTokens.JsonWebToken(session.AccessToken).GetClaim("sid").Value;
        TokenProvider tokens = scope.ServiceProvider.GetRequiredService<TokenProvider>();

        string wrongUser = tokens.Create(new AccessTokenRequest(otherId, "other", ["Admin"], sessionId)).AccessToken;
        string noSession = tokens.Create(new AccessTokenRequest(otherId, "other", ["Admin"], string.Empty)).AccessToken;

        Assert.Equal(HttpStatusCode.Unauthorized, await GetMeAsync(wrongUser));
        Assert.Equal(HttpStatusCode.Unauthorized, await GetMeAsync(noSession));
    }

    private HttpClient NewClient() => factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    private async Task<HttpStatusCode> GetMeAsync(string accessToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, "/api/identity/users/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return (await NewClient().SendAsync(request, TestContext.Current.CancellationToken)).StatusCode;
    }

    [Fact]
    public async Task ChangePassword_ShouldKeepAllSessions_WhenItFails()
    {
        // Arrange
        string username = await RegisterAsync();
        Session current = await LoginAsync(username, Password);
        Session other = await LoginAsync(username, Password);

        // Act
        HttpResponseMessage change = await ChangePasswordAsync(current, "Wr0ng@123!", NewPassword);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, change.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await RefreshAsync(other)).StatusCode);
    }

    [Fact]
    public async Task ChangePassword_ShouldNotLetTheBodyChooseWhichSessionSurvives()
    {
        // Arrange: the stolen session's token is sent in the JSON body; only the cookie may count.
        string username = await RegisterAsync();
        Session current = await LoginAsync(username, Password);
        Session stolen = await LoginAsync(username, Password);
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using HttpRequestMessage request = new(HttpMethod.Post, Routes.Auth.ChangePassword)
        {
            Content = JsonContent.Create(new
            {
                oldPassword = Password,
                newPassword = NewPassword,
                confirmPassword = NewPassword,
                currentRefreshToken = stolen.RefreshToken
            })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", current.AccessToken);

        // Act
        HttpResponseMessage change = await client.SendAsync(request, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(stolen)).StatusCode);
    }

    [Fact]
    public async Task ResetPassword_ShouldEndEverySession()
    {
        // Arrange
        string username = await RegisterAsync();
        Session first = await LoginAsync(username, Password);
        Session second = await LoginAsync(username, Password);
        (string userId, string code) = await CreateResetCodeAsync(username);

        // Act
        HttpResponseMessage reset = await factory.CreateClient().PostAsJsonAsync(
            Routes.Auth.ResetPassword,
            new ResetPasswordRequest { UserId = userId, Code = code, NewPassword = NewPassword, ConfirmPassword = NewPassword },
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(first)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(second)).StatusCode);
    }

    [Fact]
    public async Task ResetPassword_ShouldNotTouchOtherUsersSessions()
    {
        // Arrange
        string victim = await RegisterAsync();
        string bystander = await RegisterAsync();
        await LoginAsync(victim, Password);
        Session bystanderSession = await LoginAsync(bystander, Password);
        (string userId, string code) = await CreateResetCodeAsync(victim);

        // Act
        await factory.CreateClient().PostAsJsonAsync(
            Routes.Auth.ResetPassword,
            new ResetPasswordRequest { UserId = userId, Code = code, NewPassword = NewPassword, ConfirmPassword = NewPassword },
            TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, (await RefreshAsync(bystanderSession)).StatusCode);
    }

    [Fact]
    public async Task Refresh_ShouldBeRefused_ForALockedOutAccount()
    {
        // Arrange
        string username = await RegisterAsync();
        Session session = await LoginAsync(username, Password);
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            UserManager<IdentityUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            IdentityUser user = (await userManager.FindByNameAsync(username))!;
            await userManager.SetLockoutEnabledAsync(user, true);
            await userManager.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddMinutes(15));
        }

        // Act
        HttpResponseMessage response = await RefreshAsync(session);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<string> RegisterAsync()
    {
        string username = $"sess_{Guid.NewGuid():N}"[..20];
        HttpResponseMessage response = await factory.CreateClient().PostAsJsonAsync(
            Routes.Auth.Register,
            new RegisterUserRequest
            {
                Username = username,
                Email = $"{username}@example.com",
                FirstName = "Session",
                LastName = "Owner",
                Password = Password,
                ConfirmPassword = Password,
                Enable2Fa = false
            },
            TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return username;
    }

    private async Task<Session> LoginAsync(string username, string password)
    {
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        HttpResponseMessage response = await client.PostAsJsonAsync(
            Routes.Auth.Login,
            new LoginUserRequest { Username = username, Password = password },
            TestContext.Current.CancellationToken);
        response.EnsureSuccessStatusCode();
        return new Session(response.GetCookieValue("accessToken"), response.GetCookieValue("refreshToken"));
    }

    private async Task<HttpResponseMessage> ChangePasswordAsync(Session session, string oldPassword, string newPassword)
    {
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using HttpRequestMessage request = new(HttpMethod.Post, Routes.Auth.ChangePassword)
        {
            Content = JsonContent.Create(new ChangePasswordRequest(oldPassword, newPassword, newPassword, null))
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        request.Headers.Add("Cookie", $"refreshToken={Uri.EscapeDataString(session.RefreshToken)}");
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<HttpResponseMessage> RefreshAsync(Session session)
    {
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using HttpRequestMessage request = new(HttpMethod.Post, Routes.Auth.Refresh);
        request.Headers.Add("Cookie", $"refreshToken={Uri.EscapeDataString(session.RefreshToken)}");
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<(string UserId, string Code)> CreateResetCodeAsync(string username)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        UserManager<IdentityUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        IdentityUser user = (await userManager.FindByNameAsync(username))!;
        string token = await userManager.GeneratePasswordResetTokenAsync(user);
        return (user.Id, WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token)));
    }

    private sealed record Session(string AccessToken, string RefreshToken);
}
