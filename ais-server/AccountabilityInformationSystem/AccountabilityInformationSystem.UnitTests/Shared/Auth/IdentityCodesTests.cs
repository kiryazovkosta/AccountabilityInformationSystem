using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;

namespace AccountabilityInformationSystem.UnitTests.Shared.Auth;

public sealed class IdentityCodesTests
{
    [Fact]
    public void TryDecode_ReadsWhatEncodeWrote()
    {
        const string token = "CfDJ8+token/with=padding";

        Assert.True(IdentityCodes.TryDecode(IdentityCodes.Encode(token), out string decoded));
        Assert.Equal(token, decoded);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("a")]
    [InlineData("%%%")]
    [InlineData("a b")]
    public void TryDecode_RejectsMalformedCodes(string? code)
    {
        Assert.False(IdentityCodes.TryDecode(code, out string token));
        Assert.Equal(string.Empty, token);
    }
}
