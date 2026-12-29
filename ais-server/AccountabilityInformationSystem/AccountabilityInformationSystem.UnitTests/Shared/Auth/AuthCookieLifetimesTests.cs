using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Settings;

namespace AccountabilityInformationSystem.UnitTests.Shared.Auth;

public sealed class AuthCookieLifetimesTests
{
    private static JwtAuthOptions Options(int minutes, int days) => new()
    {
        Issuer = "i", Audience = "a", Key = "k", ExpirationInMinutes = minutes, RefreshTokenExpirationDays = days
    };

    [Fact]
    public void Cookies_FollowTheJwtSettings()
    {
        JwtAuthOptions options = Options(45, 3);

        Assert.Equal(TimeSpan.FromMinutes(45), AuthCookieLifetimes.AccessToken(options));
        Assert.Equal(TimeSpan.FromDays(3), AuthCookieLifetimes.RefreshToken(options));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-5, -1)]
    public void Cookies_UseDefaults_WhenTheSettingsAreMissing(int minutes, int days)
    {
        JwtAuthOptions options = Options(minutes, days);

        Assert.Equal(TimeSpan.FromMinutes(30), AuthCookieLifetimes.AccessToken(options));
        Assert.Equal(TimeSpan.FromDays(7), AuthCookieLifetimes.RefreshToken(options));
    }
}
