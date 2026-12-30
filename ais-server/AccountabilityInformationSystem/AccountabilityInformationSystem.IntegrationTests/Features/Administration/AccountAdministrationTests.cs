using System.Net;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Administration.Users.GetAll;
using AccountabilityInformationSystem.Api.Features.Administration.Users.Shared;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Administration;

/// <summary>AIS-070: an administrator can lock and unlock accounts, change roles and reset two-factor authentication.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class AccountAdministrationTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private const string Password = "K0st@123!";
    private const string Me = "/api/identity/users/me";

    [Fact]
    public async Task Lock_EndsTheSessionAtOnce_AndStopsSignIn_UntilUnlock()
    {
        (HttpClient admin, HttpClient user, UsersListResponse row) = await ArrangeAsync();
        Assert.Equal(HttpStatusCode.OK, (await user.GetAsync(Me, TestContext.Current.CancellationToken)).StatusCode);

        HttpResponseMessage locked = await PostAsync(admin, row.Id, "lock");

        Assert.Equal(HttpStatusCode.NoContent, locked.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await user.GetAsync(Me, TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(row.Username)).StatusCode);
        Assert.True((await RowAsync(admin, row.Username)).IsLocked);

        HttpResponseMessage unlocked = await PostAsync(admin, row.Id, "unlock");

        Assert.Equal(HttpStatusCode.NoContent, unlocked.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(row.Username)).StatusCode);
        Assert.False((await RowAsync(admin, row.Username)).IsLocked);
    }

    [Fact]
    public async Task ChangeRoles_ReplacesTheRoles_AndCountsAtOnce()
    {
        (HttpClient admin, HttpClient user, UsersListResponse row) = await ArrangeAsync();

        HttpResponseMessage given = await PutRolesAsync(admin, row.Id, Role.Admin, Role.FlowUser, Role.Admin);
        Assert.Equal(HttpStatusCode.NoContent, given.StatusCode);
        Assert.Equal([Role.Admin, Role.FlowUser], (await RowAsync(admin, row.Username)).Roles);

        HttpClient asAdmin = await factory.CreateAuthenticatedClientWithout2FaAsync(row.Username, Password);
        Assert.Equal(HttpStatusCode.OK, (await asAdmin.GetAsync("/api/admin/users", TestContext.Current.CancellationToken)).StatusCode);

        HttpResponseMessage taken = await PutRolesAsync(admin, row.Id, Role.Member);
        Assert.Equal(HttpStatusCode.NoContent, taken.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await asAdmin.GetAsync("/api/admin/users", TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await user.GetAsync(Me, TestContext.Current.CancellationToken)).StatusCode);
        Assert.Equal([Role.Member], (await RowAsync(admin, row.Username)).Roles);
    }

    [Theory]
    [InlineData]
    [InlineData("Owner")]
    [InlineData("Member", "admin")]
    public async Task ChangeRoles_RefusesNoneAndUnknownRoles(params string[] roles)
    {
        (HttpClient admin, _, UsersListResponse row) = await ArrangeAsync();

        HttpResponseMessage response = await PutRolesAsync(admin, row.Id, roles);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([Role.Member], (await RowAsync(admin, row.Username)).Roles);
    }

    [Fact]
    public async Task ResetTwoFactor_LetsTheUserSignInWithThePasswordAgain()
    {
        (HttpClient admin, _, UsersListResponse row) = await ArrangeAsync();
        string? oldKey;
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            UserManager<IdentityUser> users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            IdentityUser account = (await users.FindByNameAsync(row.Username))!;
            await users.ResetAuthenticatorKeyAsync(account);
            await users.SetTwoFactorEnabledAsync(account, true);
            oldKey = await users.GetAuthenticatorKeyAsync(account);
        }

        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(row.Username)).StatusCode);

        HttpResponseMessage reset = await PostAsync(admin, row.Id, "reset-two-factor");

        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(row.Username)).StatusCode);
        using IServiceScope after = factory.Services.CreateScope();
        UserManager<IdentityUser> usersAfter = after.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        Assert.NotEqual(oldKey, await usersAfter.GetAuthenticatorKeyAsync((await usersAfter.FindByNameAsync(row.Username))!));
    }

    [Fact]
    public async Task AnAdministrator_CannotChangeTheOwnAccount()
    {
        (HttpClient admin, _, _) = await ArrangeAsync();
        UsersListResponse self = await RowAsync(admin, _adminName);

        HttpResponseMessage[] responses =
        [
            await PostAsync(admin, self.Id, "lock"),
            await PostAsync(admin, self.Id, "reset-two-factor"),
            await PutRolesAsync(admin, self.Id, Role.Member)
        ];

        foreach (HttpResponseMessage response in responses)
        {
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.Contains(
                AccountAdministration.OwnAccountMessage,
                await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
                StringComparison.Ordinal);
        }

        Assert.Contains(Role.Admin, (await RowAsync(admin, _adminName)).Roles);
    }

    private string _adminName = string.Empty;

    private async Task<(HttpClient Admin, HttpClient User, UsersListResponse Row)> ArrangeAsync()
    {
        string suffix = Guid.NewGuid().ToString("N")[..8];
        _adminName = $"aa_admin_{suffix}";
        HttpClient admin = await factory.CreateAuthenticatedClientInRoleAsync(Role.Admin, _adminName, Password);
        HttpClient user = await factory.CreateAuthenticatedClientWithout2FaAsync($"aa_user_{suffix}", Password);
        return (admin, user, await RowAsync(admin, $"aa_user_{suffix}"));
    }

    private static async Task<UsersListResponse> RowAsync(HttpClient admin, string username) =>
        (await admin.GetFromJsonAsync<List<UsersListResponse>>("/api/admin/users", TestContext.Current.CancellationToken))!
            .Single(u => u.Username == username);

    private static Task<HttpResponseMessage> PostAsync(HttpClient admin, string id, string action) =>
        admin.PostAsync($"/api/admin/users/{id}/{action}", content: null, TestContext.Current.CancellationToken);

    private static Task<HttpResponseMessage> PutRolesAsync(HttpClient admin, string id, params string[] roles) =>
        admin.PutAsJsonAsync($"/api/admin/users/{id}/roles", new { roles }, TestContext.Current.CancellationToken);

    private Task<HttpResponseMessage> LoginAsync(string username) =>
        factory.CreateClient().PostAsJsonAsync(
            Routes.Auth.Login,
            new LoginUserRequest { Username = username, Password = Password },
            TestContext.Current.CancellationToken);
}
