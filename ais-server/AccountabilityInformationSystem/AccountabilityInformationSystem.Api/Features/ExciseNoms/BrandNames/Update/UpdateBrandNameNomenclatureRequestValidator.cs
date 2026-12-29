using AccountabilityInformationSystem.Api.Features.ExciseNoms.Shared.Update;
using AccountabilityInformationSystem.Api.Shared.Constants;
using FluentValidation;

namespace AccountabilityInformationSystem.Api.Features.ExciseNoms.BrandNames.Update;

public sealed class UpdateBrandNameNomenclatureRequestValidator : AbstractValidator<UpdateBrandNameNomenclatureRequest>
{
    public UpdateBrandNameNomenclatureRequestValidator()
    {
        Include(new UpdateExciseNomenclatureValidator<UpdateBrandNameNomenclatureRequest>(
            EntitiesConstants.BrandNameConstants.CodeLength,
            EntitiesConstants.BrandNameConstants.CodePattern,
            EntitiesConstants.BrandNameConstants.DescriptionMaxlength));
    }
}
