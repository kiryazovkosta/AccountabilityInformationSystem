using AccountabilityInformationSystem.Api.Features.ExciseNoms.ApCodes.Update;
using AccountabilityInformationSystem.Api.Features.ExciseNoms.Shared.Update;
using AccountabilityInformationSystem.Api.Shared.Constants;
using FluentValidation.Results;

namespace AccountabilityInformationSystem.UnitTests.Validators;

public class UpdateApCodeNomenclatureRequestValidatorTests
{
    private readonly UpdateApCodeNomenclatureRequestValidator _validator = new();

    [Fact]
    public async Task Validate_ShouldSuccess_WhenInputRequestIsValid()
    {
        //Arrange
        UpdateApCodeNomenclatureRequest request = new() { Code = "A100", DescriptionBg = "Описание на български език", DescriptionEn = null, IsUsed = false };

        // Act
        ValidationResult validationResult = await _validator.ValidateAsync(request, CancellationToken.None);

        // Assert
        Assert.True(validationResult.IsValid);
        Assert.Empty(validationResult.Errors);
    }

    [Fact]
    public async Task Validate_ShouldSuccess_WhenInputRequestHasNullCode()
    {
        //Arrange
        UpdateApCodeNomenclatureRequest request = new() { Code = null, DescriptionBg = "Описание на български език", DescriptionEn = null, IsUsed = false };

        // Act
        ValidationResult validationResult = await _validator.ValidateAsync(request, CancellationToken.None);

        // Assert
        Assert.True(validationResult.IsValid);
        Assert.Empty(validationResult.Errors);
    }

    [Fact]
    public async Task Validate_ShouldFail_WhenInputRequestHasEmptyCode()
    {
        //Arrange
        UpdateApCodeNomenclatureRequest request = new() { Code = "", DescriptionBg = "Описание на български език", DescriptionEn = null, IsUsed = false };

        // Act
        ValidationResult validationResult = await _validator.ValidateAsync(request, CancellationToken.None);

        // Assert (AIS-080: null leaves the value as it is, empty text is refused)
        Assert.Equal([nameof(UpdateApCodeNomenclatureRequest.Code)], validationResult.Errors.Select(e => e.PropertyName).Distinct());
    }

    [Fact]
    public async Task Validate_ShouldSuccess_WhenInputRequestHasNullDescriptionBg()
    {
        //Arrange
        UpdateApCodeNomenclatureRequest request = new() { Code = "A100", DescriptionBg = null, DescriptionEn = null, IsUsed = false };

        // Act
        ValidationResult validationResult = await _validator.ValidateAsync(request, CancellationToken.None);

        // Assert
        Assert.True(validationResult.IsValid);
        Assert.Empty(validationResult.Errors);
    }

    [Fact]
    public async Task Validate_ShouldFail_WhenInputRequestHasEmptyDescriptionBg()
    {
        //Arrange
        UpdateApCodeNomenclatureRequest request = new() { Code = "A100", DescriptionBg = "", DescriptionEn = null, IsUsed = false };

        // Act
        ValidationResult validationResult = await _validator.ValidateAsync(request, CancellationToken.None);

        // Assert (AIS-080: null leaves the value as it is, empty text is refused)
        Assert.Equal([nameof(UpdateApCodeNomenclatureRequest.DescriptionBg)], validationResult.Errors.Select(e => e.PropertyName).Distinct());
    }

    [Theory]
    [InlineData("123")]
    [InlineData("A12")]
    [InlineData("12345")]
    [InlineData("A1234")]
    [InlineData("1234")]
    [InlineData("AA12")]
    [InlineData("AAA1")]
    [InlineData("AAAA")]
    public async Task Validate_ShouldFailed_WhenInputRequestHasInvalidCode(string code)
    {
        //Arrange
        UpdateApCodeNomenclatureRequest request = new() { Code = code, DescriptionBg = "Описание на български език", DescriptionEn = null, IsUsed = false };

        // Act
        ValidationResult validationResult = await _validator.ValidateAsync(request, CancellationToken.None);

        // Assert
        Assert.False(validationResult.IsValid);
        Assert.Contains(nameof(UpdateApCodeNomenclatureRequest.Code), validationResult.Errors.Select(e => e.PropertyName).ToList());
    }

    [Fact]
    public async Task Validate_ShouldFailed_WhenInputRequestIncreaseMaximumLengthDescriptionBg()
    {
        //Arrange
        string description = new('a', EntitiesConstants.ApCodeConstants.DescriptionMaxlength + 1);
        UpdateApCodeNomenclatureRequest request = new() { Code = "A100", DescriptionBg = description, DescriptionEn = null, IsUsed = false };

        // Act
        ValidationResult validationResult = await _validator.ValidateAsync(request, CancellationToken.None);

        // Assert
        Assert.False(validationResult.IsValid);
        Assert.Contains(nameof(UpdateApCodeNomenclatureRequest.DescriptionBg), validationResult.Errors.Select(e => e.PropertyName).ToList());
    }

    [Fact]
    public async Task Validate_ShouldFailed_WhenInputRequestIncreasemaximumLengthEnDescription()
    {
        //Arrange
        string description = new('a', EntitiesConstants.ApCodeConstants.DescriptionMaxlength + 1);
        UpdateApCodeNomenclatureRequest request = new() { Code = "A100", DescriptionBg = "Some description", DescriptionEn = description, IsUsed = false };

        // Act
        ValidationResult validationResult = await _validator.ValidateAsync(request, CancellationToken.None);

        // Assert
        Assert.False(validationResult.IsValid);
        Assert.Contains(nameof(UpdateApCodeNomenclatureRequest.DescriptionEn), validationResult.Errors.Select(e => e.PropertyName).ToList());
    }
}
