namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.TwoFactor;

/// <summary>
/// Payload of a two-factor setup token. A normal token (first enrolment) carries only the user id. A token issued
/// after a recovery code (AIS-014) is marked as a re-enrolment: 2FA stays on while the user sets up the new
/// authenticator, and only such a token may replace the key of an account that already has 2FA.
/// </summary>
public static class TwoFactorSetupTokens
{
    private const string ReenrollmentPrefix = "reenroll:";

    public static string ForReenrollment(string userId) => ReenrollmentPrefix + userId;

    public static (string UserId, bool IsReenrollment) Parse(string payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        return payload.StartsWith(ReenrollmentPrefix, StringComparison.Ordinal)
            ? (payload[ReenrollmentPrefix.Length..], true)
            : (payload, false);
    }
}
