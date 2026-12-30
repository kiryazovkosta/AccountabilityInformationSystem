using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AccountabilityInformationSystem.Api.Domain.Entities;
using AccountabilityInformationSystem.Api.Domain.Entities.Excise;
using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;
using AccountabilityInformationSystem.Api.Domain.Entities.Flow;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Shared.Constants;
using AccountabilityInformationSystem.Api.Shared.Services.Sorting;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Reads;

/// <summary>AIS-081: filters, sort fields, version 2, links and batch create, which no test used before.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class ListQueryTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private static readonly Dictionary<Type, string> RouteOf = new()
    {
        [typeof(Warehouse)] = Routes.Warehouses.Base,
        [typeof(ProductType)] = Routes.ProductTypes.Base,
        [typeof(ApCode)] = Routes.ExciseNoms.ApCodes.Base,
        [typeof(BrandName)] = Routes.ExciseNoms.BrandNames.Base,
        [typeof(CnCode)] = Routes.ExciseNoms.CnCodes.Base,
        [typeof(WarrantyRecord)] = Routes.WarrantyRecords.Base,
        [typeof(Ikunk)] = Routes.Ikunks.Base,
        [typeof(MeasurementPoint)] = Routes.MeasuringPoints.Base,
        [typeof(MeasurementPointData)] = Routes.MeasurementPointsData.Base,
    };

    [Fact] // AIS-084, AIS-085: also finds a mapping that is added later and names a property that does not exist
    public async Task EveryList_CanBeSortedByEveryAllowedField()
    {
        HttpClient client = await AdminAsync();
        List<string> failed = [];

        foreach (ISortMappingDefinition definition in factory.Services.GetServices<ISortMappingDefinition>())
        {
            Type type = definition.GetType();
            Type entity = (Type)type.GetProperty("DestinationType")!.GetValue(definition)!;
            SortMapping[] mappings = (SortMapping[])type.GetProperty("Mappings")!.GetValue(definition)!;
            string route = RouteOf[entity];
            foreach (string sort in mappings.Select(m => m.SortField + " desc").Append(","))
            {
                HttpResponseMessage response = await client.GetAsync(
                    $"{route}?pageSize=1&sort={Uri.EscapeDataString(sort)}", TestContext.Current.CancellationToken);
                if (response.StatusCode != HttpStatusCode.OK)
                {
                    failed.Add($"{route} sort={sort}: {(int)response.StatusCode}");
                }
            }
        }

        Assert.Empty(failed);
    }

    [Fact]
    public async Task MeasurementData_CanBeFilteredByWarehouseIkunkPointProductAndDirection()
    {
        HttpClient client = await AdminAsync();
        FlowTestData first = await FlowTestData.CreateAsync(factory, client);
        FlowTestData second = await FlowTestData.CreateAsync(factory, client);
        string incoming = await first.AddMeasurementAsync("2026-05-01T10:00:00Z", "2026-05-01T11:00:00Z", direction: 0);
        string outgoing = await first.AddMeasurementAsync("2026-05-01T10:00:00Z", "2026-05-01T11:00:00Z", direction: 1);
        string other = await second.AddMeasurementAsync("2026-05-01T10:00:00Z", "2026-05-01T11:00:00Z");

        Assert.Equal([incoming, outgoing], await IdsAsync(client, $"warehouses={first.WarehouseId}"));
        Assert.Equal([incoming, outgoing], await IdsAsync(client, $"ikunks={first.IkunkId}"));
        Assert.Equal([incoming, outgoing], await IdsAsync(client, $"measurementPoints={first.PointId}"));
        Assert.Equal([other], await IdsAsync(client, $"products={second.ProductId}"));
        Assert.Equal([outgoing], await IdsAsync(client, $"warehouses={first.WarehouseId}&flowDirection=1"));
        Assert.Equal([incoming, outgoing, other], await IdsAsync(client, $"warehouses={first.WarehouseId}&warehouses={second.WarehouseId}"));
    }

    [Fact] // AIS-086
    public async Task Search_FindsWildcardCharactersLiterally()
    {
        HttpClient client = await AdminAsync();
        string id = Guid.NewGuid().ToString("N")[..10];
        foreach (string name in new[] { $"{id} 50% mix", $"{id} 50 mix", $"{id} a_b", $"{id} axb", $"{id} [x]" })
        {
            (await client.PostAsJsonAsync(Routes.ProductTypes.Base, new { name, fullName = name }, TestContext.Current.CancellationToken)).EnsureSuccessStatusCode();
        }

        Assert.Equal(1, await CountAsync(client, $"{id} 50%"));
        Assert.Equal(1, await CountAsync(client, $"{id} a_b"));
        Assert.Equal(1, await CountAsync(client, $"{id} [x]"));
        Assert.Equal(5, await CountAsync(client, id));
        HttpResponseMessage tooLong = await client.GetAsync(
            $"{Routes.ProductTypes.Base}?q={new string('a', 5000)}", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }

    [Theory] // AIS-092
    [InlineData(CustomMediaTypeNames.Application.HateoasJsonV1)]
    [InlineData(CustomMediaTypeNames.Application.HateoasJsonV2)]
    public async Task MeasuringPoints_HaveOneLinksField_AndNextPageKeepsTheFilter(string mediaType)
    {
        HttpClient client = await AdminAsync();
        await FlowTestData.CreateAsync(factory, client, direction: 1);
        await FlowTestData.CreateAsync(factory, client, direction: 1);

        using JsonDocument page = await GetAsync(client, $"{Routes.MeasuringPoints.Base}?pageSize=1&flowDirection=1", mediaType);

        JsonElement item = Assert.Single(page.RootElement.GetProperty("items").EnumerateArray());
        JsonProperty links = Assert.Single(item.EnumerateObject(), p => p.Name.Equals("links", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(3, links.Value.GetArrayLength());
        string next = page.RootElement.GetProperty("links").EnumerateArray()
            .Single(l => l.GetProperty("rel").GetString() == "next-page").GetProperty("href").GetString()!;
        Assert.Contains("flowDirection=", next, StringComparison.OrdinalIgnoreCase);

        using JsonDocument nextPage = await GetAsync(client, new Uri(next).PathAndQuery, mediaType);
        Assert.Equal(page.RootElement.GetProperty("totalCount").GetInt32(), nextPage.RootElement.GetProperty("totalCount").GetInt32());
    }

    [Fact] // AIS-092
    public async Task MeasuringPointById_HasOneLinksField()
    {
        HttpClient client = await AdminAsync();
        FlowTestData flow = await FlowTestData.CreateAsync(factory, client);

        using JsonDocument point = await GetAsync(
            client, $"{Routes.MeasuringPoints.Base}/{flow.PointId}", CustomMediaTypeNames.Application.HateoasJson);

        Assert.Single(point.RootElement.EnumerateObject(), p => p.Name.Equals("links", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task IkunkVersion2_AlsoReturnsTheCreationTime()
    {
        HttpClient client = await AdminAsync();
        FlowTestData flow = await FlowTestData.CreateAsync(factory, client);

        using JsonDocument v1 = await GetAsync(client, $"{Routes.Ikunks.Base}/{flow.IkunkId}", CustomMediaTypeNames.Application.HateoasJsonV1);
        using JsonDocument v2 = await GetAsync(client, $"{Routes.Ikunks.Base}/{flow.IkunkId}", CustomMediaTypeNames.Application.HateoasJsonV2);

        Assert.False(v1.RootElement.TryGetProperty("created", out _));
        Assert.EndsWith("Z", v2.RootElement.GetProperty("created").GetString(), StringComparison.Ordinal);
        Assert.Equal(flow.IkunkId, v2.RootElement.GetProperty("id").GetString());
    }

    [Fact]
    public async Task ExciseBatch_CreatesAllEntries_OrNone()
    {
        HttpClient client = await AdminAsync();
        string url = $"{Routes.ExciseNoms.BrandNames.Base}/batch";
        int start = Random.Shared.Next(10000, 90000);
        static object Entry(int code) => new { code = $"Z{code}", descriptionBg = "а", descriptionEn = "a", isUsed = true };

        HttpResponseMessage created = await client.PostAsJsonAsync(url, new { entries = new[] { Entry(start), Entry(start + 1) } }, TestContext.Current.CancellationToken);
        HttpResponseMessage existing = await client.PostAsJsonAsync(url, new { entries = new[] { Entry(start + 2), Entry(start) } }, TestContext.Current.CancellationToken);
        HttpResponseMessage twice = await client.PostAsJsonAsync(url, new { entries = new[] { Entry(start + 2), Entry(start + 2) } }, TestContext.Current.CancellationToken);
        HttpResponseMessage withNull = await client.PostAsJsonAsync(url, new { entries = new[] { Entry(start + 2), null } }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, existing.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, twice.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, withNull.StatusCode); // AIS-089
        using JsonDocument list = await GetAsync(client, $"{Routes.ExciseNoms.BrandNames.Base}?pageSize=100&sort=code desc", "application/json");
        string[] codes = [.. list.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("code").GetString()!)];
        Assert.Contains($"Z{start}", codes);
        Assert.Contains($"Z{start + 1}", codes);
        Assert.DoesNotContain($"Z{start + 2}", codes);
    }

    [Fact] // AIS-090
    public async Task ActiveFrom_CannotEndUpAfterTheSavedActiveTo()
    {
        HttpClient client = await AdminAsync();
        FlowTestData flow = await FlowTestData.CreateAsync(factory, client); // active 2024-01-01 to 2099-12-31

        foreach (string url in new[]
        {
            $"{Routes.Warehouses.Base}/{flow.WarehouseId}",
            $"{Routes.Ikunks.Base}/{flow.IkunkId}",
            $"{Routes.MeasuringPoints.Base}/{flow.PointId}",
        })
        {
            HttpResponseMessage refused = await client.PutAsJsonAsync(url, new { activeFrom = "2100-01-01" }, TestContext.Current.CancellationToken);
            HttpResponseMessage accepted = await client.PutAsJsonAsync(url, new { activeFrom = "2098-01-01" }, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
        }

        // The point now starts in 2098, so it cannot end before that.
        HttpResponseMessage deactivate = await client.PutAsJsonAsync(
            $"{Routes.MeasuringPoints.Base}/{flow.PointId}/deactivate", new { activeTo = "2097-01-01" }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, deactivate.StatusCode);
    }

    private Task<HttpClient> AdminAsync() => factory.CreateAuthenticatedClientInRoleAsync(Role.Admin, "listqueryadmin");

    private static async Task<string[]> IdsAsync(HttpClient client, string filter)
    {
        using JsonDocument json = await GetAsync(client, $"{Routes.MeasurementPointsData.Base}?{filter}", "application/json");
        return [.. json.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetString()!)];
    }

    private static async Task<int> CountAsync(HttpClient client, string search)
    {
        using JsonDocument json = await GetAsync(client, $"{Routes.ProductTypes.Base}?q={Uri.EscapeDataString(search)}", "application/json");
        return json.RootElement.GetProperty("totalCount").GetInt32();
    }

    private static async Task<JsonDocument> GetAsync(HttpClient client, string url, string mediaType)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, url);
        request.Headers.Accept.ParseAdd(mediaType);
        HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, body);
        return JsonDocument.Parse(body);
    }
}
