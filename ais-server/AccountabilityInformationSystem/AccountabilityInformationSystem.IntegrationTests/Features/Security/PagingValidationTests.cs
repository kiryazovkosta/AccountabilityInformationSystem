using System.Net;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>AIS-021: page and pageSize outside their ranges give 400, not a 500 or a full-table read.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class PagingValidationTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    public static TheoryData<string> ListRoutes =>
    [
        Routes.Warehouses.Base,
        Routes.ProductTypes.Base,
        Routes.WarrantyRecords.Base,
        Routes.ExciseNoms.ApCodes.Base,
        Routes.ExciseNoms.BrandNames.Base,
        Routes.ExciseNoms.CnCodes.Base
    ];

    public static TheoryData<string, string> BadPaging()
    {
        TheoryData<string, string> data = [];
        foreach (string route in new[] { Routes.Warehouses.Base, Routes.WarrantyRecords.Base, Routes.ExciseNoms.CnCodes.Base, Routes.ProductTypes.Base })
        {
            data.Add(route, "page=0");
            data.Add(route, "page=-1");
            data.Add(route, "page=1000001");
            data.Add(route, "pageSize=0");
            data.Add(route, "pageSize=101");
            data.Add(route, "pageSize=2147483647");
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(BadPaging))]
    public async Task OutOfRangePaging_Returns400(string route, string query)
    {
        HttpClient client = await factory.CreateAuthenticatedClientWithout2FaAsync("paginguser");

        HttpResponseMessage response = await client.GetAsync($"{route}?{query}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(ListRoutes))]
    public async Task EdgeValues_AreAccepted(string route)
    {
        HttpClient client = await factory.CreateAuthenticatedClientWithout2FaAsync("paginguser");

        HttpResponseMessage first = await client.GetAsync($"{route}?page=1&pageSize=1", TestContext.Current.CancellationToken);
        HttpResponseMessage last = await client.GetAsync($"{route}?page=1000000&pageSize=100", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, last.StatusCode);
    }
}
