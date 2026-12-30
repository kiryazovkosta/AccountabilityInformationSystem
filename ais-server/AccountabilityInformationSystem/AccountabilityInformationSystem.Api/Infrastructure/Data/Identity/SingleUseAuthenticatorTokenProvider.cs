using System.Globalization;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.TwoFactor;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace AccountabilityInformationSystem.Api.Infrastructure.Data.Identity;

/// <summary>
/// Accepts each authenticator code once (AIS-038). Identity's own provider accepts the same code again for as long as
/// its time window lasts, so a code that someone saw or intercepted could be replayed. This one remembers the last
/// accepted 30-second step per user and refuses that step and everything before it, as RFC 6238 section 5.2 requires.
/// </summary>
/// <remarks>The step is kept in AspNetUserTokens, so no schema change is needed and it goes away with the user.</remarks>
public sealed class SingleUseAuthenticatorTokenProvider(ApplicationIdentityDbContext dbContext, TimeProvider timeProvider)
    : AuthenticatorTokenProvider<IdentityUser>
{
    public const string LoginProvider = "[AisAuthenticator]";
    public const string LastStepName = "LastUsedTimeStep";

    public override async Task<bool> ValidateAsync(string purpose, string token, UserManager<IdentityUser> manager, IdentityUser user)
    {
        ArgumentNullException.ThrowIfNull(manager);
        ArgumentNullException.ThrowIfNull(user);

        string? key = purpose == AuthenticatorEnrollment.Purpose
            ? await manager.GetPendingAuthenticatorKeyAsync(user)
            : await manager.GetAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            return false;
        }

        string? lastUsed = await dbContext.UserTokens
            .Where(t => t.UserId == user.Id && t.LoginProvider == LoginProvider && t.Name == LastStepName)
            .Select(t => t.Value)
            .FirstOrDefaultAsync();
        long lastUsedStep = lastUsed is null ? -1 : long.Parse(lastUsed, CultureInfo.InvariantCulture);

        long? step = TotpCode.FindStep(key, token, timeProvider.GetUtcNow(), lastUsedStep);
        return step is not null && await TryUseStepAsync(user.Id, step.Value);
    }

    /// <summary>
    /// Records the step in one statement that only succeeds when it is newer than the stored one, so of two requests
    /// with the same code at the same moment only one gets in.
    /// </summary>
    private async Task<bool> TryUseStepAsync(string userId, long step)
    {
        // Fixed width, so that comparing the text gives the same order as comparing the numbers.
        string value = step.ToString("D19", CultureInfo.InvariantCulture);

        int updated = await dbContext.UserTokens
            .Where(t => t.UserId == userId && t.LoginProvider == LoginProvider && t.Name == LastStepName
                && string.Compare(t.Value, value) < 0)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.Value, value));
        if (updated == 1)
        {
            return true;
        }

        // First code of this user. The locks make a second request wait and then find the row.
        int inserted = await dbContext.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO [identity].[AspNetUserTokens] ([UserId], [LoginProvider], [Name], [Value])
            SELECT {userId}, {LoginProvider}, {LastStepName}, {value}
            WHERE NOT EXISTS (
                SELECT 1 FROM [identity].[AspNetUserTokens] WITH (UPDLOCK, HOLDLOCK)
                WHERE [UserId] = {userId} AND [LoginProvider] = {LoginProvider} AND [Name] = {LastStepName})
            """);
        return inserted == 1;
    }
}
