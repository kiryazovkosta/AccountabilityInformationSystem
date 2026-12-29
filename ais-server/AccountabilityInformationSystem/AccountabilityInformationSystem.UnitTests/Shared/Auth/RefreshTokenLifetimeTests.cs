using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Settings;

namespace AccountabilityInformationSystem.UnitTests.Shared.Auth;

public sealed class RefreshTokenLifetimeTests
{
    private static readonly DateTime SessionStart = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private static readonly JwtAuthOptions Options = new()
    {
        Issuer = "issuer",
        Audience = "audience",
        Key = "key",
        RefreshTokenExpirationDays = 7,
        RefreshTokenMaxLifetimeDays = 30,
        RefreshTokenReuseGraceSeconds = 30
    };

    [Fact]
    public void Defaults_AreThirtyDaysAndThirtySeconds()
    {
        JwtAuthOptions options = new() { Issuer = "i", Audience = "a", Key = "k" };

        Assert.Equal(30, options.RefreshTokenMaxLifetimeDays);
        Assert.Equal(30, options.RefreshTokenReuseGraceSeconds);
    }

    [Fact]
    public void NextExpiry_SlidesSevenDays_WhenFarFromAbsoluteLimit()
    {
        DateTime now = SessionStart.AddDays(3);

        Assert.Equal(now.AddDays(7), RefreshTokenLifetime.NextExpiry(now, SessionStart, Options));
    }

    [Theory]
    [InlineData(23.5)]
    [InlineData(29)]
    [InlineData(29.99)]
    public void NextExpiry_StopsAtAbsoluteLimit_NearTheEndOfTheSession(double daysIntoSession)
    {
        DateTime now = SessionStart.AddDays(daysIntoSession);

        Assert.Equal(SessionStart.AddDays(30), RefreshTokenLifetime.NextExpiry(now, SessionStart, Options));
    }

    [Fact]
    public void NextExpiry_AtLogin_IsSlidingWindow()
    {
        Assert.Equal(SessionStart.AddDays(7), RefreshTokenLifetime.NextExpiry(SessionStart, SessionStart, Options));
    }

    [Fact]
    public void SessionEndsAt_IsStartPlusMaxLifetime()
    {
        Assert.Equal(SessionStart.AddDays(30), RefreshTokenLifetime.SessionEndsAt(SessionStart, Options));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(30, true)]
    [InlineData(31, false)]
    [InlineData(3600, false)]
    public void IsReuseWithinGrace_UsesConfiguredSeconds(int secondsSinceRotation, bool expected)
    {
        DateTime rotatedAt = SessionStart;

        Assert.Equal(expected, RefreshTokenLifetime.IsReuseWithinGrace(rotatedAt.AddSeconds(secondsSinceRotation), rotatedAt, Options));
    }

    [Fact]
    public void IsReuseWithinGrace_IsFalse_WhenNeverRotated()
    {
        Assert.False(RefreshTokenLifetime.IsReuseWithinGrace(SessionStart, null, Options));
    }
}
