using System.Linq.Expressions;
using AccountabilityInformationSystem.Api.Shared.Constants;
using FluentValidation;

namespace AccountabilityInformationSystem.Api.Features.Flow.MeasurementPointsData.Create;

public class CreateMeasuringPointDataRequestValidator : AbstractValidator<CreateMeasuringPointDataRequest>
{
    public CreateMeasuringPointDataRequestValidator(TimeProvider timeProvider)
    {
        RuleFor(x => x.MeasurementPointId).NotEmpty();
        RuleFor(x => x.Number).GreaterThan(0);
        RuleFor(x => x.BeginTime).LessThan(x => x.EndTime);
        RuleFor(x => x.EndTime)
            .Must(end => end <= timeProvider.GetUtcNow().UtcDateTime + MeasurementLimits.FutureTolerance)
            .WithMessage("The measurement must not end in the future.");
        RuleFor(x => x.FlowDirectionType).IsInEnum();
        RuleFor(x => x.ProductId).NotEmpty();
        RuleFor(x => x.BatchNumber).MaximumLength(MeasurementLimits.TextMaxLength);
        RuleFor(x => x.ExternalId).MaximumLength(MeasurementLimits.TextMaxLength);

        // Counters only have to be positive: an end below the begin is allowed, because a counter can roll over.
        Amount(x => x.TotalizerBeginGrossObservableVolume);
        Amount(x => x.TotalizerEndGrossObservableVolume);
        Amount(x => x.TotalizerBeginGrossStandardVolume);
        Amount(x => x.TotalizerEndGrossStandardVolume);
        Amount(x => x.TotalizerBeginMass);
        Amount(x => x.TotalizerEndMass);
        Amount(x => x.GrossObservableVolume);
        Amount(x => x.GrossStandardVolume);
        Amount(x => x.Mass);

        Value(x => x.AverageObservableDensity, 0, MeasurementLimits.DensityMax, MeasurementLimits.DensityDecimals);
        Value(x => x.AverageReferenceDensity, 0, MeasurementLimits.DensityMax, MeasurementLimits.DensityDecimals);
        Value(x => x.AverageTemperature, MeasurementLimits.TemperatureMin, MeasurementLimits.TemperatureMax, MeasurementLimits.Decimals);
        Value(x => x.AlcoholContent, 0, MeasurementLimits.AlcoholContentMax, MeasurementLimits.Decimals);
    }

    private void Amount(Expression<Func<CreateMeasuringPointDataRequest, decimal?>> property)
    {
        RuleFor(property).GreaterThanOrEqualTo(0);
        RuleFor(property).PrecisionScale(MeasurementLimits.TotalDigits, MeasurementLimits.Decimals, ignoreTrailingZeros: true);
    }

    // Values with more decimals than the column are refused, because SQL Server would round them without notice.
    private void Value(Expression<Func<CreateMeasuringPointDataRequest, decimal?>> property, decimal min, decimal max, int decimals)
    {
        RuleFor(property).InclusiveBetween(min, max);
        RuleFor(property).PrecisionScale(MeasurementLimits.TotalDigits, decimals, ignoreTrailingZeros: true);
    }
}
