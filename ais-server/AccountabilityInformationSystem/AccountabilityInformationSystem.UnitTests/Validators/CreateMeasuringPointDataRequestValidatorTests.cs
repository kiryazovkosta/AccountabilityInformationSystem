using AccountabilityInformationSystem.Api.Features.Flow.MeasurementPointsData.Create;
using FluentValidation.Results;
using Microsoft.Extensions.Time.Testing;

namespace AccountabilityInformationSystem.UnitTests.Validators;

/// <summary>AIS-076, AIS-077 and AIS-088.</summary>
public sealed class CreateMeasuringPointDataRequestValidatorTests
{
    private static readonly DateTime Now = new(2026, 5, 2, 12, 0, 0, DateTimeKind.Utc);
    private readonly CreateMeasuringPointDataRequestValidator _validator = new(new FakeTimeProvider(Now));

    private static readonly CreateMeasuringPointDataRequest Valid = new()
    {
        MeasurementPointId = "mp_1",
        Number = 1,
        BeginTime = Now.AddHours(-2),
        EndTime = Now.AddHours(-1),
        FlowDirectionType = 0,
        ProductId = "pr_1"
    };

    public static TheoryData<string, CreateMeasuringPointDataRequest> Refused => new()
    {
        { "Mass", Valid with { Mass = -0.001m } },
        { "Mass", Valid with { Mass = 0.0001m } },
        { "GrossObservableVolume", Valid with { GrossObservableVolume = -1 } },
        { "GrossStandardVolume", Valid with { GrossStandardVolume = -1 } },
        { "TotalizerBeginMass", Valid with { TotalizerBeginMass = -1 } },
        { "TotalizerEndGrossStandardVolume", Valid with { TotalizerEndGrossStandardVolume = 1_000_000_000_000_000m } },
        { "AverageTemperature", Valid with { AverageTemperature = -300 } },
        { "AverageTemperature", Valid with { AverageTemperature = 301 } },
        { "AlcoholContent", Valid with { AlcoholContent = 100.001m } },
        { "AverageObservableDensity", Valid with { AverageObservableDensity = -1 } },
        { "AverageReferenceDensity", Valid with { AverageReferenceDensity = 0.8345678m } },
        { "BatchNumber", Valid with { BatchNumber = new string('a', 101) } },
        { "ExternalId", Valid with { ExternalId = new string('a', 101) } },
        { "EndTime", Valid with { EndTime = Now.AddDays(1).AddSeconds(1) } },
    };

    public static TheoryData<CreateMeasuringPointDataRequest> Accepted =>
    [
        Valid,
        Valid with { AverageTemperature = -20.5m, AlcoholContent = 96.123m, AverageObservableDensity = 834.561234m, Mass = 0 },
        Valid with { Mass = 1.500000m },
        Valid with { TotalizerBeginMass = 999_999, TotalizerEndMass = 12 }, // the counter rolled over
        Valid with { BatchNumber = new string('a', 100), ExternalId = "" },
        Valid with { EndTime = Now.AddHours(3) }, // local time sent without a zone
    ];

    [Theory]
    [MemberData(nameof(Refused))]
    public void ImpossibleValue_IsRefused(string field, CreateMeasuringPointDataRequest request)
    {
        ValidationResult result = _validator.Validate(request);

        Assert.Equal([field], result.Errors.Select(e => e.PropertyName).Distinct());
    }

    [Theory]
    [MemberData(nameof(Accepted))]
    public void PossibleValue_IsAccepted(CreateMeasuringPointDataRequest request) =>
        Assert.Empty(_validator.Validate(request).Errors);
}
