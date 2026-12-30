using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Features.Administration.Users.Shared;
using Microsoft.AspNetCore.Identity;

namespace AccountabilityInformationSystem.Api.Features.Administration.Users.ResetTwoFactor;

/// <summary>
/// For a user who lost both the phone and the recovery codes. The old authenticator stops working; a user who chose
/// two-factor authentication sets up a new one at the next sign-in with the password.
/// </summary>
public sealed class ResetTwoFactorRequestHandler(AccountAdministration administration, UserManager<IdentityUser> userManager)
{
    public Task<Result> Handle(ResetTwoFactorRequest request, CancellationToken cancellationToken) =>
        administration.ChangeAsync(
            request.UserId,
            "ResetTwoFactor",
            async account =>
            {
                IdentityResult disabled = await userManager.SetTwoFactorEnabledAsync(account, false);
                return disabled.Succeeded ? await userManager.ResetAuthenticatorKeyAsync(account) : disabled;
            },
            cancellationToken);
}
