using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Features.Administration.Users.Shared;
using Microsoft.AspNetCore.Identity;

namespace AccountabilityInformationSystem.Api.Features.Administration.Users.ChangeRoles;

public sealed class ChangeUserRolesRequestHandler(AccountAdministration administration, UserManager<IdentityUser> userManager)
{
    public Task<Result> Handle(ChangeUserRolesRequest request, CancellationToken cancellationToken)
    {
        string[] wanted = [.. request.Roles.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        return administration.ChangeAsync(
            request.UserId,
            $"SetRoles:{string.Join('+', wanted)}",
            async account =>
            {
                IList<string> current = await userManager.GetRolesAsync(account);

                // Take away first: if the second step fails the user has too few rights, never too many.
                IdentityResult removed = await userManager.RemoveFromRolesAsync(account, current.Except(wanted, StringComparer.Ordinal));
                return removed.Succeeded
                    ? await userManager.AddToRolesAsync(account, wanted.Except(current, StringComparer.Ordinal))
                    : removed;
            },
            cancellationToken);
    }
}
