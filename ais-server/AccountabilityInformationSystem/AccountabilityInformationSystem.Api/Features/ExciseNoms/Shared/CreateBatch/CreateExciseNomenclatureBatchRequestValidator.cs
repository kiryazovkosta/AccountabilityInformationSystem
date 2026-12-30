using AccountabilityInformationSystem.Api.Features.ExciseNoms.Shared.Create;
using FluentValidation;

namespace AccountabilityInformationSystem.Api.Features.ExciseNoms.Shared.CreateBatch;

public sealed class CreateExciseNomenclatureBatchRequestValidator<TCreateRequest>
    : AbstractValidator<CreateExciseNomenclatureBatchRequest<TCreateRequest>>
    where TCreateRequest : CreateExciseNomenclatureRequest
{
    public CreateExciseNomenclatureBatchRequestValidator(IValidator<TCreateRequest> entryValidator)
    {
        RuleFor(x => x.Entries)
            .NotNull()
            .WithMessage("Entries list cannot be null.");

        RuleFor(x => x.Entries)
            .NotEmpty()
            .WithMessage("Entries list cannot be empty.");

        RuleFor(x => x.Entries)
            .Must(entries => entries is null || entries.Count <= CreateExciseNomenclatureBatchLimits.MaxEntries)
            .WithMessage($"A batch can have at most {CreateExciseNomenclatureBatchLimits.MaxEntries} entries.");

        // Do not spend time on the entries of a batch that is refused anyway.
        RuleForEach(x => x.Entries)
            .NotNull()
            .WithMessage("An entry cannot be null.")
            .SetValidator(entryValidator)
            .When(x => x.Entries is { Count: <= CreateExciseNomenclatureBatchLimits.MaxEntries });
    }
}
