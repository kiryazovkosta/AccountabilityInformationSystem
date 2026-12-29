using AccountabilityInformationSystem.Api.Features.Identity.Auth.TwoFactor;

namespace AccountabilityInformationSystem.UnitTests.Shared.Auth;

public sealed class TwoFactorSetupTokensTests
{
    [Fact]
    public void Parse_PlainUserId_IsFirstEnrolment()
    {
        Assert.Equal(("0b3c-user", false), TwoFactorSetupTokens.Parse("0b3c-user"));
    }

    [Fact]
    public void ForReenrollment_RoundTrips()
    {
        Assert.Equal(("0b3c-user", true), TwoFactorSetupTokens.Parse(TwoFactorSetupTokens.ForReenrollment("0b3c-user")));
    }

    [Fact]
    public void Parse_IsCaseSensitive()
    {
        Assert.False(TwoFactorSetupTokens.Parse("REENROLL:0b3c-user").IsReenrollment);
    }
}
