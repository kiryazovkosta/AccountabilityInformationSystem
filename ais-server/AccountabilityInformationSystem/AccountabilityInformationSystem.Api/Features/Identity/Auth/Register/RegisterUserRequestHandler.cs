using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared.Emailing;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using Mapster;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Register;

public sealed class RegisterUserRequestHandler(
    DbContextOptions<ApplicationDbContext> applicationDbOptions,
    ApplicationIdentityDbContext identityDbContext,
    UserManager<IdentityUser> userManager,
    EmailQueue emailQueue)
{
    public async Task<Result> Handle(RegisterUserRequest request, CancellationToken cancellationToken)
    {
        // AIS-020: only database work runs inside the execution strategy, so a transient SQL retry never sends
        // a second email, and the email is sent once the account really exists.
        (Result Result, EmailJob? Email) registration =
            await identityDbContext.Database.CreateExecutionStrategy().ExecuteAsync(async Task<(Result Result, EmailJob? Email)> () =>
        {
            await using IDbContextTransaction transaction = await identityDbContext.Database.BeginTransactionAsync(cancellationToken);
            await using ApplicationDbContext applicationDbContext = await SharedTransaction.CreateApplicationDbContextAsync(
                applicationDbOptions, identityDbContext, transaction, cancellationToken);

            IdentityUser identityUser = new()
            {
                UserName = request.Username,
                Email = request.Email,
            };

            IdentityResult identityResult = await userManager.CreateAsync(identityUser, request.Password);
            if (!identityResult.Succeeded)
            {
                IReadOnlyList<Error> errors = [..identityResult.Errors
                    .Select(e => new Error(e.Code, e.Description))];
                return (Result.Failure(errors, ResultFailureType.BadRequest), null);
            }

            // AIS-095: an address belongs to one account. The caller gets the normal answer, so registration cannot be
            // used to find out who has an account; the owner of the address gets an email. Checked after CreateAsync, so
            // a bad user name or password gives the same answer for every address. Nothing is committed.
            string? ownerId = await identityDbContext.Users
                .Where(u => u.NormalizedEmail == identityUser.NormalizedEmail && u.Id != identityUser.Id)
                .Select(u => u.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (ownerId is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return (Result.Success(ResultSuccessType.Created), new EmailJob.AlreadyRegistered(ownerId));
            }

            identityResult = await userManager.AddToRoleAsync(identityUser, Role.Member);
            if (!identityResult.Succeeded)
            {
                IReadOnlyList<Error> errors = [..identityResult.Errors
                    .Select(e => new Error(e.Code, e.Description))];
                return (Result.Failure(errors, ResultFailureType.BadRequest), null);
            }

            User user = request.Adapt<User>();
            user.IdentityId = identityUser.Id;

            await applicationDbContext.Users.AddAsync(user, cancellationToken);
            await applicationDbContext.SaveChangesAsync(cancellationToken);

            await identityDbContext.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return (Result.Success(ResultSuccessType.Created), new EmailJob.Confirmation(identityUser.Id));
        });

        // The account exists now. If the email cannot be sent, the user can ask for a new one from the
        // "Resend confirmation" page, so registration still answers 201.
        if (registration.Email is not null)
        {
            emailQueue.TryEnqueue(registration.Email);
        }

        return registration.Result;
    }
}
