using System.ComponentModel.DataAnnotations;
using System.Dynamic;
using AccountabilityInformationSystem.Api.Domain.Entities.Flow;
using AccountabilityInformationSystem.Api.Features.Flow.MeasurementPoints.Shared;
using AccountabilityInformationSystem.Api.Settings;
using AccountabilityInformationSystem.Api.Shared.Extensions;
using AccountabilityInformationSystem.Api.Shared.Models;
using AccountabilityInformationSystem.Api.Shared.Services.DataShaping;
using AccountabilityInformationSystem.Api.Shared.Services.Sorting;

namespace AccountabilityInformationSystem.UnitTests.Shared;

public sealed class ListQueryTests
{
    private static readonly SortMapping[] Mappings = [new("id", "Id"), new("name", "Name"), new("orderPosition", "OrderPosition")];

    [Theory]
    [InlineData(null, "a,b,c")]
    [InlineData(",", "a,b,c")] // AIS-085
    [InlineData(" , ,", "a,b,c")]
    [InlineData("orderPosition", "c,a,b")] // AIS-087: a and b have the same position
    [InlineData("orderPosition desc", "a,b,c")]
    [InlineData("id desc", "c,b,a")]
    public void ApplySort_AlwaysGivesAFixedOrder(string? sort, string expected)
    {
        IQueryable<Warehouse> rows = new Warehouse[]
        {
            new() { Id = "b", Name = "x", OrderPosition = 2 },
            new() { Id = "c", Name = "x", OrderPosition = 1 },
            new() { Id = "a", Name = "x", OrderPosition = 2 },
        }.AsQueryable();

        Assert.Equal(expected, string.Join(',', rows.ApplySort(sort, Mappings).Select(w => w.Id)));
    }

    [Theory] // AIS-086
    [InlineData(null, null)]
    [InlineData("abc", "%abc%")]
    [InlineData("50%", "%50\\%%")]
    [InlineData("a_b[c]\\", "%a\\_b\\[c]\\\\%")]
    public void LikePattern_TreatsTheTextAsOrdinaryCharacters(string? search, string? expected) =>
        Assert.Equal(expected, LikePattern.Containing(search));

    [Theory] // AIS-086
    [InlineData(QueryParameters.MaxSearchLength, true)]
    [InlineData(QueryParameters.MaxSearchLength + 1, false)]
    public void Search_HasAMaximumLength(int length, bool valid)
    {
        QueryParameters query = new() { Search = new string('a', length) };

        Assert.Equal(valid, Validator.TryValidateObject(query, new ValidationContext(query), [], validateAllProperties: true));
    }

    [Fact] // AIS-092
    public void ShapedItems_HaveOneLinksField()
    {
        List<ExpandoObject> items = new DataShapingService().ShapeCollectionData(
            [new MeasurementPointResponse { Id = "mp_1" }], null, _ => [new LinkResponse { Href = "/x", Rel = "self", Method = "GET" }]);

        IDictionary<string, object?> item = Assert.Single(items);
        string links = Assert.Single(item.Keys, key => key.Equals("links", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(item[links]);
    }

    [Fact] // AIS-102
    public void PrivateLinks_LiveTenMinutes_WhenTheSettingIsMissing()
    {
        AzureStorageOptions options = new() { PublicContainer = "public", PrivateContainer = "private" };

        Assert.Equal(10, options.PrivateSasLifetimeMinutes);
        options.PrivateSasLifetimeMinutes = 0;
        Assert.False(Validator.TryValidateObject(options, new ValidationContext(options), [], validateAllProperties: true));
    }
}
