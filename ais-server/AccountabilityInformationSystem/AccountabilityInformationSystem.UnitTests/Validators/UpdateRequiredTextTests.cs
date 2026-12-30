using AccountabilityInformationSystem.Api.Features.Flow.MeasurementPoints.Update;
using AccountabilityInformationSystem.Api.Features.Warehouses.Update;
using AccountabilityInformationSystem.UnitTests.Fakes;

namespace AccountabilityInformationSystem.UnitTests.Validators;

/// <summary>AIS-080: in an update null leaves the value as it is, and empty text is refused for a required value.</summary>
public sealed class UpdateRequiredTextTests
{
    public static TheoryData<string> EmptyTexts => ["", "   "];

    [Theory]
    [MemberData(nameof(EmptyTexts))]
    public void Warehouse_RefusesEmptyText(string empty)
    {
        UpdateWarehouseRequest request = new() { Name = empty, FullName = empty, ExciseNumber = empty };

        IEnumerable<string> failed = new UpdateWarehouseRequestValidator(new FakeBusinessClock()).Validate(request).Errors.Select(e => e.PropertyName).Distinct();

        Assert.Equal(["ExciseNumber", "FullName", "Name"], failed.Order(StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(EmptyTexts))]
    public void MeasurementPoint_RefusesEmptyText(string empty)
    {
        UpdateMeasurementPointRequest request = new() { Name = empty, FullName = empty, ControlPoint = empty, IkunkId = empty };

        IEnumerable<string> failed = new UpdateMeasurementPointRequestValidator(new FakeBusinessClock()).Validate(request).Errors.Select(e => e.PropertyName).Distinct();

        Assert.Equal(["ControlPoint", "FullName", "IkunkId", "Name"], failed.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void MissingValues_AreAccepted()
    {
        Assert.True(new UpdateWarehouseRequestValidator(new FakeBusinessClock()).Validate(new UpdateWarehouseRequest { OrderPosition = 2 }).IsValid);
        Assert.True(new UpdateMeasurementPointRequestValidator(new FakeBusinessClock()).Validate(new UpdateMeasurementPointRequest { OrderPosition = 2 }).IsValid);
    }
}
