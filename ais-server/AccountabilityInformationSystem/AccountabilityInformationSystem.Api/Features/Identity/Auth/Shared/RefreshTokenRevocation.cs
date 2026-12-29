using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Shared.Services.Tokenizing;
using Microsoft.EntityFrameworkCore;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;

/// <summary>Ends a user's other sessions after a password change or reset (AIS-011).</summary>
public static class RefreshTokenRevocation
{
    /// <summary>
    /// Deletes every refresh token of <paramref name="userId"/>, except the one whose raw value is
    /// <paramref name="keepRawToken"/> (the device that made the change). Returns how many were deleted.
    /// </summary>
    public static Task<int> RevokeRefreshTokensAsync(
        this ApplicationIdentityDbContext identityDbContext,
        string userId,
        string? keepRawToken,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(identityDbContext);
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        string? keepHash = string.IsNullOrWhiteSpace(keepRawToken) ? null : RefreshTokenHasher.Hash(keepRawToken);
        return identityDbContext.RefreshTokens
            .Where(token => token.UserId == userId && (keepHash == null || token.Token != keepHash))
            .ExecuteDeleteAsync(cancellationToken);
    }
}
