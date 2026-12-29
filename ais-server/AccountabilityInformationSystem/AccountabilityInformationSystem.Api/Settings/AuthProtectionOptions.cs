namespace AccountabilityInformationSystem.Api.Settings;

/// <summary>
/// Lockout and rate-limit settings for the sign-in endpoints (AIS-004). The defaults are the production values;
/// override them under the "AuthProtection" section.
/// </summary>
public sealed class AuthProtectionOptions
{
    public const string SectionName = "AuthProtection";

    /// <summary>Wrong passwords or codes in a row before the account is locked.</summary>
    public int MaxFailedAccessAttempts { get; init; } = 5;

    public int LockoutMinutes { get; init; } = 15;

    /// <summary>Requests per client IP per window to endpoints that check a password or code.</summary>
    public int CredentialPermitLimit { get; init; } = 10;

    public int CredentialWindowSeconds { get; init; } = 60;

    /// <summary>Requests per client IP per window to endpoints that send an email or create an account.</summary>
    public int EmailPermitLimit { get; init; } = 5;

    public int EmailWindowSeconds { get; init; } = 600;
}
