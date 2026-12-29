using System.ComponentModel.DataAnnotations;
using AccountabilityInformationSystem.Api.Shared.Models;

namespace AccountabilityInformationSystem.UnitTests.Shared.Models;

public sealed class QueryParametersValidationTests
{
    [Theory]
    [InlineData(1, 1, true)]
    [InlineData(1, 10, true)]
    [InlineData(QueryParameters.MaxPage, QueryParameters.MaxPageSize, true)]
    [InlineData(0, 10, false)]
    [InlineData(-5, 10, false)]
    [InlineData(QueryParameters.MaxPage + 1, 10, false)]
    [InlineData(1, 0, false)]
    [InlineData(1, QueryParameters.MaxPageSize + 1, false)]
    [InlineData(1, int.MaxValue, false)]
    public void PageAndPageSize_AreRangeChecked(int page, int pageSize, bool valid)
    {
        QueryParameters parameters = new() { Page = page, PageSize = pageSize };

        bool result = Validator.TryValidateObject(parameters, new ValidationContext(parameters), [], validateAllProperties: true);

        Assert.Equal(valid, result);
    }

    [Fact]
    public void LargestAllowedValues_DoNotOverflowTheSkip()
    {
        long skip = (long)(QueryParameters.MaxPage - 1) * QueryParameters.MaxPageSize;

        Assert.True(skip < int.MaxValue);
    }

    [Fact]
    public void Defaults_AreFirstPageOfTen()
    {
        QueryParameters parameters = new();

        Assert.Equal(1, parameters.Page);
        Assert.Equal(10, parameters.PageSize);
    }
}
