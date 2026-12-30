namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared.Emailing;

/// <summary>
/// An account email to send after the request was answered (AIS-067). It holds only what the caller typed or an id;
/// the account is looked up by <see cref="EmailJobProcessor"/>, so the answer takes equally long whether the account exists.
/// </summary>
public abstract record EmailJob
{
    /// <summary>The link that confirms the address of a new account.</summary>
    public sealed record Confirmation(string IdentityUserId) : EmailJob;

    /// <summary>"Resend confirmation": only an existing account that is not confirmed yet gets the email.</summary>
    public sealed record ConfirmationAgain(string Email) : EmailJob;

    /// <summary>"Forgot password": only an existing account gets the email.</summary>
    public sealed record PasswordReset(string Username) : EmailJob;

    /// <summary>AIS-095: someone registered with the address of this account.</summary>
    public sealed record AlreadyRegistered(string IdentityUserId) : EmailJob;
}
