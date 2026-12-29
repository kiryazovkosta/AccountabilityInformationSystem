using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Reads;

/// <summary>AIS-026: every list and get-by-id endpoint is exercised for paging, sorting, field shaping and 404.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class ReadEndpointTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    public static TheoryData<string> ListRoutes =>
    [
        Routes.Warehouses.Base,
        Routes.ProductTypes.Base,
        Routes.ExciseNoms.ApCodes.Base,
        Routes.ExciseNoms.BrandNames.Base,
        Routes.ExciseNoms.CnCodes.Base,
        Routes.WarrantyRecords.Base,
        Routes.Ikunks.Base,
        Routes.MeasuringPoints.Base,
        Routes.MeasurementPointsData.Base
    ];

    /// <summary>
    /// Routes whose list handlers support sort= and fields= (SortMappingProvider and DataShapingService), with a
    /// field each one can sort by. The tests create their own rows on these routes.
    /// </summary>
    public static TheoryData<string> ShapedListRoutes =>
    [
        Routes.Warehouses.Base,
        Routes.ProductTypes.Base,
        Routes.ExciseNoms.ApCodes.Base,
        Routes.ExciseNoms.BrandNames.Base,
        Routes.ExciseNoms.CnCodes.Base
    ];

    private static string SortFieldFor(string route) =>
        route.StartsWith("/api/excise/", StringComparison.Ordinal) ? "code" : "name";

    [Theory]
    [MemberData(nameof(ListRoutes))]
    public async Task List_ReturnsAPage(string route)
    {
        HttpClient client = await AdminAsync();

        HttpResponseMessage response = await client.GetAsync($"{route}?page=1&pageSize=5", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = await ReadJsonAsync(response);
        Assert.Equal(1, body.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(5, body.RootElement.GetProperty("pageSize").GetInt32());
        Assert.True(body.RootElement.GetProperty("totalCount").GetInt32() >= 0);
        Assert.True(body.RootElement.GetProperty("items").GetArrayLength() <= 5);
    }

    [Theory]
    [MemberData(nameof(ListRoutes))]
    public async Task List_RequiresSignIn(string route)
    {
        HttpResponseMessage response = await factory.CreateClient().GetAsync(route, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(ShapedListRoutes))]
    public async Task List_RejectsAnUnknownSortField(string route)
    {
        HttpClient client = await AdminAsync();

        HttpResponseMessage response = await client.GetAsync($"{route}?sort=noSuchField", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(ShapedListRoutes))]
    public async Task List_RejectsAnUnknownField(string route)
    {
        HttpClient client = await AdminAsync();

        HttpResponseMessage response = await client.GetAsync($"{route}?fields=noSuchField", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(ShapedListRoutes))]
    public async Task List_ReturnsOnlyTheRequestedFields(string route)
    {
        HttpClient client = await AdminAsync();
        await SeedAsync(client, route);

        HttpResponseMessage response = await client.GetAsync($"{route}?fields=id&pageSize=100", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = await ReadJsonAsync(response);
        Assert.NotEqual(0, body.RootElement.GetProperty("items").GetArrayLength());
        foreach (JsonElement item in body.RootElement.GetProperty("items").EnumerateArray())
        {
            string[] names = [.. item.EnumerateObject().Select(p => p.Name).Where(n => n != "links")];
            Assert.Equal(["id"], names, StringComparer.OrdinalIgnoreCase);
        }
    }

    [Theory]
    [MemberData(nameof(ShapedListRoutes))]
    public async Task List_SortsBothWays(string route)
    {
        HttpClient client = await AdminAsync();
        await SeedAsync(client, route);
        await SeedAsync(client, route);
        string field = SortFieldFor(route);

        string[] ascending = await ValuesAsync(client, $"{route}?sort={field}&fields=id,{field}&pageSize=100", field);
        string[] descending = await ValuesAsync(client, $"{route}?sort={field} desc&fields=id,{field}&pageSize=100", field);

        Assert.True(ascending.Length >= 2);
        Assert.Equal(ascending.Reverse(), descending);
        Assert.NotEqual(ascending, descending);
    }

    [Fact]
    public async Task WarrantyBrands_ListsAllBrands()
    {
        HttpClient client = await AdminAsync();

        HttpResponseMessage response = await client.GetAsync(Routes.WarrantyBrands.Base, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = await ReadJsonAsync(response);
        Assert.Equal(JsonValueKind.Array, body.RootElement.GetProperty("items").ValueKind);
    }

    [Fact]
    public async Task WarrantyBrands_RequiresSignIn()
    {
        HttpResponseMessage response = await factory.CreateClient().GetAsync(Routes.WarrantyBrands.Base, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(ListRoutes))]
    public async Task GetById_Returns404_ForAnUnknownId(string route)
    {
        HttpClient client = await AdminAsync();

        HttpResponseMessage response = await client.GetAsync($"{route}/does_not_exist_{Guid.NewGuid():N}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(ShapedListRoutes))]
    public async Task GetById_ReturnsAnItemFromTheList(string route)
    {
        HttpClient client = await AdminAsync();
        await SeedAsync(client, route);
        string[] ids = await IdsAsync(client, $"{route}?pageSize=1");

        HttpResponseMessage response = await client.GetAsync($"{route}/{ids[0]}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = await ReadJsonAsync(response);
        Assert.Equal(ids[0], body.RootElement.GetProperty("id").GetString());
    }

    private Task<HttpClient> AdminAsync() => factory.CreateAuthenticatedClientInRoleAsync(Role.Admin, "readadmin");

    private static async Task SeedAsync(HttpClient client, string route)
    {
        object body = route switch
        {
            Routes.Warehouses.Base => new
            {
                Name = $"R{Random.Shared.Next(0, 99999):D5}",
                FullName = $"Read test warehouse {Guid.NewGuid():N}",
                Description = "Read endpoint test",
                OrderPosition = Random.Shared.Next(1, 1000),
                ExciseNumber = $"BGNCA{Random.Shared.Next(0, 99999999):D8}",
                ActiveFrom = new DateOnly(2024, 1, 1),
                ActiveTo = new DateOnly(2099, 12, 31)
            },
            Routes.ProductTypes.Base => new { Name = $"PT-{Guid.NewGuid():N}", FullName = "Read endpoint test" },
            Routes.ExciseNoms.ApCodes.Base => Excise($"{(char)('A' + Random.Shared.Next(0, 26))}{Random.Shared.Next(0, 999):D3}"),
            Routes.ExciseNoms.BrandNames.Base => Excise($"{(char)('A' + Random.Shared.Next(0, 26))}{Random.Shared.Next(0, 99999):D5}"),
            Routes.ExciseNoms.CnCodes.Base => Excise($"{Random.Shared.Next(1, 99999999):D8}"),
            _ => throw new ArgumentOutOfRangeException(nameof(route), route, "No seed for this route.")
        };

        HttpResponseMessage response = await client.PostAsJsonAsync(route, body, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        static object Excise(string code) => new
        {
            Code = code,
            DescriptionBg = "Тестово описание",
            DescriptionEn = "Read endpoint test",
            IsUsed = false
        };
    }

    private static async Task<string[]> ValuesAsync(HttpClient client, string url, string field)
    {
        HttpResponseMessage response = await client.GetAsync(url, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = await ReadJsonAsync(response);
        return [.. body.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty(field).ToString())];
    }

    private static async Task<string[]> IdsAsync(HttpClient client, string url)
    {
        HttpResponseMessage response = await client.GetAsync(url, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = await ReadJsonAsync(response);
        return [.. body.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetString()!)];
    }

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response) =>
        await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(TestContext.Current.CancellationToken),
            cancellationToken: TestContext.Current.CancellationToken);
}
