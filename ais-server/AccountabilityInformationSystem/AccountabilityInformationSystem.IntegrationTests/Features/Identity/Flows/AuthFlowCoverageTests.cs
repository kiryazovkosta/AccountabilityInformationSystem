using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.ChangePassword;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Register;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Identity.Flows;

/// <summary>AIS-026: confirm email, users/me, the admin user list and the 2FA branches of login and change password.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class AuthFlowCoverageTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private const string Password = "K0st@123!";
    private const string ConfirmEmail = "/api/identity/auth/confirm-email";
    private const string Me = "/api/identity/users/me";
    private const string AdminUsers = "/api/admin/users";

    [Fact]
    public async Task ConfirmEmail_WithAValidCode_ConfirmsTheAccount()
    {
        HttpClient client = factory.CreateClient();
        string username = await RegisterAsync(client);
        (string userId, string token) = await ConfirmationTokenAsync(username);
        string code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

        HttpResponseMessage response = await client.GetAsync(
            $"{ConfirmEmail}?userId={userId}&code={code}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(await EmailConfirmedAsync(username));
    }

    [Fact]
    public async Task ConfirmEmail_WithAWrongCode_Returns400_AndLeavesTheAccountUnconfirmed()
    {
        HttpClient client = factory.CreateClient();
        string username = await RegisterAsync(client);
        (string userId, _) = await ConfirmationTokenAsync(username);
        string wrong = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes("not-the-token"));

        HttpResponseMessage response = await client.GetAsync(
            $"{ConfirmEmail}?userId={userId}&code={wrong}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False(await EmailConfirmedAsync(username));
    }

    [Fact]
    public async Task ConfirmEmail_ForAnUnknownUser_Returns404()
    {
        HttpResponseMessage response = await factory.CreateClient().GetAsync(
            $"{ConfirmEmail}?userId={Guid.NewGuid()}&code=abc", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Me_ReturnsTheSignedInUser()
    {
        HttpClient client = await factory.CreateAuthenticatedClientWithout2FaAsync("meuser");

        HttpResponseMessage response = await client.GetAsync(Me, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("meuser", body.RootElement.GetProperty("username").GetString());
        Assert.Contains("Member", body.RootElement.GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
    }

    [Fact]
    public async Task Me_RequiresSignIn()
    {
        HttpResponseMessage response = await factory.CreateClient().GetAsync(Me, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AdminUserList_IsForAdminsOnly()
    {
        HttpClient member = await factory.CreateAuthenticatedClientWithout2FaAsync("plainmember");
        HttpClient admin = await factory.CreateAuthenticatedClientInRoleAsync(Role.Admin, "useradmin");

        HttpResponseMessage asMember = await member.GetAsync(AdminUsers, TestContext.Current.CancellationToken);
        HttpResponseMessage asAdmin = await admin.GetAsync(AdminUsers, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Forbidden, asMember.StatusCode);
        Assert.Equal(HttpStatusCode.OK, asAdmin.StatusCode);
        string body = await asAdmin.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Contains("plainmember", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Login_WithTwoFactor_SucceedsWithTheCurrentAuthenticatorCode()
    {
        HttpClient client = factory.CreateClient();
        string username = await RegisterAsync(client);
        string key = await EnableTwoFactorAsync(username);

        HttpResponseMessage response = await client.PostAsJsonAsync(
            Routes.Auth.Login,
            new LoginUserRequest { Username = username, Password = Password, Code = Totp.Code(key, DateTimeOffset.UtcNow) },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(string.IsNullOrEmpty(response.GetCookieValue("accessToken")));
    }

    [Fact]
    public async Task ChangePassword_WithTwoFactor_NeedsTheCode()
    {
        HttpClient client = factory.CreateClient();
        string username = await RegisterAsync(client);
        string key = await EnableTwoFactorAsync(username);
        HttpResponseMessage login = await client.PostAsJsonAsync(
            Routes.Auth.Login,
            new LoginUserRequest { Username = username, Password = Password, Code = Totp.Code(key, DateTimeOffset.UtcNow) },
            TestContext.Current.CancellationToken);
        login.EnsureSuccessStatusCode();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.GetCookieValue("accessToken"));
        HttpResponseMessage me = await client.GetAsync(Me, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode); // the session is valid, so a 401 below comes from the 2FA check
        const string newPassword = "N3w@Passw0rd!";

        HttpResponseMessage withoutCode = await client.PostAsJsonAsync(
            Routes.Auth.ChangePassword, new ChangePasswordRequest(Password, newPassword, newPassword, null), TestContext.Current.CancellationToken);
        HttpResponseMessage withCode = await client.PostAsJsonAsync(
            Routes.Auth.ChangePassword,
            // The next code: the login above already used the current one (codes are single use since AIS-038).
            new ChangePasswordRequest(Password, newPassword, newPassword, Totp.Code(key, DateTimeOffset.UtcNow.AddSeconds(30))),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, withoutCode.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, withCode.StatusCode);
    }

    private async Task<string> RegisterAsync(HttpClient client)
    {
        string username = $"flow_{Guid.NewGuid():N}"[..20];
        HttpResponseMessage register = await client.PostAsJsonAsync(
            Routes.Auth.Register,
            new RegisterUserRequest
            {
                Username = username,
                Email = $"{username}@example.com",
                FirstName = "Auth",
                LastName = "Flow",
                Password = Password,
                ConfirmPassword = Password,
                Enable2Fa = false
            },
            TestContext.Current.CancellationToken);
        register.EnsureSuccessStatusCode();
        return username;
    }

    private async Task<(string UserId, string Token)> ConfirmationTokenAsync(string username)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        UserManager<IdentityUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        IdentityUser user = (await userManager.FindByNameAsync(username))!;
        return (user.Id, await userManager.GenerateEmailConfirmationTokenAsync(user));
    }

    private async Task<bool> EmailConfirmedAsync(string username)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        UserManager<IdentityUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        return (await userManager.FindByNameAsync(username))!.EmailConfirmed;
    }

    private async Task<string> EnableTwoFactorAsync(string username)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        UserManager<IdentityUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        IdentityUser user = (await userManager.FindByNameAsync(username))!;
        await userManager.ResetAuthenticatorKeyAsync(user);
        await userManager.SetTwoFactorEnabledAsync(user, true);
        return (await userManager.GetAuthenticatorKeyAsync(user))!;
    }
}
