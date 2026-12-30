using AccountabilityInformationSystem.Api.Domain.Entities.Flow;
using AccountabilityInformationSystem.Api.Shared.Services.Clocking;
using AccountabilityInformationSystem.Api.Shared.Services.Mapping;

namespace AccountabilityInformationSystem.Api.Features.Flow.MeasurementPointsData.Create;

public sealed record CreateMeasuringPointDataRequest : IMapTo<MeasurementPointData>, IMapCustom
{
    public required string MeasurementPointId { get; init; }
    public required int Number { get; init; }

    /// <summary>In UTC. A time without a zone is read as UTC (AIS-078).</summary>
    public required DateTime BeginTime { get; init => field = UtcTime.From(value); }

    /// <inheritdoc cref="BeginTime"/>
    public required DateTime EndTime { get; init => field = UtcTime.From(value); }
    public required FlowDirectionType FlowDirectionType { get; init; }
    public required string ProductId { get; init; }
    public decimal? TotalizerBeginGrossObservableVolume { get; init; }
    public decimal? TotalizerEndGrossObservableVolume { get; init; }
    public decimal? TotalizerBeginGrossStandardVolume { get; init; }
    public decimal? TotalizerEndGrossStandardVolume { get; init; }
    public decimal? TotalizerBeginMass { get; init; }
    public decimal? TotalizerEndMass { get; init; }
    public decimal? GrossObservableVolume { get; init; }
    public decimal? GrossStandardVolume { get; init; }
    public decimal? Mass { get; init; }
    public decimal? AverageObservableDensity { get; init; }
    public decimal? AverageReferenceDensity { get; init; }
    public decimal? AverageTemperature { get; init; }
    public decimal? AlcoholContent { get; init; }
    public string? BatchNumber { get; init; }
    public string? ExternalId { get; init; }

    public void CreateMappings(Mapster.TypeAdapterConfig config) =>
        config.NewConfig<CreateMeasuringPointDataRequest, MeasurementPointData>()
            .Map(dest => dest.Id, _ => $"md_{Guid.CreateVersion7()}");
}
