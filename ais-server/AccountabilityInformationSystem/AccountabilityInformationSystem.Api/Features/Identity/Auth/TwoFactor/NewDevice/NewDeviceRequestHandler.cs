using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Shared.Services.SecurityLogging;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.TwoFactor.NewDevice;

public sealed class NewDeviceRequestHandler(
    UserManager<IdentityUser> userManager,
    IDataProtectionProvider dataProtectionProvider,
    SecurityLog securityLog)
{
    private readonly ITimeLimitedDataProtector _setupProtector =
        dataProtectionProvider.CreateProtector("TwoFactorSetupToken").ToTimeLimitedDataProtector();

    public async Task<Result<LoginUserResponse>> Handle(NewDeviceRequest request, CancellationToken cancellationToken)
    {
        _ = cancellationToken;

        IdentityUser? identityUser = await userManager.FindByNameAsync(request.Username);
        CredentialCheckResult passwordCheck = identityUser is null
            ? userManager.CheckPasswordOfUnknownUser(request.Password)
            : await userManager.CheckPasswordWithLockoutAsync(identityUser, request.Password);
        if (passwordCheck == CredentialCheckResult.LockedOut)
        {
            securityLog.AccountLocked(identityUser!.Id);
            return Result<LoginUserResponse>.Failure(
                new Error(ErrorCodes.LockedOut, AccountLockoutExtensions.LockedOutMessage),
                ResultFailureType.Unauthorized);
        }

        if (identityUser is null || passwordCheck != CredentialCheckResult.Succeeded)
        {
            securityLog.SignInFailed(identityUser?.Id, identityUser is null ? "unknown user name" : "wrong password");
            return InvalidCredentials();
        }

        // AIS-013: an account without 2FA gets the same answer as a wrong recovery code, and both count towards
        // the lockout, so a right password is never revealed.
        bool redeemed = identityUser.TwoFactorEnabled
            && !string.IsNullOrWhiteSpace(request.RecoveryCode)
            && (await userManager.RedeemTwoFactorRecoveryCodeAsync(identityUser, request.RecoveryCode)).Succeeded;
        if (!redeemed)
        {
            securityLog.SecondFactorFailed(identityUser.Id, "wrong recovery code");
            if (await userManager.RecordFailedAttemptAsync(identityUser) == CredentialCheckResult.LockedOut)
            {
                securityLog.AccountLocked(identityUser.Id);
                return Result<LoginUserResponse>.Failure(
                    new Error(ErrorCodes.LockedOut, AccountLockoutExtensions.LockedOutMessage),
                    ResultFailureType.Unauthorized);
            }

            return InvalidCredentials();
        }

        await userManager.ResetFailedAttemptsAsync(identityUser);

        securityLog.RecoveryCodeUsed(identityUser.Id);

        // AIS-014: 2FA stays on. If the user stops before scanning the new key, a password alone still does not
        // sign in, and nobody else can enrol an authenticator with a password-only login.
        string setupToken = _setupProtector.Protect(
            TwoFactorSetupTokens.ForReenrollment(identityUser.Id),
            TimeSpan.FromMinutes(10));
        return Result<LoginUserResponse>.Success(
            new LoginUserResponse(RequiresTwoFactorSetup: true, SetupToken: setupToken),
            ResultSuccessType.Accepted);
    }

    public const string InvalidCredentialsMessage = "Invalid username, password or recovery code!";

    private static Result<LoginUserResponse> InvalidCredentials() =>
        Result<LoginUserResponse>.Failure(
            new Error(ErrorCodes.InvalidCredentials, InvalidCredentialsMessage),
            ResultFailureType.Unauthorized);
}
