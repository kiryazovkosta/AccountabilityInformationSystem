using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Features.Administration.Users.Shared;
using Microsoft.AspNetCore.Identity;

namespace AccountabilityInformationSystem.Api.Features.Administration.Users.Lock;

/// <summary>Locks the account until an administrator unlocks it.</summary>
public sealed class LockUserRequestHandler(AccountAdministration administration, UserManager<IdentityUser> userManager)
{
    public Task<Result> Handle(LockUserRequest request, CancellationToken cancellationToken) =>
        administration.ChangeAsync(
            request.UserId,
            "LockAccount",
            async account =>
            {
                IdentityResult enabled = await userManager.SetLockoutEnabledAsync(account, true);
                return enabled.Succeeded
                    ? await userManager.SetLockoutEndDateAsync(account, DateTimeOffset.MaxValue)
                    : enabled;
            },
            cancellationToken);
}
