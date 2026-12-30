using System.Net;
using System.Text.Json;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;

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
        FlowTestData flow = await FlowTestData.CreateAsync(factory, client);
        for (int day = 1; day <= 3; day++)
        {
            await flow.AddMeasurementAsync(new DateTime(2026, 5, day, 10, 0, 0, DateTimeKind.Utc), new DateTime(2026, 5, day, 11, 0, 0, DateTimeKind.Utc));
        }

        return flow.PointId;
    }
}
