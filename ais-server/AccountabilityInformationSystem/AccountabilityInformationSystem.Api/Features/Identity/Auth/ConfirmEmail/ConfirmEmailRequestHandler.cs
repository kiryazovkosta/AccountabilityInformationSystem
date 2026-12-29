using System.Text;
using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.ConfirmEmail;

public class ConfirmEmailRequestHandler(
    UserManager<IdentityUser> userManager,
    ApplicationDbContext applicationDbContext)
{
    public async Task<Result<ConfirmEmailResponse>> Handle(ConfirmEmailRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.UserId) || string.IsNullOrWhiteSpace(request.Code))
        {
            return Result<ConfirmEmailResponse>.Failure(
                new Error("UserId or Code", "Invalid user identifier or code!"));
        }

        IdentityUser identityUser = await userManager.FindByIdAsync(request.UserId);
        if (identityUser is null)
        {
            return Result<ConfirmEmailResponse>.Failure(
                new Error("UserId", $"Unable to load user with ID '{request.UserId}'."),
                ResultFailureType.NotFound);
        }

        User? user = await applicationDbContext.Users
            .FirstOrDefaultAsync(u => u.IdentityId == identityUser.Id, cancellationToken);
        if (user is null)
        {
            return Result<ConfirmEmailResponse>.Failure(
                new Error("UserId", $"Unable to load user with ID '{request.UserId}'."),
                ResultFailureType.NotFound);
        }

        if (!IdentityCodes.TryDecode(request.Code, out string code))
        {
            return Result<ConfirmEmailResponse>.Failure(
                new Error(IdentityCodes.InvalidTokenCode, IdentityCodes.InvalidTokenMessage),
                ResultFailureType.BadRequest);
        }

        IdentityResult identityResult = await userManager.ConfirmEmailAsync(identityUser, code);
        if (!identityResult.Succeeded)
        {
            IReadOnlyList<Error> errors = identityResult.Errors
                .Select(e => new Error(e.Code, e.Description))
                .ToList();
            return Result<ConfirmEmailResponse>.Failure(errors, ResultFailureType.BadRequest);
        }

        // Only say that 2FA setup is still needed. The setup token comes from sign-in, after the password (AIS-037):
        // the link proves access to the mailbox only, and it keeps working after the first click.
        bool needsTwoFactorSetup = user.Enable2Fa == true && !identityUser.TwoFactorEnabled;
        return Result<ConfirmEmailResponse>.Success(new ConfirmEmailResponse(needsTwoFactorSetup));
    }
}
