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

public class RefreshTokenRequestHandler(
    UserManager<IdentityUser> userManager,
    ApplicationIdentityDbContext identityDbContext,
    TokenProvider tokenProvider,
    IOptions<JwtAuthOptions> options,
    TimeProvider timeProvider)
{
    private readonly JwtAuthOptions _jwtAuthOptions = options.Value;

    public async Task<Result<AccessTokenResponse>> Handle(RefreshTokenRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return Result<AccessTokenResponse>.Failure(
                new Error("Unauthorized", "Token expired or invalid."),
                ResultFailureType.Unauthorized);
        }

        string tokenHash = RefreshTokenHasher.Hash(request.RefreshToken);
        RefreshToken? storedToken = await identityDbContext.RefreshTokens
            .Include(rt => rt.User)
            .FirstOrDefaultAsync(rt => rt.Token == tokenHash, cancellationToken);

        if (storedToken == null || storedToken.ExpiresAt < timeProvider.GetUtcNow().UtcDateTime)
        {
            return Result<AccessTokenResponse>.Failure(
                new Error("Unauthorized", "Token expired or invalid."),
                ResultFailureType.Unauthorized);
        }

        // AIS-011: a locked-out account cannot keep its session alive by refreshing.
        if (await userManager.IsLockedOutAsync(storedToken.User))
        {
            return Result<AccessTokenResponse>.Failure(
                new Error("Unauthorized", "Token expired or invalid."),
                ResultFailureType.Unauthorized);
        }

        IList<string> roles = await userManager.GetRolesAsync(storedToken.User);
        AccessTokenRequest accessTokenRequest = new(
            storedToken.User.Id,
            storedToken.User.UserName ?? string.Empty,
            roles);

        AccessTokenResponse response = tokenProvider.Create(accessTokenRequest);

        storedToken.Token = RefreshTokenHasher.Hash(response.RefreshToken);
        storedToken.ExpiresAt = timeProvider.GetUtcNow().UtcDateTime.AddDays(_jwtAuthOptions.RefreshTokenExpirationDays);
        identityDbContext.RefreshTokens.Update(storedToken);
        await identityDbContext.SaveChangesAsync(cancellationToken);

        return Result<AccessTokenResponse>.Success(response);
    }
}
