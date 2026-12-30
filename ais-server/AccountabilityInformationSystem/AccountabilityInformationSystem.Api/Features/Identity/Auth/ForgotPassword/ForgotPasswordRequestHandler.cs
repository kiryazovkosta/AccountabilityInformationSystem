using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared.Emailing;
using Microsoft.Extensions.Caching.Memory;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.ForgotPassword;

/// <summary>
/// Always answers 204 (AIS-009). AIS-067: the account is looked up and the email is sent after the answer, so neither
/// the answer nor its time tells whether the user name exists. AIS-071: at most one email per
/// <see cref="Cooldown"/> for the same user name, whatever address the requests come from.
/// </summary>
public sealed class ForgotPasswordRequestHandler(EmailQueue emailQueue, IMemoryCache memoryCache)
{
    public static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(5);

    public Result Handle(ForgotPasswordRequest request)
    {
        string username = request.Username.Trim();
        string cooldownKey = $"forgot-password:{username.ToUpperInvariant()}";
        if (!memoryCache.TryGetValue(cooldownKey, out _)
            && emailQueue.TryEnqueue(new EmailJob.PasswordReset(username)))
        {
            memoryCache.Set(cooldownKey, true, Cooldown);
        }

        return Result.Success(ResultSuccessType.NoContent);
    }
}
