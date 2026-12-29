using System.ComponentModel.DataAnnotations;
using System.Text;

namespace AccountabilityInformationSystem.Api.Settings;

public sealed class JwtAuthOptions : IValidatableObject
{
    public const string SectionName = "Jwt";

    /// <summary>HMAC-SHA512 needs a key of at least 512 bits; the token library refuses to sign with less.</summary>
    public const int MinKeyBytes = 64;

    [Required(ErrorMessage = "Jwt:Issuer is missing.")]
    public required string Issuer { get; init; }
    [Required(ErrorMessage = "Jwt:Audience is missing.")]
    public required string Audience { get; init; }
    [Required(ErrorMessage = "Jwt:Key is missing.")]
    public required string Key { get; init; }
    [Range(1, int.MaxValue, ErrorMessage = "Jwt:ExpirationInMinutes must be at least 1.")]
    public int ExpirationInMinutes { get; init; } = 30;
    [Range(1, int.MaxValue, ErrorMessage = "Jwt:RefreshTokenExpirationDays must be at least 1.")]
    public int RefreshTokenExpirationDays { get; init; } = 7;

    /// <summary>Absolute session limit: after this many days from sign-in the user must sign in again.</summary>
    [Range(1, int.MaxValue, ErrorMessage = "Jwt:RefreshTokenMaxLifetimeDays must be at least 1.")]
    public int RefreshTokenMaxLifetimeDays { get; init; } = 30;

    /// <summary>
    /// A rotated token presented again within this many seconds is treated as a race between tabs
    /// (rejected, session kept). Later reuse is treated as theft and ends the session.
    /// </summary>
    [Range(0, int.MaxValue, ErrorMessage = "Jwt:RefreshTokenReuseGraceSeconds cannot be negative.")]
    public int RefreshTokenReuseGraceSeconds { get; init; } = 30;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // The message names the setting and never contains the key.
        if (Encoding.UTF8.GetByteCount(Key) < MinKeyBytes)
        {
            yield return new ValidationResult($"Jwt:Key must be at least {MinKeyBytes} bytes.", [nameof(Key)]);
        }
    }
}
