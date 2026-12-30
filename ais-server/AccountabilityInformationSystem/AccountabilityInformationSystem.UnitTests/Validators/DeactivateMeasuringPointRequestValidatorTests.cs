using AccountabilityInformationSystem.Api.Features.Flow.MeasurementPoints.Deactivate;
using AccountabilityInformationSystem.UnitTests.Fakes;
using FluentValidation.Results;

namespace AccountabilityInformationSystem.UnitTests.Validators;

public sealed class DeactivateMeasuringPointRequestValidatorTests
{
    private readonly DeactivateMeasuringPointRequestValidator _validator = new(new FakeBusinessClock());

    [Fact]
    public async Task Validate_ShouldSuccess_WhenActiveToIsToday()
    {
        DeactivateMeasuringPointRequest request = new() { ActiveTo = FakeBusinessClock.Date };

        ValidationResult result = await _validator.ValidateAsync(request, CancellationToken.None);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public async Task Validate_ShouldSuccess_WhenActiveToIsInTheFuture()
    {
        DeactivateMeasuringPointRequest request = new() { ActiveTo = FakeBusinessClock.Date.AddDays(10) };

        ValidationResult result = await _validator.ValidateAsync(request, CancellationToken.None);

        Assert.True(result.IsValid);
        Assert.Empty(result.Errors);
    }

    [Fact]
    public async Task Validate_ShouldFail_WhenActiveToIsInThePast()
    {
        DeactivateMeasuringPointRequest request = new() { ActiveTo = FakeBusinessClock.Date.AddDays(-1) };

        ValidationResult result = await _validator.ValidateAsync(request, CancellationToken.None);

        Assert.False(result.IsValid);
        Assert.Contains(nameof(DeactivateMeasuringPointRequest.ActiveTo), result.Errors.Select(e => e.PropertyName));
    }
}
