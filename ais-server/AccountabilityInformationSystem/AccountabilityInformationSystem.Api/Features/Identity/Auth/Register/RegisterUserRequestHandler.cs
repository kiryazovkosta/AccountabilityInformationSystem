using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Features.Identity.Users.Shared;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Mapster;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Register;

public sealed partial class RegisterUserRequestHandler(
    DbContextOptions<ApplicationDbContext> applicationDbOptions,
    ApplicationIdentityDbContext identityDbContext,
    UserManager<IdentityUser> userManager,
    EmailConfirmationService emailConfirmationService,
    ILogger<RegisterUserRequestHandler> logger)
{
    public async Task<Result> Handle(RegisterUserRequest request, CancellationToken cancellationToken)
    {
        // AIS-020: only database work runs inside the execution strategy, so a transient SQL retry never sends
        // a second email, and the email is sent once the account really exists.
        (Result Result, IdentityUser? IdentityUser, User? User) registration =
            await identityDbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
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
                return (Result.Failure(errors, ResultFailureType.BadRequest), null, null);
            }

            identityResult = await userManager.AddToRoleAsync(identityUser, Role.Member);
            if (!identityResult.Succeeded)
            {
                IReadOnlyList<Error> errors = [..identityResult.Errors
                    .Select(e => new Error(e.Code, e.Description))] ;
                return (Result.Failure(errors, ResultFailureType.BadRequest), null, null);
            }

            User user = request.Adapt<User>();
            user.IdentityId = identityUser.Id;

            await applicationDbContext.Users.AddAsync(user, cancellationToken);
            await applicationDbContext.SaveChangesAsync(cancellationToken);

            await identityDbContext.SaveChangesAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return (Result.Success(ResultSuccessType.Created), identityUser, user);
        });

        if (registration.Result.IsFailure || registration.IdentityUser is null || registration.User is null)
        {
            return registration.Result;
        }

        // The account exists now. If the email cannot be sent, the user can ask for a new one from the
        // "Resend confirmation" page, so registration still answers 201.
        Result emailResult = await emailConfirmationService.SendConfirmationEmailAsync(registration.IdentityUser, registration.User);
        if (emailResult.IsFailure)
        {
            LogConfirmationEmailFailed(logger, registration.IdentityUser.Id);
        }

        return registration.Result;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Registered user {UserId}, but the confirmation email could not be sent.")]
    private static partial void LogConfirmationEmailFailed(ILogger logger, string userId);
}
