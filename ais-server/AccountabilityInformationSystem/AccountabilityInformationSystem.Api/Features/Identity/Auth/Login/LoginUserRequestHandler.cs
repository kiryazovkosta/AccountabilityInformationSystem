using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Settings;
using AccountabilityInformationSystem.Api.Shared.Services.Tokenizing;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;

public class LoginUserRequestHandler(
    ApplicationDbContext applicationDbContext,
    ApplicationIdentityDbContext identityDbContext,
    UserManager<IdentityUser> userManager,
    TokenProvider tokenProvider,
    IOptions<JwtAuthOptions> options,
    IDataProtectionProvider dataProtectionProvider,
    TimeProvider timeProvider)
{
    public const string EmailNotConfirmedCode = "ErrorCodes.EmailNotConfirmed";
    public const string EmailNotConfirmedMessage =
        "Please confirm your email address before signing in. Check your inbox, or request a new confirmation email.";

    /// <summary>
    /// AIS-013: one answer for an unknown user, a wrong password, a missing code and a wrong code, so the
    /// response never tells an attacker that the password was right.
    /// </summary>
    public const string InvalidCredentialsMessage =
        "Invalid username, password or authenticator code! Each authenticator code works only once.";

    private readonly JwtAuthOptions _jwtAuthOptions = options.Value;
    private readonly ITimeLimitedDataProtector _setupProtector =
        dataProtectionProvider.CreateProtector("TwoFactorSetupToken").ToTimeLimitedDataProtector();


    public async Task<Result<LoginUserResponse>> Handle(LoginUserRequest request, CancellationToken cancellationToken)
    {
        IdentityUser? identityUser = await userManager.FindByNameAsync(request.Username);
        CredentialCheckResult passwordCheck = identityUser is null
            ? CredentialCheckResult.Failed
            : await userManager.CheckPasswordWithLockoutAsync(identityUser, request.Password);
        if (passwordCheck == CredentialCheckResult.LockedOut)
        {
            return Result<LoginUserResponse>.Failure(
                new Error("ErrorCodes.LockedOut", AccountLockoutExtensions.LockedOutMessage),
                ResultFailureType.Unauthorized);
        }

        if (identityUser is null || passwordCheck != CredentialCheckResult.Succeeded)
        {
            return Result<LoginUserResponse>.Failure(
                new Error("ErrorCodes.Unauthorized", InvalidCredentialsMessage),
                ResultFailureType.Unauthorized);
        }

        // AIS-005: CheckPasswordAsync ignores SignIn.RequireConfirmedEmail, so enforce it here. Only a caller who
        // knows the password learns that the email is unconfirmed.
        if (userManager.Options.SignIn.RequireConfirmedEmail && !await userManager.IsEmailConfirmedAsync(identityUser))
        {
            return Result<LoginUserResponse>.Failure(
                new Error(EmailNotConfirmedCode, EmailNotConfirmedMessage),
                ResultFailureType.Forbidden);
        }

        if (!identityUser.TwoFactorEnabled)
        {
            User? appUser = await applicationDbContext.Users
                .FirstOrDefaultAsync(u => u.IdentityId == identityUser.Id, cancellationToken);

            if (appUser?.Enable2Fa == true)
            {
                if (!await userManager.IsEmailConfirmedAsync(identityUser))
                {
                    return Result<LoginUserResponse>.Failure(
                        new Error("ErrorCodes.Forbidden", "Email must be confirmed before setting up two-factor authentication."),
                        ResultFailureType.Forbidden);
                }

                string setupToken = _setupProtector.Protect(identityUser.Id, TimeSpan.FromMinutes(10));
                return Result<LoginUserResponse>.Success(
                    new LoginUserResponse(RequiresTwoFactorSetup: true, SetupToken: setupToken),
                    ResultSuccessType.Accepted);
            }
        }

        // Handle 2FA validation when enabled — code must be provided in the same request
        if (identityUser.TwoFactorEnabled)
        {
            // A missing code counts as a failed attempt too. Otherwise the lockout counter would move for a wrong
            // password but not for a right one, and that difference would reveal the password.
            bool isValid = !string.IsNullOrWhiteSpace(request.Code) && await userManager.VerifyTwoFactorTokenAsync(
                identityUser,
                userManager.Options.Tokens.AuthenticatorTokenProvider,
                request.Code);

            if (!isValid)
            {
                if (await userManager.RecordFailedAttemptAsync(identityUser) == CredentialCheckResult.LockedOut)
                {
                    return Result<LoginUserResponse>.Failure(
                        new Error("ErrorCodes.LockedOut", AccountLockoutExtensions.LockedOutMessage),
                        ResultFailureType.Unauthorized);
                }

                return Result<LoginUserResponse>.Failure(
                    new Error("ErrorCodes.Unauthorized", InvalidCredentialsMessage),
                    ResultFailureType.Unauthorized);
            }
        }

        await userManager.ResetFailedAttemptsAsync(identityUser);

        IEnumerable<string> roles = await userManager.GetRolesAsync(identityUser);
        AccessTokenRequest accessTokenRequest = new(identityUser.Id, identityUser.UserName ?? string.Empty, roles);
        AccessTokenResponse response = tokenProvider.Create(accessTokenRequest);
        DateTime now = timeProvider.GetUtcNow().UtcDateTime;
        RefreshToken refreshToken = new()
        {
            Id = $"rt_{Guid.CreateVersion7()}",
            UserId = identityUser.Id,
            Token = RefreshTokenHasher.Hash(response.RefreshToken),
            SessionStartedAt = now,
            ExpiresAt = RefreshTokenLifetime.NextExpiry(now, now, _jwtAuthOptions)
        };

        await identityDbContext.RefreshTokens.AddAsync(refreshToken, cancellationToken);
        await identityDbContext.SaveChangesAsync(cancellationToken);

        // AIS-045: sessions that ended without a logout would stay in the table forever.
        await identityDbContext.RefreshTokens
            .Where(rt => rt.UserId == identityUser.Id && rt.ExpiresAt < now)
            .ExecuteDeleteAsync(cancellationToken);

        return Result<LoginUserResponse>.Success(
            new LoginUserResponse(AccessToken: response.AccessToken, RefreshToken: response.RefreshToken));
    }
}
