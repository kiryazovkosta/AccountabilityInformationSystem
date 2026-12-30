using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Shared.Services.SecurityLogging;
using AccountabilityInformationSystem.Api.Shared.Services.UserContexting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AccountabilityInformationSystem.Api.Features.Administration.Users.Shared;

/// <summary>
/// AIS-070: the part every administrator action shares. Finds the account, refuses the administrator's own one,
/// makes the change, ends the sessions of the user so that it counts at once (AIS-066), and logs who did what.
/// Because nobody can lock or demote themselves, there is always an administrator left.
/// </summary>
public sealed class AccountAdministration(
    ApplicationDbContext applicationDbContext,
    UserManager<IdentityUser> userManager,
    UserContext userContext,
    AccessSessions accessSessions,
    SecurityLog securityLog)
{
    public const string OwnAccountMessage = "You cannot do this to your own account. Ask another administrator.";

    public async Task<Result> ChangeAsync(
        string userId,
        string action,
        Func<IdentityUser, Task<IdentityResult>> change,
        CancellationToken cancellationToken)
    {
        string? administratorId = (await userContext.GetUserAsync(cancellationToken))?.IdentityId;
        if (string.IsNullOrEmpty(administratorId))
        {
            return Result.Failure(new Error("user", "Unauthorized request"), ResultFailureType.Unauthorized);
        }

        string? identityId = await applicationDbContext.Users
            .Where(user => user.Id == userId)
            .Select(user => user.IdentityId)
            .FirstOrDefaultAsync(cancellationToken);
        IdentityUser? account = identityId is null ? null : await userManager.FindByIdAsync(identityId);
        if (account is null)
        {
            return Result.Failure(new Error("user", "User not found."), ResultFailureType.NotFound);
        }

        if (account.Id == administratorId)
        {
            return Result.Failure(new Error("user", OwnAccountMessage), ResultFailureType.Conflict);
        }

        IdentityResult result = await change(account);
        if (!result.Succeeded)
        {
            return Result.Failure([.. result.Errors.Select(e => new Error(e.Code, e.Description))]);
        }

        await accessSessions.EndAllAsync(account.Id, keepRawToken: null, cancellationToken);
        securityLog.AdministratorAction(administratorId, action, account.Id);
        return Result.Success(ResultSuccessType.NoContent);
    }
}
