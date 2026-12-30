using AccountabilityInformationSystem.Api.Shared.Constants;
using Microsoft.AspNetCore.Identity;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.TwoFactor;

/// <summary>
/// Sets up a new authenticator in two steps (AIS-069). The new key waits next to the active one and replaces it only
/// after a correct code proves that the user's app has it. Opening the setup page and leaving, or a failed setup,
/// therefore keeps the old authenticator working.
/// </summary>
public static class AuthenticatorEnrollment
{
    /// <summary>Token purpose that makes the authenticator provider check the code against the waiting key.</summary>
    public const string Purpose = "AuthenticatorEnrollment";

    private const string PendingLoginProvider = "[AisAuthenticator]";

    // Where Identity's own UserStore keeps the active key.
    private const string ActiveLoginProvider = "[AspNetUserStore]";

    /// <summary>Creates a key and stores it as waiting. Returns null when it could not be stored.</summary>
    public static async Task<string?> StartAuthenticatorEnrollmentAsync(
        this UserManager<IdentityUser> userManager,
        IdentityUser user)
    {
        string key = userManager.GenerateNewAuthenticatorKey();
        IdentityResult result = await userManager.SetAuthenticationTokenAsync(
            user, PendingLoginProvider, ApplicationConstants.PendingAuthenticatorTokenKey, key);
        return result.Succeeded ? key : null;
    }

    public static Task<string?> GetPendingAuthenticatorKeyAsync(this UserManager<IdentityUser> userManager, IdentityUser user) =>
        userManager.GetAuthenticationTokenAsync(user, PendingLoginProvider, ApplicationConstants.PendingAuthenticatorTokenKey);

    /// <summary>Makes the waiting key the active one. Call only after its code was verified.</summary>
    public static async Task<bool> CompleteAuthenticatorEnrollmentAsync(
        this UserManager<IdentityUser> userManager,
        IdentityUser user)
    {
        string? key = await userManager.GetPendingAuthenticatorKeyAsync(user);
        if (string.IsNullOrEmpty(key))
        {
            return false;
        }

        IdentityResult activated = await userManager.SetAuthenticationTokenAsync(
            user, ActiveLoginProvider, ApplicationConstants.AuthenticatorTokenKey, key);
        if (!activated.Succeeded)
        {
            return false;
        }

        await userManager.RemoveAuthenticationTokenAsync(
            user, PendingLoginProvider, ApplicationConstants.PendingAuthenticatorTokenKey);
        return true;
    }
}
