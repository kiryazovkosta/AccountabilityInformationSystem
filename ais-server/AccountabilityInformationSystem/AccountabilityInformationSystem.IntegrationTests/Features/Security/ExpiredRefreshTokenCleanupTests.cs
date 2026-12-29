using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>AIS-045: signing in removes the user's own expired sessions and nothing else.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class ExpiredRefreshTokenCleanupTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private const string Password = "L1st@123!";

    [Fact]
    public async Task Login_RemovesOnlyTheUsersExpiredTokens()
    {
        string user = await RegisterAsync();
        string other = await RegisterAsync();
        await AddTokenAsync(user, "expired-1", TimeSpan.FromDays(-3));
        await AddTokenAsync(user, "expired-2", TimeSpan.FromMinutes(-1));
        await AddTokenAsync(user, "live", TimeSpan.FromDays(3));
        await AddTokenAsync(other, "expired-other", TimeSpan.FromDays(-3));
        int before = (await TokensAsync(user)).Count;

        HttpResponseMessage login = await factory.CreateClient().PostAsJsonAsync(
            Routes.Auth.Login,
            new LoginUserRequest { Username = user, Password = Password },
            TestContext.Current.CancellationToken);

        login.EnsureSuccessStatusCode();
        List<string> after = await TokensAsync(user);
        Assert.Equal(before - 2 + 1, after.Count); // two expired ones gone, one new session
        Assert.Contains(Name(user, "live"), after);
        Assert.DoesNotContain(Name(user, "expired-1"), after);
        Assert.DoesNotContain(Name(user, "expired-2"), after);
        Assert.Contains(Name(other, "expired-other"), await TokensAsync(other));
    }

    private async Task<string> RegisterAsync()
    {
        string username = $"clean_{Guid.NewGuid():N}"[..20];
        await factory.CreateAuthenticatedClientWithout2FaAsync(username, Password);
        return username;
    }

    private static string Name(string username, string token) => $"{username}-{token}";

    private async Task AddTokenAsync(string username, string token, TimeSpan expiresIn)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationIdentityDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>();
        string userId = await db.Users.Where(u => u.UserName == username).Select(u => u.Id).SingleAsync(TestContext.Current.CancellationToken);
        db.RefreshTokens.Add(new RefreshToken
        {
            Id = $"rt_{Guid.CreateVersion7()}",
            UserId = userId,
            Token = Name(username, token),
            SessionStartedAt = DateTime.UtcNow.AddDays(-5),
            ExpiresAt = DateTime.UtcNow.Add(expiresIn)
        });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task<List<string>> TokensAsync(string username)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationIdentityDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>();
        return await db.RefreshTokens.Where(t => t.User.UserName == username).Select(t => t.Token).ToListAsync(TestContext.Current.CancellationToken);
    }
}
