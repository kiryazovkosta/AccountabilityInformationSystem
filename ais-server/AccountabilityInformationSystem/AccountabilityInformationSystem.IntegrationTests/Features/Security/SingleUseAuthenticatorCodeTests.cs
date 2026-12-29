using System.Net;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.ChangePassword;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>AIS-038: an authenticator code works once, on every endpoint that asks for one.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class SingleUseAuthenticatorCodeTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private const string Password = "L1st@123!";

    [Fact]
    public async Task Login_RefusesAUsedCode_AndAcceptsTheNextOne()
    {
        (_, string username, string key) = await UserWithTwoFactorAsync();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        HttpResponseMessage first = await LoginAsync(username, Totp.Code(key, now));
        HttpResponseMessage replay = await LoginAsync(username, Totp.Code(key, now));
        HttpResponseMessage older = await LoginAsync(username, Totp.Code(key, now.AddSeconds(-30)));
        HttpResponseMessage next = await LoginAsync(username, Totp.Code(key, now.AddSeconds(30)));

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, older.StatusCode);
        Assert.Equal(HttpStatusCode.OK, next.StatusCode);
    }

    [Fact]
    public async Task ACodeUsedToLogIn_CannotChangeThePassword()
    {
        (HttpClient client, string username, string key) = await UserWithTwoFactorAsync();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        (await LoginAsync(username, Totp.Code(key, now))).EnsureSuccessStatusCode();
        const string newPassword = "N3w@Passw0rd!";

        HttpResponseMessage replay = await client.PostAsJsonAsync(
            Routes.Auth.ChangePassword,
            new ChangePasswordRequest(Password, newPassword, newPassword, Totp.Code(key, now)),
            TestContext.Current.CancellationToken);
        HttpResponseMessage fresh = await client.PostAsJsonAsync(
            Routes.Auth.ChangePassword,
            new ChangePasswordRequest(Password, newPassword, newPassword, Totp.Code(key, now.AddSeconds(30))),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Contains("already used", await replay.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NoContent, fresh.StatusCode);
    }

    [Theory]
    [InlineData(false)] // the user's first code ever: the row is inserted
    [InlineData(true)] // later codes: the row is updated
    public async Task OfParallelChecksWithTheSameCode_OnlyOneSucceeds(bool usedBefore)
    {
        (_, string username, string key) = await UserWithTwoFactorAsync();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (usedBefore)
        {
            Assert.True(await VerifyAsync(username, Totp.Code(key, now)));
        }

        string code = Totp.Code(key, now.AddSeconds(30));
        bool[] results = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => VerifyAsync(username, code)));

        Assert.Single(results, accepted => accepted);
    }

    [Fact]
    public async Task OneUsersCode_DoesNotAffectAnotherUser()
    {
        (_, string firstUser, string firstKey) = await UserWithTwoFactorAsync();
        (_, string secondUser, string secondKey) = await UserWithTwoFactorAsync();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        Assert.True(await VerifyAsync(firstUser, Totp.Code(firstKey, now)));
        Assert.True(await VerifyAsync(secondUser, Totp.Code(secondKey, now)));
    }

    private Task<HttpResponseMessage> LoginAsync(string username, string code) =>
        factory.CreateClient().PostAsJsonAsync(
            Routes.Auth.Login,
            new LoginUserRequest { Username = username, Password = Password, Code = code },
            TestContext.Current.CancellationToken);

    private async Task<bool> VerifyAsync(string username, string code)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        UserManager<IdentityUser> users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        IdentityUser user = (await users.FindByNameAsync(username))!;
        return await users.VerifyTwoFactorTokenAsync(user, users.Options.Tokens.AuthenticatorTokenProvider, code);
    }

    private async Task<(HttpClient Client, string Username, string Key)> UserWithTwoFactorAsync()
    {
        string username = $"totp_{Guid.NewGuid():N}"[..20];
        HttpClient client = await factory.CreateAuthenticatedClientWithout2FaAsync(username, Password);

        using IServiceScope scope = factory.Services.CreateScope();
        UserManager<IdentityUser> users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        IdentityUser user = (await users.FindByNameAsync(username))!;
        await users.ResetAuthenticatorKeyAsync(user);
        await users.SetTwoFactorEnabledAsync(user, true);
        return (client, username, (await users.GetAuthenticatorKeyAsync(user))!);
    }
}
