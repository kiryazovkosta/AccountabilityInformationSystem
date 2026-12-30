using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Features.Administration.Users.Shared;
using Microsoft.AspNetCore.Identity;

namespace AccountabilityInformationSystem.Api.Features.Administration.Users.Unlock;

/// <summary>Opens an account that an administrator or too many failed attempts locked.</summary>
public sealed class UnlockUserRequestHandler(AccountAdministration administration, UserManager<IdentityUser> userManager)
{
    public Task<Result> Handle(UnlockUserRequest request, CancellationToken cancellationToken) =>
        administration.ChangeAsync(
            request.UserId,
            "UnlockAccount",
            async account =>
            {
                IdentityResult unlocked = await userManager.SetLockoutEndDateAsync(account, null);
                return unlocked.Succeeded ? await userManager.ResetAccessFailedCountAsync(account) : unlocked;
            },
            cancellationToken);
}
