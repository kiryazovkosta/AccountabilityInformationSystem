using Microsoft.AspNetCore.Identity;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;

public enum CredentialCheckResult
{
    Succeeded,
    Failed,
    LockedOut
}

/// <summary>
/// Counts wrong passwords and authenticator or recovery codes against Identity's lockout (AIS-004).
/// <see cref="UserManager{TUser}.CheckPasswordAsync"/> on its own never counts a failure, so without these
/// helpers an attacker could guess passwords or codes without limit.
/// </summary>
public static class AccountLockoutExtensions
{
    public const string LockedOutMessage =
        "The account is locked. After too many failed attempts it opens again in a few minutes; if it stays locked, contact an administrator.";

    /// <summary>
    /// Checks the password. A wrong password counts as a failed attempt. A right password does not reset the
    /// count, because a second factor may still follow: call <see cref="ResetFailedAttemptsAsync"/> once the
    /// whole sign-in has succeeded.
    /// </summary>
    public static async Task<CredentialCheckResult> CheckPasswordWithLockoutAsync(
        this UserManager<IdentityUser> userManager,
        IdentityUser user,
        string password)
    {
        ArgumentNullException.ThrowIfNull(userManager);
        ArgumentNullException.ThrowIfNull(user);

        await EnsureLockoutEnabledAsync(userManager, user);
        if (await userManager.IsLockedOutAsync(user))
        {
            return CredentialCheckResult.LockedOut;
        }

        if (await userManager.CheckPasswordAsync(user, password))
        {
            return CredentialCheckResult.Succeeded;
        }

        return await RecordFailedAttemptAsync(userManager, user);
    }

    /// <summary>
    /// AIS-067: spends the time of a password check when the user name is unknown. Without it that answer comes much
    /// faster, and the time alone tells which user names exist. Always <see cref="CredentialCheckResult.Failed"/>.
    /// </summary>
    public static CredentialCheckResult CheckPasswordOfUnknownUser(this UserManager<IdentityUser> userManager, string password)
    {
        ArgumentNullException.ThrowIfNull(userManager);

        IdentityUser nobody = new();
        string hash = _unknownUserPasswordHash ??= userManager.PasswordHasher.HashPassword(nobody, Guid.NewGuid().ToString());
        _ = userManager.PasswordHasher.VerifyHashedPassword(nobody, hash, password);
        return CredentialCheckResult.Failed;
    }

    private static string? _unknownUserPasswordHash;

    /// <summary>Counts a wrong second factor (authenticator code, recovery code or old password).</summary>
    public static async Task<CredentialCheckResult> RecordFailedAttemptAsync(
        this UserManager<IdentityUser> userManager,
        IdentityUser user)
    {
        ArgumentNullException.ThrowIfNull(userManager);
        ArgumentNullException.ThrowIfNull(user);

        await EnsureLockoutEnabledAsync(userManager, user);
        await userManager.AccessFailedAsync(user);
        return await userManager.IsLockedOutAsync(user)
            ? CredentialCheckResult.LockedOut
            : CredentialCheckResult.Failed;
    }

    public static async Task ResetFailedAttemptsAsync(this UserManager<IdentityUser> userManager, IdentityUser user)
    {
        ArgumentNullException.ThrowIfNull(userManager);
        ArgumentNullException.ThrowIfNull(user);

        if (await userManager.GetAccessFailedCountAsync(user) > 0)
        {
            await userManager.ResetAccessFailedCountAsync(user);
        }
    }

    // Accounts created before lockout was configured may have LockoutEnabled = false.
    private static async Task EnsureLockoutEnabledAsync(UserManager<IdentityUser> userManager, IdentityUser user)
    {
        if (userManager.SupportsUserLockout && !await userManager.GetLockoutEnabledAsync(user))
        {
            await userManager.SetLockoutEnabledAsync(user, true);
        }
    }
}
