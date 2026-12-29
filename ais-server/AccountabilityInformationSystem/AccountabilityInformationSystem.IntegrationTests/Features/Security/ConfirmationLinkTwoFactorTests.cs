using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>AIS-037: only a correct password gives a 2FA setup token; the confirmation link never does.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class ConfirmationLinkTwoFactorTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private const string Password = "L1st@123!";

    [Fact]
    public async Task ConfirmEmail_SaysSetupIsNeeded_ButGivesNoToken()
    {
        (string username, string url) = await UserWantingTwoFactorAsync();
        HttpClient client = factory.CreateClient();

        for (int click = 0; click < 2; click++) // the link still works a second time
        {
            HttpResponseMessage response = await client.GetAsync(url, TestContext.Current.CancellationToken);
            string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

            Assert.True(response.StatusCode == HttpStatusCode.OK, $"{username}: {body}");
            using JsonDocument json = JsonDocument.Parse(body);
            Assert.True(json.RootElement.GetProperty("requiresTwoFactorSetup").GetBoolean());
            Assert.DoesNotContain("token", body, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public async Task Login_GivesTheSetupToken_OnlyForTheRightPassword()
    {
        (string username, string url) = await UserWantingTwoFactorAsync();
        HttpClient client = factory.CreateClient();
        (await client.GetAsync(url, TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();

        HttpResponseMessage wrong = await LoginAsync(client, username, "Wr0ng@123!");
        HttpResponseMessage right = await LoginAsync(client, username, Password);

        Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, right.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await right.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.False(string.IsNullOrEmpty(json.RootElement.GetProperty("setupToken").GetString()));
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string username, string password) =>
        client.PostAsJsonAsync(Routes.Auth.Login, new LoginUserRequest { Username = username, Password = password }, TestContext.Current.CancellationToken);

    private async Task<(string Username, string Url)> UserWantingTwoFactorAsync()
    {
        string username = $"link2fa_{Guid.NewGuid():N}"[..20];
        await factory.CreateAuthenticatedClientWithout2FaAsync(username, Password);

        using IServiceScope scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Users
            .Where(u => u.Username == username)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Enable2Fa, true), TestContext.Current.CancellationToken);
        UserManager<IdentityUser> users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        IdentityUser user = (await users.FindByNameAsync(username))!;
        string code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(await users.GenerateEmailConfirmationTokenAsync(user)));
        return (username, $"/api/identity/auth/confirm-email?userId={user.Id}&code={code}");
    }
}
