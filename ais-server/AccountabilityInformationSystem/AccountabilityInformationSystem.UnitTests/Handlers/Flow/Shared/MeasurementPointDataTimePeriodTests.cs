using AccountabilityInformationSystem.Api.Domain.Entities.Flow;
using AccountabilityInformationSystem.Api.Features.Flow.MeasurementPointsData.Shared;

namespace AccountabilityInformationSystem.UnitTests.Handlers.Flow.Shared;

/// <summary>AIS-079: each date of the period filter works on its own.</summary>
public sealed class MeasurementPointDataTimePeriodTests
{
    [Theory]
    [InlineData(null, null, "1,2,3")]
    [InlineData("2026-05-02", null, "2,3")]
    [InlineData(null, "2026-05-02", "1,2")]
    [InlineData("2026-05-02", "2026-05-02", "2")]
    [InlineData("2026-05-04", null, "")]
    public void SetTimePeriod_FiltersByTheGivenDates(string? begin, string? end, string expected)
    {
        IQueryable<MeasurementPointData> rows = new[] { 1, 2, 3 }
            .Select(day => new MeasurementPointData { Number = day, EndTime = new DateTime(2026, 5, day, 0, 0, 0, DateTimeKind.Utc) })
            .AsQueryable();

        IEnumerable<long> found = rows.SetTimePeriod(Date(begin), Date(end)).Select(r => (long)r.Number);

        Assert.Equal(expected, string.Join(',', found));
    }

    private static DateTime? Date(string? value) =>
        value is null ? null : DateTime.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
}
