using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;
using AccountabilityInformationSystem.Api.Shared.Services.Clocking;
using Microsoft.Extensions.Time.Testing;

namespace AccountabilityInformationSystem.UnitTests.Shared.Clock;

public sealed class BusinessClockTests
{
    private static readonly TimeZoneInfo Sofia = BusinessClock.FindTimeZone("Europe/Sofia");

    [Theory]
    [InlineData("2026-12-31T21:59:59Z", "2026-12-31")] // 23:59:59 in Sofia (UTC+2)
    [InlineData("2026-12-31T22:00:00Z", "2027-01-01")] // midnight in Sofia, still Dec 31 in UTC
    [InlineData("2026-07-31T20:59:59Z", "2026-07-31")] // summer time, UTC+3
    [InlineData("2026-07-31T21:00:00Z", "2026-08-01")]
    public void Today_IsTheDateInSofia(string utc, string expected)
    {
        FakeTimeProvider time = new(DateTimeOffset.Parse(utc, System.Globalization.CultureInfo.InvariantCulture));

        BusinessClock clock = new(time, Sofia);

        Assert.Equal(DateOnly.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), clock.Today);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void FindTimeZone_DefaultsToSofia(string? id)
    {
        Assert.Equal(Sofia.BaseUtcOffset, BusinessClock.FindTimeZone(id).BaseUtcOffset);
        Assert.Equal(BusinessClock.DefaultTimeZoneId, "Europe/Sofia");
    }

    [Fact]
    public void FindTimeZone_RejectsAnUnknownZone()
    {
        Assert.Throws<InvalidOperationException>(() => BusinessClock.FindTimeZone("Mars/Olympus"));
    }

    [Theory]
    [InlineData("2026-12-29", "2026-12-29", WarrantyStatus.Active)]   // last day still covered
    [InlineData("2026-12-29", "2026-12-28", WarrantyStatus.Active)]
    [InlineData("2026-12-29", "2026-12-30", WarrantyStatus.Deactive)]
    public void StatusFor_IsActiveUpToAndIncludingTheEndDate(string end, string today, WarrantyStatus expected)
    {
        Assert.Equal(expected, WarrantyRecord.StatusFor(
            DateOnly.Parse(end, System.Globalization.CultureInfo.InvariantCulture),
            DateOnly.Parse(today, System.Globalization.CultureInfo.InvariantCulture)));
    }
}
