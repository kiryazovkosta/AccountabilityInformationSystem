using System.Text.RegularExpressions;
using AccountabilityInformationSystem.Api.Features.ExciseNoms.ApCodes.Create;
using AccountabilityInformationSystem.Api.Features.ExciseNoms.Shared.Create;
using AccountabilityInformationSystem.Api.Features.ExciseNoms.Shared.CreateBatch;
using AccountabilityInformationSystem.Api.Features.Family.WarrantyBrands.Create;
using AccountabilityInformationSystem.Api.Features.Flow.Ikunks.Create;
using AccountabilityInformationSystem.Api.Features.Flow.Ikunks.Update;
using AccountabilityInformationSystem.Api.Features.Flow.MeasurementPoints.Update;
using AccountabilityInformationSystem.Api.Features.Warehouses.Update;
using AccountabilityInformationSystem.Api.Shared.Constants;
using AccountabilityInformationSystem.UnitTests.Fakes;
using FluentValidation.Results;

namespace AccountabilityInformationSystem.UnitTests.Validators;

public sealed class InputRuleTests
{
    private readonly FakeBusinessClock _clock = new();

    [Theory] // AIS-089
    [InlineData(EntitiesConstants.ExciseNumberPattern, "BGNCA12345678")]
    [InlineData(EntitiesConstants.ControlPointPattern, "BGNCA12345678901234")]
    [InlineData(EntitiesConstants.PersonNamePattern, "Иван")]
    [InlineData(EntitiesConstants.ProductConstant.CodePattern, "123456")]
    [InlineData(EntitiesConstants.ApCodeConstants.CodePattern, "A100")]
    [InlineData(EntitiesConstants.BrandNameConstants.CodePattern, "A12345")]
    [InlineData(EntitiesConstants.CnCodeConstants.CodePattern, "12345678")]
    public void Patterns_AcceptTheValue_ButNotWithALineBreakAtTheEnd(string pattern, string value)
    {
        Assert.Matches(new Regex(pattern), value);
        Assert.DoesNotMatch(new Regex(pattern), value + "\n");
    }

    [Fact] // AIS-089
    public void Batch_RefusesANullEntry()
    {
        CreateExciseNomenclatureBatchRequestValidator<CreateApCodeNomenclatureRequest> validator = new(new CreateApCodeNomenclatureRequestValidator());
        CreateExciseNomenclatureBatchRequest<CreateApCodeNomenclatureRequest> request = new() { Entries = [null!] };

        Assert.Contains(validator.Validate(request).Errors, e => e.ErrorMessage == "An entry cannot be null.");
    }

    [Theory] // AIS-091
    [InlineData(EntitiesConstants.NameMaxLength + 1, true)]
    [InlineData(EntitiesConstants.FullNameMaxLength, true)]
    [InlineData(EntitiesConstants.FullNameMaxLength + 1, false)]
    public void UpdateIkunk_AcceptsAFullNameUpToItsOwnLimit(int length, bool valid) =>
        Assert.Equal(valid, new UpdateIkunkRequestValidator(_clock).Validate(new UpdateIkunkRequest { FullName = new string('a', length) }).IsValid);

    [Fact] // AIS-090
    public void ActiveTo_IsComparedWithTheBusinessDate()
    {
        DateOnly today = FakeBusinessClock.Date;

        Assert.False(new UpdateIkunkRequestValidator(_clock).Validate(new UpdateIkunkRequest { ActiveTo = today }).IsValid);
        Assert.True(new UpdateIkunkRequestValidator(_clock).Validate(new UpdateIkunkRequest { ActiveTo = today.AddDays(1) }).IsValid);
        Assert.False(new UpdateWarehouseRequestValidator(_clock).Validate(new UpdateWarehouseRequest { ActiveTo = today }).IsValid);
        Assert.True(new UpdateWarehouseRequestValidator(_clock).Validate(new UpdateWarehouseRequest { ActiveTo = today.AddDays(1) }).IsValid);
        Assert.False(new UpdateMeasurementPointRequestValidator(_clock).Validate(new UpdateMeasurementPointRequest { ActiveTo = today }).IsValid);
        Assert.True(new UpdateMeasurementPointRequestValidator(_clock).Validate(new UpdateMeasurementPointRequest { ActiveTo = today.AddDays(1) }).IsValid);
    }

    [Theory] // AIS-096
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("https://example.com/logo.png", true)]
    [InlineData("http://example.com/logo.png", false)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("data:text/html,x", false)]
    [InlineData("//example.com/logo.png", false)]
    [InlineData("C:\\fakepath\\me.png", false)]
    public void Logo_MustBeAnHttpsAddress(string? logo, bool valid)
    {
        ValidationResult result = new CreateWarrantyBrandRequestValidator().Validate(new CreateWarrantyBrandRequest { Name = "Acme", Logo = logo });

        Assert.Equal(valid, result.IsValid);
    }
}
