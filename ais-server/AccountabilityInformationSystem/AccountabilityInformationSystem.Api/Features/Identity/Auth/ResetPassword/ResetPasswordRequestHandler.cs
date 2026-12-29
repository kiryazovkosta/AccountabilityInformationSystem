using System.Text;
using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.ResetPassword;

public sealed class ResetPasswordRequestHandler(
    UserManager<IdentityUser> userManager,
    ApplicationIdentityDbContext identityDbContext)
{
    public async Task<Result> Handle(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        IdentityUser? identityUser = await userManager.FindByIdAsync(request.UserId);
        if (identityUser is null)
        {
            return Result.Failure(
                new Error("user", "Invalid password reset request."),
                ResultFailureType.BadRequest);
        }

        if (!IdentityCodes.TryDecode(request.Code, out string token))
        {
            return Result.Failure(
                new Error(IdentityCodes.InvalidTokenCode, IdentityCodes.InvalidTokenMessage),
                ResultFailureType.BadRequest);
        }

        IdentityResult result = await userManager.ResetPasswordAsync(identityUser, token, request.NewPassword);
        if (!result.Succeeded)
        {
            IReadOnlyList<Error> errors = [..result.Errors.Select(e => new Error(e.Code, e.Description))];
            return Result.Failure(errors, ResultFailureType.BadRequest);
        }

        // AIS-011: a reset is how a stolen account is taken back, so every existing session ends.
        await identityDbContext.RevokeRefreshTokensAsync(identityUser.Id, keepRawToken: null, cancellationToken);
        return Result.Success(ResultSuccessType.NoContent);
    }
}
