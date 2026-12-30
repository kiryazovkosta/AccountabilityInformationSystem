using System.Security.Cryptography;
using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Shared.Services.SecurityLogging;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.TwoFactor.VerifyTwoFactor;

public sealed class VerifyTwoFactorRequestHandler(
    UserManager<IdentityUser> userManager,
    IDataProtectionProvider dataProtectionProvider,
    SecurityLog securityLog)
{
    private readonly ITimeLimitedDataProtector _setupProtector =
        dataProtectionProvider.CreateProtector("TwoFactorSetupToken").ToTimeLimitedDataProtector();

    public async Task<Result<VerifyTwoFactorResponse>> Handle(VerifyTwoFactorRequest request, CancellationToken cancellationToken)
    {
        _ = cancellationToken;

        string userId;
        try
        {
            (userId, _) = TwoFactorSetupTokens.Parse(_setupProtector.Unprotect(request.SetupToken));
        }
        catch(CryptographicException)
        {
            return Result<VerifyTwoFactorResponse>.Failure(
                new Error("SetupToken", "Invalid or expired setup token."));
        }

        IdentityUser? identityUser = await userManager.FindByIdAsync(userId);
        if (identityUser is null)
        {
            return Result<VerifyTwoFactorResponse>.Failure(
                new Error("UserId", "User not found."),
                ResultFailureType.NotFound);
        }

        if (await userManager.IsLockedOutAsync(identityUser))
        {
            return LockedOut();
        }

        bool isValid = await userManager.VerifyUserTokenAsync(
            identityUser,
            userManager.Options.Tokens.AuthenticatorTokenProvider,
            AuthenticatorEnrollment.Purpose,
            request.Code);

        if (!isValid)
        {
            securityLog.SecondFactorFailed(identityUser.Id, "wrong code during authenticator setup");
            if (await userManager.RecordFailedAttemptAsync(identityUser) == CredentialCheckResult.LockedOut)
            {
                securityLog.AccountLocked(identityUser.Id);
                return LockedOut();
            }

            return Result<VerifyTwoFactorResponse>.Failure(
                new Error("SetupToken", "The authenticator code is invalid or was already used. Wait for a new code and try again."));
        }

        if (!await userManager.CompleteAuthenticatorEnrollmentAsync(identityUser))
        {
            return Result<VerifyTwoFactorResponse>.Failure(
                new Error("SetupToken", "The new authenticator could not be saved. Open the setup again."));
        }

        await userManager.ResetFailedAttemptsAsync(identityUser);
        await userManager.SetTwoFactorEnabledAsync(identityUser, true);
        securityLog.TwoFactorEnabled(identityUser.Id);
        IEnumerable<string>? recoveryCodes =
            await userManager.GenerateNewTwoFactorRecoveryCodesAsync(identityUser, 10);
        if (recoveryCodes is null || !recoveryCodes.Any())
        {
            return Result<VerifyTwoFactorResponse>.Failure(
                new Error("SetupToken", "Failed to generate new TwoFactor recovery codes!"));
        }

        return Result<VerifyTwoFactorResponse>.Success(new VerifyTwoFactorResponse() { RecoveryCodes = recoveryCodes });
    }

    private static Result<VerifyTwoFactorResponse> LockedOut() =>
        Result<VerifyTwoFactorResponse>.Failure(
            new Error(ErrorCodes.LockedOut, AccountLockoutExtensions.LockedOutMessage),
            ResultFailureType.Unauthorized);
}
