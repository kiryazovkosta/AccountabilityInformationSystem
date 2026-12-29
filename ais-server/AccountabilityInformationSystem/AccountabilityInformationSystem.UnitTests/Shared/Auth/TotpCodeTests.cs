using System.Globalization;
using System.Text;
using AccountabilityInformationSystem.Api.Infrastructure.Data.Identity;

namespace AccountabilityInformationSystem.UnitTests.Shared.Auth;

public class TotpCodeTests
{
    private const string RfcSecret = "12345678901234567890";
    private const string RfcSecretBase32 = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
    private static readonly DateTimeOffset Now = DateTimeOffset.FromUnixTimeSeconds(1_111_111_109);

    private static string CodeAt(long step) =>
        TotpCode.Compute(Encoding.ASCII.GetBytes(RfcSecret), step).ToString("D6", CultureInfo.InvariantCulture);

    // RFC 6238 appendix B (SHA-1), last 6 of the 8 digits.
    [Theory]
    [InlineData(59, "287082")]
    [InlineData(1_111_111_109, "081804")]
    [InlineData(1_234_567_890, "005924")]
    [InlineData(2_000_000_000, "279037")]
    [InlineData(20_000_000_000, "353130")]
    public void MatchesTheRfcTestVectors(long unixTime, string code)
    {
        DateTimeOffset time = DateTimeOffset.FromUnixTimeSeconds(unixTime);

        Assert.Equal(code, CodeAt(TotpCode.StepAt(time)));
        Assert.Equal(TotpCode.StepAt(time), TotpCode.FindStep(RfcSecretBase32, code, time));
    }

    [Theory]
    [InlineData(-3, false)]
    [InlineData(-2, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void AcceptsTwoStepsOfClockDrift(int offset, bool accepted)
    {
        long step = TotpCode.StepAt(Now) + offset;

        Assert.Equal(accepted ? step : null, TotpCode.FindStep(RfcSecretBase32, CodeAt(step), Now));
    }

    [Fact]
    public void RefusesTheLastUsedStepAndOlderOnes_ButAcceptsTheNext()
    {
        long current = TotpCode.StepAt(Now);

        Assert.Null(TotpCode.FindStep(RfcSecretBase32, CodeAt(current - 1), Now, lastUsedStep: current));
        Assert.Null(TotpCode.FindStep(RfcSecretBase32, CodeAt(current), Now, lastUsedStep: current));
        Assert.Equal(current + 1, TotpCode.FindStep(RfcSecretBase32, CodeAt(current + 1), Now, lastUsedStep: current));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abcdef")]
    [InlineData("-81804")]
    [InlineData("99999999999999")]
    public void RefusesTextThatIsNotACode(string? code) =>
        Assert.Null(TotpCode.FindStep(RfcSecretBase32, code, Now));
}
