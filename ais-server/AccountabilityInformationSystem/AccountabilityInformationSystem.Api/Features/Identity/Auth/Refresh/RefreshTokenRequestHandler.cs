using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Settings;
using AccountabilityInformationSystem.Api.Shared.Services.Tokenizing;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Refresh;

public partial class RefreshTokenRequestHandler(
    UserManager<IdentityUser> userManager,
    ApplicationIdentityDbContext identityDbContext,
    TokenProvider tokenProvider,
    IOptions<JwtAuthOptions> options,
    TimeProvider timeProvider,
    ILogger<RefreshTokenRequestHandler> logger)
{
    private readonly JwtAuthOptions _jwtAuthOptions = options.Value;

    public async Task<Result<AccessTokenResponse>> Handle(RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return Invalid();
        }

        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        string tokenHash = RefreshTokenHasher.Hash(request.RefreshToken);
        RefreshToken? storedToken = await identityDbContext.RefreshTokens
            .Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.Token == tokenHash, cancellationToken);

        if (storedToken is null)
        {
            return await HandlePossibleReuseAsync(tokenHash, now, cancellationToken);
        }

        // AIS-012: the session has an absolute end, however often it is refreshed.
        if (storedToken.ExpiresAt < now || RefreshTokenLifetime.SessionEndsAt(storedToken.SessionStartedAt, _jwtAuthOptions) <= now)
        {
            identityDbContext.RefreshTokens.Remove(storedToken);
            await identityDbContext.SaveChangesAsync(cancellationToken);
            return Invalid();
        }

        // AIS-011: a locked-out account cannot keep its session alive by refreshing.
        if (await userManager.IsLockedOutAsync(storedToken.User))
        {
            return Invalid();
        }

        IList<string> roles = await userManager.GetRolesAsync(storedToken.User);
        AccessTokenRequest accessTokenRequest = new(
            storedToken.User.Id,
            storedToken.User.UserName ?? string.Empty,
            roles);

        AccessTokenResponse response = tokenProvider.Create(accessTokenRequest);

        // AIS-072: only one of several requests with the same token rotates it. Without the condition on the token the
        // last one would win in the database while the browser may keep the cookies of another one.
        string newTokenHash = RefreshTokenHasher.Hash(response.RefreshToken);
        DateTime expiresAt = RefreshTokenLifetime.NextExpiry(now, storedToken.SessionStartedAt, _jwtAuthOptions);
        int rotated = await identityDbContext.RefreshTokens
            .Where(rt => rt.Id == storedToken.Id && rt.Token == tokenHash)
            .ExecuteUpdateAsync(
                s => s
                    .SetProperty(rt => rt.PreviousToken, tokenHash)
                    .SetProperty(rt => rt.RotatedAt, now)
                    .SetProperty(rt => rt.Token, newTokenHash)
                    .SetProperty(rt => rt.ExpiresAt, expiresAt),
                cancellationToken);

        return rotated == 1
            ? Result<AccessTokenResponse>.Success(response)
            : await HandlePossibleReuseAsync(tokenHash, now, cancellationToken);
    }

    /// <summary>
    /// AIS-012: a token that was already rotated is being used again. Within the grace window this is usually two
    /// tabs refreshing at once. AIS-072: the answer is then "no content" without new tokens: the browser already has
    /// the cookies of the tab that was first, so this tab only has to repeat its request, and a thief gets nothing.
    /// After the window someone holds a copied token, so the whole session is ended and both the thief and the user
    /// must sign in again.
    /// </summary>
    private async Task<Result<AccessTokenResponse>> HandlePossibleReuseAsync(string tokenHash, DateTime now, CancellationToken cancellationToken)
    {
        RefreshToken? session = await identityDbContext.RefreshTokens
            .AsNoTracking()
            .Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.PreviousToken == tokenHash, cancellationToken);
        if (session is null)
        {
            return Invalid();
        }

        if (RefreshTokenLifetime.IsReuseWithinGrace(now, session.RotatedAt, _jwtAuthOptions))
        {
            return await userManager.IsLockedOutAsync(session.User)
                ? Invalid()
                : Result<AccessTokenResponse>.Success(null!, ResultSuccessType.NoContent);
        }

        await identityDbContext.RefreshTokens
            .Where(rt => rt.Id == session.Id)
            .ExecuteDeleteAsync(cancellationToken);
        LogRefreshTokenReuse(logger, session.UserId);
        return Invalid();
    }

    private static Result<AccessTokenResponse> Invalid() =>
        Result<AccessTokenResponse>.Failure(
            new Error(ErrorCodes.Unauthorized, "Token expired or invalid."),
            ResultFailureType.Unauthorized);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Rotated refresh token reused for user {UserId}; session revoked.")]
    private static partial void LogRefreshTokenReuse(ILogger logger, string userId);
}
