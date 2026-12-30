using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Updates;

/// <summary>AIS-080: an update cannot erase a required name or code, and still changes only what it was given.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class UpdateRequiredTextTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private const string From = "2024-01-01";
    private const string To = "2099-12-31";

    [Fact]
    public async Task Update_WithEmptyText_Returns400_AndKeepsTheStoredValues()
    {
        HttpClient client = await factory.CreateAuthenticatedClientInRoleAsync(Role.Admin, "updatetextadmin");
        string g = Guid.NewGuid().ToString("N");
        string warehouseUrl = await CreateAsync(client, Routes.Warehouses.Base, new { name = "W" + g, fullName = "WF" + g, orderPosition = 1, exciseNumber = $"BGNCA{Random.Shared.Next(0, 99999999):D8}", activeFrom = From, activeTo = To });
        string ikunkUrl = await CreateAsync(client, Routes.Ikunks.Base, new { name = "I" + g, fullName = "IF" + g, orderPosition = 1, activeFrom = From, activeTo = To, warehouseId = Id(warehouseUrl) });
        string pointUrl = await CreateAsync(client, Routes.MeasuringPoints.Base, new { name = "M" + g, fullName = "MF" + g, controlPoint = $"BGNCA{Random.Shared.NextInt64(0, 99999999999999):D14}", orderPosition = 1, flowDirection = 0, transport = 0, activeFrom = From, activeTo = To, ikunkId = Id(ikunkUrl) });

        foreach ((string url, object body) in new (string, object)[]
        {
            (warehouseUrl, new { name = "" }),
            (warehouseUrl, new { fullName = " " }),
            (pointUrl, new { name = "" }),
            (pointUrl, new { fullName = " " }),
            (pointUrl, new { controlPoint = "" }),
            (pointUrl, new { ikunkId = "" }),
        })
        {
            HttpResponseMessage refused = await client.PutAsJsonAsync(url, body, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        }

        // Leaving a value out still works and does not touch the others.
        foreach ((string url, string name) in new[] { (warehouseUrl, "W" + g), (pointUrl, "M" + g) })
        {
            HttpResponseMessage accepted = await client.PutAsJsonAsync(url, new { orderPosition = 7 }, TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
            using JsonDocument stored = JsonDocument.Parse(await client.GetStringAsync(url, TestContext.Current.CancellationToken));
            Assert.Equal(name, stored.RootElement.GetProperty("name").GetString());
            Assert.Equal(7, stored.RootElement.GetProperty("orderPosition").GetInt32());
        }
    }

    private static string Id(string url) => url[(url.LastIndexOf('/') + 1)..];

    private static async Task<string> CreateAsync(HttpClient client, string url, object body)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(url, body, TestContext.Current.CancellationToken);
        string content = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.Created, content);
        using JsonDocument json = JsonDocument.Parse(content);
        return $"{url}/{json.RootElement.GetProperty("id").GetString()}";
    }
}
