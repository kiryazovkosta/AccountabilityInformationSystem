using AccountabilityInformationSystem.Api.Settings;

namespace AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;

/// <summary>
/// How long the browser keeps the auth cookies. They follow the Jwt settings, so a cookie never
/// outlives the token in it or disappears while the token is still valid.
/// </summary>
internal static class AuthCookieLifetimes
{
    /// <summary>Used when Jwt:ExpirationInMinutes is not set (or not positive).</summary>
    public const int DefaultAccessTokenMinutes = 30;

    /// <summary>Used when Jwt:RefreshTokenExpirationDays is not set (or not positive).</summary>
    public const int DefaultRefreshTokenDays = 7;

    public static TimeSpan AccessToken(JwtAuthOptions options) =>
        TimeSpan.FromMinutes(options.ExpirationInMinutes > 0 ? options.ExpirationInMinutes : DefaultAccessTokenMinutes);

    public static TimeSpan RefreshToken(JwtAuthOptions options) =>
        TimeSpan.FromDays(options.RefreshTokenExpirationDays > 0 ? options.RefreshTokenExpirationDays : DefaultRefreshTokenDays);
}
