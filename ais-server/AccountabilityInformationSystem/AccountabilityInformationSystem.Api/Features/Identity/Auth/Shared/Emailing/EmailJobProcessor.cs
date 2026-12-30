using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared.Emailing;

public interface IEmailJobProcessor
{
    Task ProcessAsync(EmailJob job, CancellationToken cancellationToken);
}

/// <summary>
/// Looks up the account and sends the email. A failed delivery is logged by the email services and not tried again;
/// a failed lookup throws, and <see cref="EmailQueueWorker"/> tries again.
/// </summary>
public sealed class EmailJobProcessor(
    ApplicationDbContext applicationDbContext,
    UserManager<IdentityUser> userManager,
    EmailConfirmationService emailConfirmationService,
    PasswordResetEmailService passwordResetEmailService) : IEmailJobProcessor
{
    public async Task ProcessAsync(EmailJob job, CancellationToken cancellationToken)
    {
        IdentityUser? identityUser = job switch
        {
            EmailJob.Confirmation confirmation => await userManager.FindByIdAsync(confirmation.IdentityUserId),
            EmailJob.ConfirmationAgain again => await userManager.FindByEmailAsync(again.Email),
            EmailJob.PasswordReset reset => await userManager.FindByNameAsync(reset.Username),
            EmailJob.AlreadyRegistered registered => await userManager.FindByIdAsync(registered.IdentityUserId),
            _ => throw new NotSupportedException($"Unknown email job {job.GetType().Name}.")
        };
        if (identityUser is null || job is EmailJob.ConfirmationAgain && identityUser.EmailConfirmed)
        {
            return;
        }

        User? user = await applicationDbContext.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.IdentityId == identityUser.Id, cancellationToken);
        if (user is null)
        {
            return;
        }

        _ = job switch
        {
            EmailJob.PasswordReset => await passwordResetEmailService.SendResetEmailAsync(identityUser, user),
            EmailJob.AlreadyRegistered => await emailConfirmationService.SendAlreadyRegisteredEmailAsync(identityUser, user),
            _ => await emailConfirmationService.SendConfirmationEmailAsync(identityUser, user)
        };
    }
}
