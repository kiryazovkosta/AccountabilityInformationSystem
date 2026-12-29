using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Shared.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace AccountabilityInformationSystem.Api.Shared.Services.UserContexting;

/// <summary>
/// The application user behind the current request, cached per identity id.
/// The cached copy is read without tracking and without the 2FA secret, a missing user is never
/// cached, and an entry lives at most <see cref="MaxCacheAge"/>, so changes to the user show up
/// soon even without <see cref="Forget"/>. Code that changes a user should still call
/// <see cref="Forget"/> so the next request reads it again.
/// </summary>
public sealed class UserContext (
    IHttpContextAccessor httpContextAccessor,
    ApplicationDbContext applicationDbContext,
    IMemoryCache memoryCache)
{
    private const string CacheKeyPrefix = "users:id:";
    private static readonly TimeSpan SlidingCacheAge = TimeSpan.FromMinutes(5);
    internal static readonly TimeSpan MaxCacheAge = TimeSpan.FromMinutes(15);

    public async Task<User?> GetUserAsync(CancellationToken cancellationToken = default)
    {
        string? identityId = httpContextAccessor.HttpContext?.User.GetIdentityId();
        if (string.IsNullOrWhiteSpace(identityId))
        {
            return null;
        }

        string cacheKey = CacheKey(identityId);
        if (memoryCache.TryGetValue(cacheKey, out User? cached) && cached is not null)
        {
            return cached;
        }

        User? user = await applicationDbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.IdentityId == identityId, cancellationToken);
        if (user is null)
        {
            // Not cached: the row may be created a moment later (registration), and a cached
            // miss would lock that user out until the entry expired.
            return null;
        }

        // No handler that reads the user from here needs the 2FA secret; keep it out of the cache.
        user.SecretKey2Fa = null;
        memoryCache.Set(cacheKey, user, new MemoryCacheEntryOptions
        {
            SlidingExpiration = SlidingCacheAge,
            AbsoluteExpirationRelativeToNow = MaxCacheAge,
        });

        return user;
    }

    /// <summary>Drops the cached user for <paramref name="identityId"/>.</summary>
    public void Forget(string identityId) => memoryCache.Remove(CacheKey(identityId));

    private static string CacheKey(string identityId) => $"{CacheKeyPrefix}{identityId}";
}
