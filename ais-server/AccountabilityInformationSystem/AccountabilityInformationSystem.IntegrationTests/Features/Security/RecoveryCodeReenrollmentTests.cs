using System.Net;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Register;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.TwoFactor.NewDevice;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.TwoFactor.SetupTwoFactor;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.TwoFactor.VerifyTwoFactor;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Shared.Constants;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>AIS-014: using a recovery code must not leave the account without 2FA.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class RecoveryCodeReenrollmentTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private const string Password = "K0st@123!";

    [Fact]
    public async Task AfterRecoveryCode_TwoFactorStaysOn_AndPasswordAloneGetsNoSetupToken()
    {
        HttpClient client = factory.CreateClient();
        (string username, string recoveryCode) = await RegisterWithTwoFactorAsync(client);

        HttpResponseMessage newDevice = await NewDeviceAsync(client, username, recoveryCode);
        Assert.Equal(HttpStatusCode.Accepted, newDevice.StatusCode);

        // The user stops here. An attacker who knows only the password tries to sign in.
        HttpResponseMessage passwordOnly = await client.PostAsJsonAsync(
            Routes.Auth.Login,
            new LoginUserRequest { Username = username, Password = Password },
            TestContext.Current.CancellationToken);

        Assert.True(await TwoFactorEnabledAsync(username));
        Assert.Equal(HttpStatusCode.Unauthorized, passwordOnly.StatusCode);
        string body = await passwordOnly.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain("setupToken", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ReenrollmentToken_CanSetUpTheNewAuthenticator_WhileTwoFactorIsOn()
    {
        HttpClient client = factory.CreateClient();
        (string username, string recoveryCode) = await RegisterWithTwoFactorAsync(client);
        string keyBefore = await AuthenticatorKeyAsync(username);

        HttpResponseMessage newDevice = await NewDeviceAsync(client, username, recoveryCode);
        LoginUserResponse? body = await newDevice.Content.ReadFromJsonAsync<LoginUserResponse>(TestContext.Current.CancellationToken);

        HttpResponseMessage setup = await client.PostAsJsonAsync(
            Routes.TwoFactor.Setup,
            new SetupTwoFactorRequest { SetupToken = body!.SetupToken! },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, setup.StatusCode);
        Assert.True(await TwoFactorEnabledAsync(username));
        SetupTwoFactorResponse newKey =
            (await setup.Content.ReadFromJsonAsync<SetupTwoFactorResponse>(TestContext.Current.CancellationToken))!;

        // AIS-069: nothing has changed yet, so the old authenticator still signs in.
        Assert.Equal(keyBefore, await AuthenticatorKeyAsync(username));
        Assert.Equal(
            HttpStatusCode.OK,
            (await LoginAsync(client, username, Totp.Code(keyBefore, DateTimeOffset.UtcNow))).StatusCode);

        // A code of the old authenticator does not confirm the new one.
        HttpResponseMessage wrong = await VerifyAsync(client, body.SetupToken!, Totp.Code(keyBefore, DateTimeOffset.UtcNow.AddSeconds(30)));
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(keyBefore, await AuthenticatorKeyAsync(username));

        HttpResponseMessage verify = await VerifyAsync(client, body.SetupToken!, Totp.Code(newKey.ManualEntryKey, DateTimeOffset.UtcNow.AddSeconds(30)));
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        Assert.Equal(newKey.ManualEntryKey, await AuthenticatorKeyAsync(username));
    }

    [Fact]
    public async Task PendingKey_IsStoredEncrypted_AndDoesNotSignIn()
    {
        HttpClient client = factory.CreateClient();
        (string username, string recoveryCode) = await RegisterWithTwoFactorAsync(client);
        HttpResponseMessage newDevice = await NewDeviceAsync(client, username, recoveryCode);
        LoginUserResponse? body = await newDevice.Content.ReadFromJsonAsync<LoginUserResponse>(TestContext.Current.CancellationToken);
        HttpResponseMessage setup = await client.PostAsJsonAsync(
            Routes.TwoFactor.Setup,
            new SetupTwoFactorRequest { SetupToken = body!.SetupToken! },
            TestContext.Current.CancellationToken);
        string pendingKey =
            (await setup.Content.ReadFromJsonAsync<SetupTwoFactorResponse>(TestContext.Current.CancellationToken))!.ManualEntryKey;

        HttpResponseMessage login = await LoginAsync(client, username, Totp.Code(pendingKey, DateTimeOffset.UtcNow));

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationIdentityDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>();
        string? stored = await db.UserTokens
            .Where(t => t.Name == ApplicationConstants.PendingAuthenticatorTokenKey
                && db.Users.Any(u => u.Id == t.UserId && u.UserName == username))
            .Select(t => t.Value)
            .SingleAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(stored);
        Assert.DoesNotContain(pendingKey, stored, StringComparison.Ordinal);
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string username, string code) =>
        client.PostAsJsonAsync(
            Routes.Auth.Login,
            new LoginUserRequest { Username = username, Password = Password, Code = code },
            TestContext.Current.CancellationToken);

    private static Task<HttpResponseMessage> VerifyAsync(HttpClient client, string setupToken, string code) =>
        client.PostAsJsonAsync(
            Routes.TwoFactor.Verify,
            new VerifyTwoFactorRequest { SetupToken = setupToken, Code = code },
            TestContext.Current.CancellationToken);

    private async Task<(string Username, string RecoveryCode)> RegisterWithTwoFactorAsync(HttpClient client)
    {
        string username = $"reenrol_{Guid.NewGuid():N}"[..20];
        HttpResponseMessage register = await client.PostAsJsonAsync(
            Routes.Auth.Register,
            new RegisterUserRequest
            {
                Username = username,
                Email = $"{username}@example.com",
                FirstName = "Recovery",
                LastName = "Code",
                Password = Password,
                ConfirmPassword = Password,
                Enable2Fa = false
            },
            TestContext.Current.CancellationToken);
        register.EnsureSuccessStatusCode();

        using IServiceScope scope = factory.Services.CreateScope();
        UserManager<IdentityUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        IdentityUser user = (await userManager.FindByNameAsync(username))!;
        await userManager.ResetAuthenticatorKeyAsync(user);
        string code = (await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10))!.First();
        await userManager.SetTwoFactorEnabledAsync(user, true);
        return (username, code);
    }

    private static Task<HttpResponseMessage> NewDeviceAsync(HttpClient client, string username, string recoveryCode) =>
        client.PostAsJsonAsync(
            Routes.TwoFactor.NewDevice,
            new NewDeviceRequest { Username = username, Password = Password, RecoveryCode = recoveryCode },
            TestContext.Current.CancellationToken);

    private async Task<bool> TwoFactorEnabledAsync(string username)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        UserManager<IdentityUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        return (await userManager.FindByNameAsync(username))!.TwoFactorEnabled;
    }

    private async Task<string> AuthenticatorKeyAsync(string username)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        UserManager<IdentityUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        IdentityUser user = (await userManager.FindByNameAsync(username))!;
        return (await userManager.GetAuthenticatorKeyAsync(user))!;
    }
}
