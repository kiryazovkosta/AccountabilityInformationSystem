using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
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
            await HandlePossibleReuseAsync(tokenHash, now, cancellationToken);
            return Invalid();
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

        storedToken.PreviousToken = storedToken.Token;
        storedToken.RotatedAt = now;
        storedToken.Token = RefreshTokenHasher.Hash(response.RefreshToken);
        storedToken.ExpiresAt = RefreshTokenLifetime.NextExpiry(now, storedToken.SessionStartedAt, _jwtAuthOptions);
        identityDbContext.RefreshTokens.Update(storedToken);
        await identityDbContext.SaveChangesAsync(cancellationToken);

        return Result<AccessTokenResponse>.Success(response);
    }

    /// <summary>
    /// AIS-012: a token that was already rotated is being used again. Within the grace window this is
    /// usually two tabs refreshing at once, so only this request fails. After it, someone holds a copied
    /// token, so the whole session is ended and both the thief and the user must sign in again.
    /// </summary>
    private async Task HandlePossibleReuseAsync(string tokenHash, DateTime now, CancellationToken cancellationToken)
    {
        RefreshToken? session = await identityDbContext.RefreshTokens
            .FirstOrDefaultAsync(rt => rt.PreviousToken == tokenHash, cancellationToken);
        if (session is null || RefreshTokenLifetime.IsReuseWithinGrace(now, session.RotatedAt, _jwtAuthOptions))
        {
            return;
        }

        identityDbContext.RefreshTokens.Remove(session);
        await identityDbContext.SaveChangesAsync(cancellationToken);
        LogRefreshTokenReuse(logger, session.UserId);
    }

    private static Result<AccessTokenResponse> Invalid() =>
        Result<AccessTokenResponse>.Failure(
            new Error("Unauthorized", "Token expired or invalid."),
            ResultFailureType.Unauthorized);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Rotated refresh token reused for user {UserId}; session revoked.")]
    private static partial void LogRefreshTokenReuse(ILogger logger, string userId);
}
