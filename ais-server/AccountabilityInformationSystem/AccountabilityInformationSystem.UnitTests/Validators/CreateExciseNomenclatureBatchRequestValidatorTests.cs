using AccountabilityInformationSystem.Api.Features.ExciseNoms.ApCodes.Create;
using AccountabilityInformationSystem.Api.Features.ExciseNoms.Shared.Create;
using AccountabilityInformationSystem.Api.Features.ExciseNoms.Shared.CreateBatch;
using FluentValidation.Results;

namespace AccountabilityInformationSystem.UnitTests.Validators;

/// <summary>AIS-044: a batch has a maximum size.</summary>
public class CreateExciseNomenclatureBatchRequestValidatorTests
{
    private readonly CreateExciseNomenclatureBatchRequestValidator<CreateApCodeNomenclatureRequest> _validator =
        new(new CreateApCodeNomenclatureRequestValidator());

    [Theory]
    [InlineData(1, true)]
    [InlineData(CreateExciseNomenclatureBatchLimits.MaxEntries, true)]
    [InlineData(CreateExciseNomenclatureBatchLimits.MaxEntries + 1, false)]
    [InlineData(0, false)]
    public void Validate_ChecksTheNumberOfEntries(int count, bool valid) =>
        Assert.Equal(valid, Validate(Enumerable.Repeat(Entry("A100"), count)).IsValid);

    [Fact]
    public void Validate_DoesNotCheckTheEntriesOfATooLargeBatch()
    {
        ValidationResult result = Validate(Enumerable.Repeat(Entry("wrong code"), 100_000));

        Assert.Equal("A batch can have at most 500 entries.", Assert.Single(result.Errors).ErrorMessage);
    }

    [Fact]
    public void Validate_StillChecksTheEntriesOfANormalBatch() =>
        Assert.Contains(Validate([Entry("A100"), Entry("wrong code")]).Errors, e => e.PropertyName == "Entries[1].Code");

    [Fact]
    public void Validate_RefusesAMissingList_WithoutAnException() =>
        Assert.False(_validator.Validate(new CreateExciseNomenclatureBatchRequest<CreateApCodeNomenclatureRequest> { Entries = null! }).IsValid);

    private ValidationResult Validate(IEnumerable<CreateApCodeNomenclatureRequest> entries) =>
        _validator.Validate(new CreateExciseNomenclatureBatchRequest<CreateApCodeNomenclatureRequest> { Entries = [.. entries] });

    private static CreateApCodeNomenclatureRequest Entry(string code) =>
        new() { Code = code, DescriptionBg = "Описание", DescriptionEn = "Description", IsUsed = false };
}
