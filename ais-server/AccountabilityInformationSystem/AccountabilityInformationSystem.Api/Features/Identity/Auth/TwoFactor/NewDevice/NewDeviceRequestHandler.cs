using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.TwoFactor.NewDevice;

public sealed class NewDeviceRequestHandler(
    UserManager<IdentityUser> userManager,
    IDataProtectionProvider dataProtectionProvider)
{
    private readonly ITimeLimitedDataProtector _setupProtector =
        dataProtectionProvider.CreateProtector("TwoFactorSetupToken").ToTimeLimitedDataProtector();

    public async Task<Result<LoginUserResponse>> Handle(NewDeviceRequest request, CancellationToken cancellationToken)
    {
        _ = cancellationToken;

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
                new Error("ErrorCodes.Unauthorized", "Invalid username or password!"),
                ResultFailureType.Unauthorized);
        }

        if (!identityUser.TwoFactorEnabled)
        {
            return Result<LoginUserResponse>.Failure(
                new Error("ErrorCodes.Unauthorized", "Two-factor authentication is not enabled for this account."),
                ResultFailureType.Unauthorized);
        }

        IdentityResult redeemResult = await userManager.RedeemTwoFactorRecoveryCodeAsync(identityUser, request.RecoveryCode);
        if (!redeemResult.Succeeded)
        {
            if (await userManager.RecordFailedAttemptAsync(identityUser) == CredentialCheckResult.LockedOut)
            {
                return Result<LoginUserResponse>.Failure(
                    new Error("ErrorCodes.LockedOut", AccountLockoutExtensions.LockedOutMessage),
                    ResultFailureType.Unauthorized);
            }

            return Result<LoginUserResponse>.Failure(
                new Error("ErrorCodes.Unauthorized", "Invalid or already-used recovery code."),
                ResultFailureType.Unauthorized);
        }

        await userManager.ResetFailedAttemptsAsync(identityUser);
        await userManager.SetTwoFactorEnabledAsync(identityUser, false);

        string setupToken = _setupProtector.Protect(identityUser.Id, TimeSpan.FromMinutes(10));
        return Result<LoginUserResponse>.Success(
            new LoginUserResponse(RequiresTwoFactorSetup: true, SetupToken: setupToken),
            ResultSuccessType.Accepted);
    }
}
