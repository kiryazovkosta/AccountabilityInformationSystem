using AccountabilityInformationSystem.Api.Shared.Services.Clocking;
using FluentValidation;

namespace AccountabilityInformationSystem.Api.Features.Flow.MeasurementPoints.Deactivate;

internal sealed class DeactivateMeasuringPointRequestValidator : AbstractValidator<DeactivateMeasuringPointRequest>
{
    public DeactivateMeasuringPointRequestValidator(IBusinessClock clock)
    {
        RuleFor(x => x.ActiveTo)
            .Must(date => date >= clock.Today)
            .WithMessage("Active to date must be today or in the future.");
    }
}
