using AccountabilityInformationSystem.Api.Shared.Services.Clocking;

namespace AccountabilityInformationSystem.UnitTests.Fakes;

/// <summary>A business date that is not the server's date, so a rule that uses the wrong one fails its test.</summary>
public sealed class FakeBusinessClock : IBusinessClock
{
    public static readonly DateOnly Date = new(2040, 6, 15);

    public DateOnly Today => Date;

    public DateOnly DateOf(DateTime utc) => DateOnly.FromDateTime(utc);
}
