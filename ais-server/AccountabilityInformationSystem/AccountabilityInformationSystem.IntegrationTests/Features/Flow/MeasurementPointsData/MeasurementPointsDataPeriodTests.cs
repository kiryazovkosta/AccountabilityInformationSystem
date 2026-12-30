using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AccountabilityInformationSystem.Api.Domain.Entities;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Flow.MeasurementPointsData;

/// <summary>AIS-079: the period filter works with one date, and refuses a begin after the end.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class MeasurementPointsDataPeriodTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    [Fact]
    public async Task GetAll_FiltersWithOneDateOrBoth()
    {
        HttpClient client = await factory.CreateAuthenticatedClientInRoleAsync(Role.Admin, "mpdperiodadmin");
        string point = await SeedThreeDaysAsync(client);

        Assert.Equal(3, await CountAsync(client, point, ""));
        Assert.Equal(2, await CountAsync(client, point, "&begin=2026-05-02"));
        Assert.Equal(1, await CountAsync(client, point, "&end=2026-05-02"));
        Assert.Equal(1, await CountAsync(client, point, "&begin=2026-05-02&end=2026-05-03"));
        Assert.Equal(0, await CountAsync(client, point, "&begin=2026-06-01"));
    }

    [Fact]
    public async Task GetAll_Returns400_WhenBeginIsAfterEnd()
    {
        HttpClient client = await factory.CreateAuthenticatedClientInRoleAsync(Role.Admin, "mpdperiodadmin");

        HttpResponseMessage response = await client.GetAsync(
            $"{Routes.MeasurementPointsData.Base}?begin=2026-05-03&end=2026-05-01", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(
            "must not be after its end",
            await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
            StringComparison.Ordinal);
    }

    private static async Task<int> CountAsync(HttpClient client, string point, string period)
    {
        HttpResponseMessage response = await client.GetAsync(
            $"{Routes.MeasurementPointsData.Base}?measurementPoints={point}{period}", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return json.RootElement.GetProperty("totalCount").GetInt32();
    }

    /// <summary>Measurements that end at 11:00 on 1, 2 and 3 May 2026.</summary>
    private async Task<string> SeedThreeDaysAsync(HttpClient client)
    {
        string id = Guid.NewGuid().ToString("N");
        const string from = "2024-01-01";
        const string to = "2099-12-31";
        string warehouseId = await CreateAsync(client, Routes.Warehouses.Base, new { name = "W" + id, fullName = "W" + id, orderPosition = 1, exciseNumber = $"BGNCA{Random.Shared.Next(0, 99999999):D8}", activeFrom = from, activeTo = to });
        string ikunkId = await CreateAsync(client, Routes.Ikunks.Base, new { name = "I" + id, fullName = "I" + id, orderPosition = 1, activeFrom = from, activeTo = to, warehouseId });
        string pointId = await CreateAsync(client, Routes.MeasuringPoints.Base, new { name = "M" + id, fullName = "M" + id, controlPoint = $"BGNCA{Random.Shared.NextInt64(0, 99999999999999):D14}", orderPosition = 1, flowDirection = 0, transport = 0, activeFrom = from, activeTo = to, ikunkId });
        string productTypeId = await CreateAsync(client, Routes.ProductTypes.Base, new { name = "P" + id, fullName = "P" + id });

        using (IServiceScope scope = factory.Services.CreateScope())
        {
            ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Products.Add(new Product
            {
                Id = "pr_" + id,
                Name = "P" + id,
                FullName = "P" + id,
                Code = $"{Random.Shared.Next(1, 999999):D6}",
                ProductTypeId = productTypeId,
                CreatedBy = "system",
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        for (int day = 1; day <= 3; day++)
        {
            await CreateAsync(client, Routes.MeasurementPointsData.Base, new
            {
                measurementPointId = pointId,
                number = day,
                beginTime = new DateTime(2026, 5, day, 10, 0, 0),
                endTime = new DateTime(2026, 5, day, 11, 0, 0),
                flowDirectionType = 0,
                productId = "pr_" + id
            });
        }

        return pointId;
    }

    private static async Task<string> CreateAsync(HttpClient client, string url, object body)
    {
        HttpResponseMessage response = await client.PostAsJsonAsync(url, body, TestContext.Current.CancellationToken);
        string content = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.Created, content);
        using JsonDocument json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetString()!;
    }
}
