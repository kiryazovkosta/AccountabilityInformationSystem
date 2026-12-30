using FluentValidation;

namespace AccountabilityInformationSystem.Api.Features.ExciseNoms.Shared.Update;

public sealed class UpdateExciseNomenclatureValidator<TUpdateRequest> : AbstractValidator<TUpdateRequest>
    where TUpdateRequest : UpdateExciseNomenclatureRequest
{
    public UpdateExciseNomenclatureValidator(int codeLength, string codePattern, int descriptionMaxLength)
    {
        // Null means "leave as it is"; empty text would erase a required value (AIS-080).
        RuleFor(x => x.Code)
            .NotEmpty()
            .When(x => x.Code is not null)
            .WithMessage("Code must not be empty.");

        RuleFor(x => x.Code)
            .Length(codeLength)
            .When(x => !string.IsNullOrEmpty(x.Code))
            .WithMessage($"Code must be exactlly {codeLength} characters.");

        RuleFor(x => x.Code)
            .Matches(codePattern)
            .When(x => !string.IsNullOrEmpty(x.Code))
            .WithMessage($"Code must to be into {codePattern} format.");

        RuleFor(x => x.DescriptionBg)
            .NotEmpty()
            .When(x => x.DescriptionBg is not null)
            .WithMessage("DescriptionBg must not be empty.");

        RuleFor(x => x.DescriptionBg)
            .MaximumLength(descriptionMaxLength)
            .When(x => !string.IsNullOrEmpty(x.DescriptionBg))
            .WithMessage($"DescriptionBg must not exceed {descriptionMaxLength} characters.");

        RuleFor(x => x.DescriptionEn)
            .NotEmpty()
            .When(x => x.DescriptionEn is not null)
            .WithMessage("DescriptionEn must not be empty.");

        RuleFor(x => x.DescriptionEn)
            .MaximumLength(descriptionMaxLength)
            .When(x => !string.IsNullOrEmpty(x.DescriptionEn))
            .WithMessage($"DescriptionEn must not exceed {descriptionMaxLength} characters.");
    }
}
