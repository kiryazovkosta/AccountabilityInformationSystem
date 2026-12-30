using System.Collections.Concurrent;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Shared.Services.Tokenizing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;

/// <summary>
/// The sign-in sessions behind the access tokens. A session is a <c>RefreshTokens</c> row, and its id is the
/// <c>sid</c> claim of every access token made for it. AIS-066: a token is accepted only while its session exists, so
/// signing out, changing or resetting the password and the administrator actions also stop the access token, which
/// used to work until it expired. The answer "active" is cached for <see cref="CacheAge"/>.
/// </summary>
public sealed class AccessSessions(
    ApplicationIdentityDbContext identityDbContext,
    IMemoryCache memoryCache,
    TimeProvider timeProvider)
{
    public static readonly TimeSpan CacheAge = TimeSpan.FromSeconds(30);

    public async Task<bool> IsActiveAsync(string? userId, string? sessionId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(sessionId))
        {
            return false;
        }

        // Taken before the query: if the sessions end while it runs, its answer goes into the forgotten entry.
        ConcurrentDictionary<string, DateTimeOffset> active = memoryCache.GetOrCreate(CacheKey(userId), entry =>
        {
            entry.SlidingExpiration = TimeSpan.FromMinutes(5);
            return new ConcurrentDictionary<string, DateTimeOffset>(StringComparer.Ordinal);
        })!;
        DateTimeOffset now = timeProvider.GetUtcNow();
        if (active.TryGetValue(sessionId, out DateTimeOffset checkedAt) && now - checkedAt < CacheAge)
        {
            return true;
        }

        DateTime utcNow = now.UtcDateTime;
        bool exists = await identityDbContext.RefreshTokens.AnyAsync(
            session => session.Id == sessionId && session.UserId == userId && session.ExpiresAt > utcNow,
            cancellationToken);
        if (exists)
        {
            active[sessionId] = now;
        }
        else
        {
            active.TryRemove(sessionId, out _);
        }

        return exists;
    }

    /// <summary>
    /// Ends every session of <paramref name="userId"/>, except the one whose raw refresh token is
    /// <paramref name="keepRawToken"/> (the device that made the change). Returns how many ended.
    /// </summary>
    public async Task<int> EndAllAsync(string userId, string? keepRawToken, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        string? keepHash = string.IsNullOrWhiteSpace(keepRawToken) ? null : RefreshTokenHasher.Hash(keepRawToken);
        int ended = await identityDbContext.RefreshTokens
            .Where(token => token.UserId == userId && (keepHash == null || token.Token != keepHash))
            .ExecuteDeleteAsync(cancellationToken);
        Forget(userId);
        return ended;
    }

    /// <summary>Call after a session of <paramref name="userId"/> was deleted, so its access token stops at once.</summary>
    public void Forget(string userId) => memoryCache.Remove(CacheKey(userId));

    private static string CacheKey(string userId) => $"sessions:{userId}";
}
