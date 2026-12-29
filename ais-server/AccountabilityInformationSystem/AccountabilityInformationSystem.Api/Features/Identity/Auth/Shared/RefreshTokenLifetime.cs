using AccountabilityInformationSystem.Api.Settings;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;

/// <summary>AIS-012: sliding refresh expiry capped by an absolute session lifetime.</summary>
public static class RefreshTokenLifetime
{
    public static DateTime SessionEndsAt(DateTime sessionStartedAt, JwtAuthOptions options) =>
        sessionStartedAt.AddDays(options.RefreshTokenMaxLifetimeDays);

    public static DateTime NextExpiry(DateTime now, DateTime sessionStartedAt, JwtAuthOptions options)
    {
        DateTime sliding = now.AddDays(options.RefreshTokenExpirationDays);
        DateTime absolute = SessionEndsAt(sessionStartedAt, options);
        return sliding < absolute ? sliding : absolute;
    }

    public static bool IsReuseWithinGrace(DateTime now, DateTime? rotatedAt, JwtAuthOptions options) =>
        rotatedAt is not null && now - rotatedAt.Value <= TimeSpan.FromSeconds(options.RefreshTokenReuseGraceSeconds);
}
