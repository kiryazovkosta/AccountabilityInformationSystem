using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared.Emailing;
using Microsoft.Extensions.Caching.Memory;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.ResendEmailConfirmation;

/// <summary>
/// AIS-019: always answers 204, so the caller cannot tell whether the email belongs to an account or is already
/// confirmed. A mail is sent only to an existing, unconfirmed account, and at most once per
/// <see cref="ResendCooldown"/> for the same address, so the endpoint cannot be used to flood an inbox.
/// AIS-067: the account is looked up after the answer, so the time does not tell either.
/// </summary>
public sealed class ResendEmailConfirmationRequestHandler(EmailQueue emailQueue, IMemoryCache memoryCache)
{
    public static readonly TimeSpan ResendCooldown = TimeSpan.FromMinutes(5);

    public Result Handle(ResendEmailConfirmationRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
        {
            return Result.Failure(new Error("email", "Email cannot be null or empty string!"));
        }

        string email = request.Email.Trim();
        string cooldownKey = $"resend-confirmation:{email.ToUpperInvariant()}";
        if (!memoryCache.TryGetValue(cooldownKey, out _)
            && emailQueue.TryEnqueue(new EmailJob.ConfirmationAgain(email)))
        {
            memoryCache.Set(cooldownKey, true, ResendCooldown);
        }

        return Result.Success(ResultSuccessType.NoContent);
    }
}
