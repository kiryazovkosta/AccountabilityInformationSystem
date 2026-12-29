using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.ResendEmailConfirmation;

/// <summary>
/// AIS-019: always answers 204, so the caller cannot tell whether the email belongs to an account or is already
/// confirmed. A mail is sent only to an existing, unconfirmed account, and at most once per
/// <see cref="ResendCooldown"/> for the same address, so the endpoint cannot be used to flood an inbox.
/// </summary>
public sealed partial class ResendEmailConfirmationRequestHandler(
    ApplicationDbContext applicationDbContext,
    UserManager<IdentityUser> userManager,
    EmailConfirmationService emailConfirmationService,
    IMemoryCache memoryCache,
    ILogger<ResendEmailConfirmationRequestHandler> logger)
{
    public static readonly TimeSpan ResendCooldown = TimeSpan.FromMinutes(5);

    public async Task<Result> Handle(ResendEmailConfirmationRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
        {
            return Result.Failure(new Error("email", "Email cannot be null or empty string!"));
        }

        string cooldownKey = $"resend-confirmation:{request.Email.Trim().ToUpperInvariant()}";
        if (memoryCache.TryGetValue(cooldownKey, out _))
        {
            return Accepted();
        }

        memoryCache.Set(cooldownKey, true, ResendCooldown);

        IdentityUser? identityUser = await userManager.FindByEmailAsync(request.Email.Trim());
        if (identityUser is null || identityUser.EmailConfirmed)
        {
            return Accepted();
        }

        User? user = await applicationDbContext.Users.FirstOrDefaultAsync(u => u.IdentityId == identityUser.Id, cancellationToken);
        if (user is null)
        {
            return Accepted();
        }

        Result sent = await emailConfirmationService.SendConfirmationEmailAsync(identityUser, user);
        if (sent.IsFailure)
        {
            LogResendFailed(logger, identityUser.Id);
        }

        return Accepted();
    }

    private static Result Accepted() => Result.Success(ResultSuccessType.NoContent);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not resend the confirmation email to user {UserId}.")]
    private static partial void LogResendFailed(ILogger logger, string userId);
}
