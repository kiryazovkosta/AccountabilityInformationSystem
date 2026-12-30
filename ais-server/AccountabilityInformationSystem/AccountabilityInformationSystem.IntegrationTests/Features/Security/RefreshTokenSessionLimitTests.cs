using System.Net;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Register;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Shared.Services.Tokenizing;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>AIS-012: refresh tokens have an absolute lifetime, and reuse of a rotated token ends the session.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class RefreshTokenSessionLimitTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private const string Password = "K0st@123!";

    [Fact]
    public async Task Login_StoresSessionStart_AndRefreshKeepsIt()
    {
        HttpClient client = CreateClient();
        DateTime before = DateTime.UtcNow.AddSeconds(-5);
        string token = (await RegisterAndLoginAsync(client)).GetCookieValue("refreshToken");
        RefreshToken atLogin = await FindAsync(token);

        HttpResponseMessage refresh = await SendRefreshAsync(client, token);
        Assert.Equal(HttpStatusCode.NoContent, refresh.StatusCode);
        RefreshToken afterRefresh = await FindAsync(refresh.GetCookieValue("refreshToken"));

        Assert.True(atLogin.SessionStartedAt >= before);
        Assert.Equal(atLogin.SessionStartedAt, afterRefresh.SessionStartedAt);
        Assert.Equal(RefreshTokenHasher.Hash(token), afterRefresh.PreviousToken);
        Assert.NotNull(afterRefresh.RotatedAt);
    }

    [Fact]
    public async Task Refresh_Returns401AndDeletesSession_AfterAbsoluteLifetime()
    {
        HttpClient client = CreateClient();
        string token = (await RegisterAndLoginAsync(client)).GetCookieValue("refreshToken");
        await UpdateAsync(token, rt =>
        {
            rt.SessionStartedAt = DateTime.UtcNow.AddDays(-31);
            rt.ExpiresAt = DateTime.UtcNow.AddDays(5); // still inside the sliding window
        });

        HttpResponseMessage response = await SendRefreshAsync(client, token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.False(await ExistsAsync(RefreshTokenHasher.Hash(token)));
    }

    [Fact]
    public async Task Refresh_NeverExtendsPastAbsoluteLifetime()
    {
        HttpClient client = CreateClient();
        string token = (await RegisterAndLoginAsync(client)).GetCookieValue("refreshToken");
        DateTime sessionStart = DateTime.UtcNow.AddDays(-28);
        await UpdateAsync(token, rt => rt.SessionStartedAt = sessionStart);

        HttpResponseMessage response = await SendRefreshAsync(client, token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        RefreshToken rotated = await FindAsync(response.GetCookieValue("refreshToken"));
        Assert.True(rotated.ExpiresAt <= sessionStart.AddDays(30).AddSeconds(1));
        Assert.True(rotated.ExpiresAt < DateTime.UtcNow.AddDays(3));
    }

    [Fact]
    public async Task ReusedRotatedToken_AfterGrace_EndsTheWholeSession()
    {
        HttpClient client = CreateClient();
        string stolen = (await RegisterAndLoginAsync(client)).GetCookieValue("refreshToken");
        HttpResponseMessage refresh = await SendRefreshAsync(client, stolen);
        Assert.Equal(HttpStatusCode.NoContent, refresh.StatusCode);
        string current = refresh.GetCookieValue("refreshToken");
        await UpdateAsync(current, rt => rt.RotatedAt = DateTime.UtcNow.AddMinutes(-5));

        HttpResponseMessage reuse = await SendRefreshAsync(client, stolen);
        HttpResponseMessage legit = await SendRefreshAsync(client, current);

        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, legit.StatusCode);
        Assert.False(await ExistsAsync(RefreshTokenHasher.Hash(current)));
    }

    [Fact]
    public async Task ReusedRotatedToken_WithinGrace_GetsNoNewTokens_AndTheSessionStays()
    {
        HttpClient client = CreateClient();
        string first = (await RegisterAndLoginAsync(client)).GetCookieValue("refreshToken");
        HttpResponseMessage refresh = await SendRefreshAsync(client, first);
        Assert.Equal(HttpStatusCode.NoContent, refresh.StatusCode);
        string current = refresh.GetCookieValue("refreshToken");

        HttpResponseMessage race = await SendRefreshAsync(client, first);
        HttpResponseMessage legit = await SendRefreshAsync(client, current);

        // AIS-072: the second tab is not signed out, but it (or a thief) gets no tokens either.
        Assert.Equal(HttpStatusCode.NoContent, race.StatusCode);
        Assert.False(race.Headers.Contains("Set-Cookie"));
        Assert.Equal(HttpStatusCode.NoContent, legit.StatusCode);
    }

    [Fact]
    public async Task ParallelRefreshes_WithTheSameToken_IssueOneNewToken_AndItWorks()
    {
        HttpClient client = CreateClient();
        string token = (await RegisterAndLoginAsync(client)).GetCookieValue("refreshToken");

        HttpResponseMessage[] responses = await Task.WhenAll(
            Enumerable.Range(0, 8).Select(_ => SendRefreshAsync(client, token)));

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.NoContent, r.StatusCode));
        HttpResponseMessage winner = Assert.Single(responses, r => r.Headers.Contains("Set-Cookie"));
        HttpResponseMessage next = await SendRefreshAsync(client, winner.GetCookieValue("refreshToken"));
        Assert.Equal(HttpStatusCode.NoContent, next.StatusCode);
        Assert.True(next.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task ReusedRotatedToken_WithinGrace_Returns401_ForALockedOutUser()
    {
        HttpClient client = CreateClient();
        string first = (await RegisterAndLoginAsync(client)).GetCookieValue("refreshToken");
        HttpResponseMessage refresh = await SendRefreshAsync(client, first);
        string userId = (await FindAsync(refresh.GetCookieValue("refreshToken"))).UserId;
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            ApplicationIdentityDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>();
            await db.Users.Where(u => u.Id == userId).ExecuteUpdateAsync(
                s => s.SetProperty(u => u.LockoutEnd, DateTimeOffset.UtcNow.AddMinutes(15)).SetProperty(u => u.LockoutEnabled, true),
                TestContext.Current.CancellationToken);
        }

        HttpResponseMessage reuse = await SendRefreshAsync(client, first);

        Assert.Equal(HttpStatusCode.Unauthorized, reuse.StatusCode);
    }

    private HttpClient CreateClient() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    private async Task<RefreshToken> FindAsync(string rawToken)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationIdentityDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>();
        string hash = RefreshTokenHasher.Hash(rawToken);
        return await db.RefreshTokens.AsNoTracking()
            .SingleAsync(rt => rt.Token == hash, TestContext.Current.CancellationToken);
    }

    private async Task<bool> ExistsAsync(string hash)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationIdentityDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>();
        return await db.RefreshTokens.AnyAsync(
            rt => rt.Token == hash || rt.PreviousToken == hash,
            TestContext.Current.CancellationToken);
    }

    private async Task UpdateAsync(string rawToken, Action<RefreshToken> change)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationIdentityDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>();
        string hash = RefreshTokenHasher.Hash(rawToken);
        RefreshToken token = await db.RefreshTokens.SingleAsync(rt => rt.Token == hash, TestContext.Current.CancellationToken);
        change(token);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<HttpResponseMessage> SendRefreshAsync(HttpClient client, string refreshToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, Routes.Auth.Refresh);
        request.Headers.Add("Cookie", $"refreshToken={Uri.EscapeDataString(refreshToken)}");
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<HttpResponseMessage> RegisterAndLoginAsync(HttpClient client)
    {
        string username = $"rtlimit_{Guid.NewGuid():N}"[..20];
        HttpResponseMessage register = await client.PostAsJsonAsync(
            Routes.Auth.Register,
            new RegisterUserRequest
            {
                Username = username,
                Email = $"{username}@example.com",
                FirstName = "Session",
                LastName = "Limit",
                Password = Password,
                ConfirmPassword = Password,
                Enable2Fa = false
            },
            TestContext.Current.CancellationToken);
        register.EnsureSuccessStatusCode();

        HttpResponseMessage login = await client.PostAsJsonAsync(
            Routes.Auth.Login,
            new LoginUserRequest { Username = username, Password = Password },
            TestContext.Current.CancellationToken);
        login.EnsureSuccessStatusCode();
        return login;
    }
}
