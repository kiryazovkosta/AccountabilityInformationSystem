namespace AccountabilityInformationSystem.Api.Settings;

public sealed class JwtAuthOptions
{
    public const string SectionName = "Jwt";
    public required string Issuer { get; init; }
    public required string Audience { get; init; }
    public required string Key { get; init; }
    public int ExpirationInMinutes { get; init; }
    public int RefreshTokenExpirationDays { get; init; }

    /// <summary>Absolute session limit: after this many days from sign-in the user must sign in again.</summary>
    public int RefreshTokenMaxLifetimeDays { get; init; } = 30;

    /// <summary>
    /// A rotated token presented again within this many seconds is treated as a race between tabs
    /// (rejected, session kept). Later reuse is treated as theft and ends the session.
    /// </summary>
    public int RefreshTokenReuseGraceSeconds { get; init; } = 30;
}
