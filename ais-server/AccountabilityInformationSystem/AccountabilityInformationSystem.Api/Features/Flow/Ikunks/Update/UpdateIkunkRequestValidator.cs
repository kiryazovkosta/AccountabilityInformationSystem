using AccountabilityInformationSystem.Api.Shared.Constants;
using AccountabilityInformationSystem.Api.Shared.Services.Clocking;
using FluentValidation;

namespace AccountabilityInformationSystem.Api.Features.Flow.Ikunks.Update;

internal sealed class UpdateIkunkRequestValidator : AbstractValidator<UpdateIkunkRequest>
{
    public UpdateIkunkRequestValidator(IBusinessClock clock)
    {
        When(req => req.Name is not null, () =>
        {
            RuleFor(x => x.Name)
                .NotEmpty()
                .WithMessage("'Name' must not be empty.");
            RuleFor(x => x.Name)
                .MaximumLength(EntitiesConstants.NameMaxLength)
                .WithMessage($"'Name' must not exceed {EntitiesConstants.NameMaxLength} characters.");
        });

        When(req => req.FullName is not null, () =>
        {
            RuleFor(x => x.FullName)
                .NotEmpty()
                .WithMessage("'Full Name' must not be empty.");

            RuleFor(x => x.FullName)
                .MaximumLength(EntitiesConstants.FullNameMaxLength)
                .WithMessage($"'Full Name' must not exceed {EntitiesConstants.FullNameMaxLength} characters.");
        });

        When(req => req.Description is not null, () =>
        {
            RuleFor(x => x.Description)
                .NotEmpty()
                .WithMessage("'Description' must not be empty.");

            RuleFor(x => x.Description)
                .MaximumLength(EntitiesConstants.DescriptionMaxLength)
                .WithMessage($"'Description' must not exceed {EntitiesConstants.DescriptionMaxLength} characters.");
        });

        RuleFor(req => req.OrderPosition)
            .GreaterThanOrEqualTo(EntitiesConstants.OrderPositionMinValue)
            .When(req => req.OrderPosition.HasValue)
            .WithMessage($"'Order Position' must be at least {EntitiesConstants.OrderPositionMinValue}.");

        When(req => req.ActiveFrom.HasValue && req.ActiveTo.HasValue, () =>
        {
            RuleFor(req => req.ActiveFrom)
                .LessThan(req => req.ActiveTo)
                .WithMessage("'Active From' must be earlier than 'Active To'.");
        });

        When(req => req.ActiveTo.HasValue, () =>
        {
            RuleFor(req => req.ActiveTo)
                .Must(date => date > clock.Today)
                .WithMessage("'Active To' must be a future date.");
        });

        When(req => req.WarehouseId is not null, () =>
        {
            RuleFor(x => x.WarehouseId)
                .NotEmpty()
                .WithMessage("'WarehouseId' must not be empty.");
            RuleFor(x => x.WarehouseId)
                .MaximumLength(EntitiesConstants.IdMaxLength)
                .WithMessage($"'WarehouseId' must not exceed {EntitiesConstants.IdMaxLength} characters.");
        });
    }
}
