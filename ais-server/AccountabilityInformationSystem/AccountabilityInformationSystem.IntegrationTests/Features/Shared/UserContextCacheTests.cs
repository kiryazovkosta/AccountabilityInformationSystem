using System.Security.Claims;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Shared.Services.UserContexting;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Shared;

/// <summary>AIS-031: the cached current user must not go stale, leak tracking, or cache a miss.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class UserContextCacheTests(AisWithAutoEmailConfirmWebApplicationFactory factory) : IDisposable
{
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());

    [Fact]
    public async Task MissingUser_IsNotCached()
    {
        string identityId = Guid.NewGuid().ToString();
        using IServiceScope scope = factory.Services.CreateScope();

        Assert.Null(await ContextFor(scope, identityId).GetUserAsync(TestContext.Current.CancellationToken));
        await SeedUserAsync(identityId);

        using IServiceScope next = factory.Services.CreateScope();
        User? user = await ContextFor(next, identityId).GetUserAsync(TestContext.Current.CancellationToken);
        Assert.NotNull(user);
        Assert.Equal(identityId, user.IdentityId);
    }

    [Fact]
    public async Task User_IsNotTrackedByTheRequestContext()
    {
        string identityId = Guid.NewGuid().ToString();
        await SeedUserAsync(identityId);
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        await ContextFor(scope, identityId).GetUserAsync(TestContext.Current.CancellationToken);

        Assert.Empty(db.ChangeTracker.Entries<User>());
    }

    [Fact]
    public async Task CachedUser_HasNoTwoFactorSecret_AndTheDatabaseKeepsIt()
    {
        string identityId = Guid.NewGuid().ToString();
        await SeedUserAsync(identityId, secret: "JBSWY3DPEHPK3PXP");
        using IServiceScope scope = factory.Services.CreateScope();

        User? user = await ContextFor(scope, identityId).GetUserAsync(TestContext.Current.CancellationToken);

        Assert.Null(user!.SecretKey2Fa);
        using IServiceScope check = factory.Services.CreateScope();
        ApplicationDbContext db = check.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal("JBSWY3DPEHPK3PXP", await db.Users.Where(u => u.IdentityId == identityId)
            .Select(u => u.SecretKey2Fa).SingleAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Forget_MakesTheNextRequestReadTheDatabase()
    {
        string identityId = Guid.NewGuid().ToString();
        await SeedUserAsync(identityId);
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            Assert.Equal("Before", (await ContextFor(scope, identityId).GetUserAsync(TestContext.Current.CancellationToken))!.FirstName);
        }

        await RenameAsync(identityId, "After");
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            UserContext context = ContextFor(scope, identityId);
            Assert.Equal("Before", (await context.GetUserAsync(TestContext.Current.CancellationToken))!.FirstName);
            context.Forget(identityId);
            Assert.Equal("After", (await context.GetUserAsync(TestContext.Current.CancellationToken))!.FirstName);
        }
    }

    [Fact]
    public void Entries_ExpireWithinFifteenMinutes()
    {
        Assert.True(UserContext.MaxCacheAge <= TimeSpan.FromMinutes(15));
    }

    public void Dispose() => _cache.Dispose();

    private UserContext ContextFor(IServiceScope scope, string identityId)
    {
        DefaultHttpContext http = new()
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, identityId)], "test"))
        };
        return new UserContext(
            new HttpContextAccessor { HttpContext = http },
            scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(),
            _cache);
    }

    private async Task SeedUserAsync(string identityId, string? secret = null)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        string name = $"uc_{Guid.NewGuid():N}"[..20];
        db.Users.Add(new User
        {
            Id = $"u_{Guid.NewGuid():N}",
            IdentityId = identityId,
            Username = name,
            Email = $"{name}@example.com",
            FirstName = "Before",
            LastName = "User",
            SecretKey2Fa = secret,
            CreatedBy = "system",
            CreatedAt = DateTime.UtcNow
        });
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private async Task RenameAsync(string identityId, string firstName)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Users.Where(u => u.IdentityId == identityId)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.FirstName, firstName), TestContext.Current.CancellationToken);
    }
}
