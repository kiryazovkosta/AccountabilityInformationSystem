using System.Net;
using System.Text.Json;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Flow.MeasurementPointsData;

[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class MeasurementValuesTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    [Fact] // AIS-077
    public async Task StoredValues_AreExactlyTheSentOnes()
    {
        (HttpClient client, FlowTestData flow) = await StartAsync();

        string id = await flow.AddMeasurementAsync(
            "2026-05-01T10:00:00Z", "2026-05-01T11:00:00Z", new { averageObservableDensity = 0.834561m, mass = 999999999999999.125m });

        using JsonDocument stored = await GetAsync(client, $"{Routes.MeasurementPointsData.Base}/{id}");
        Assert.Equal(0.834561m, stored.RootElement.GetProperty("averageObservableDensity").GetDecimal());
        Assert.Equal(999999999999999.125m, stored.RootElement.GetProperty("mass").GetDecimal());
    }

    [Theory] // AIS-078
    [InlineData("2026-05-01T12:00:00+02:00")]
    [InlineData("2026-05-01T10:00:00Z")]
    [InlineData("2026-05-01T10:00:00")]
    public async Task TheSameMoment_IsStoredOnce_AndReturnedAsUtc(string begin)
    {
        (HttpClient client, FlowTestData flow) = await StartAsync();

        string id = await flow.AddMeasurementAsync(begin, "2026-05-01T11:00:00Z");
        HttpResponseMessage again = await flow.PostMeasurementAsync("2026-05-01T10:00:00", "2026-05-01T14:00:00+03:00", number: 1);

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        using JsonDocument stored = await GetAsync(client, $"{Routes.MeasurementPointsData.Base}/{id}");
        Assert.Equal("2026-05-01T10:00:00Z", stored.RootElement.GetProperty("beginTime").GetString());
        using JsonDocument found = await GetAsync(
            client, $"{Routes.MeasurementPointsData.Base}?measurementPoints={flow.PointId}&end={Uri.EscapeDataString("2026-05-01T13:00:00+02:00")}");
        Assert.Equal(1, found.RootElement.GetProperty("totalCount").GetInt32());
    }

    [Fact] // AIS-076
    public async Task Measurement_MustFitTheMeasuringPoint()
    {
        HttpClient client = await factory.CreateAuthenticatedClientInRoleAsync(Role.Admin, "mpdvaluesadmin");
        FlowTestData incoming = await FlowTestData.CreateAsync(factory, client, direction: 0);

        await AssertRefusedAsync(await incoming.PostMeasurementAsync("2026-05-01T10:00:00Z", "2026-05-01T11:00:00Z", direction: 1), "flowDirectionType");
        await AssertRefusedAsync(await incoming.PostMeasurementAsync("2023-12-30T10:00:00Z", "2023-12-30T11:00:00Z"), "beginTime");
        await incoming.AddMeasurementAsync("2024-01-01T00:00:00+02:00", "2024-01-01T01:00:00+02:00"); // first minute of the first day in Sofia
    }

    [Fact] // AIS-076, AIS-088
    public async Task ImpossibleValues_AreRefusedWithTheFieldName()
    {
        (_, FlowTestData flow) = await StartAsync();
        const string begin = "2026-05-01T10:00:00Z";
        const string end = "2026-05-01T11:00:00Z";

        await AssertRefusedAsync(await flow.PostMeasurementAsync(begin, end, new { mass = -1 }), "Mass");
        await AssertRefusedAsync(await flow.PostMeasurementAsync(begin, end, new { mass = 1000000000000000m }), "Mass");
        await AssertRefusedAsync(await flow.PostMeasurementAsync(begin, end, new { batchNumber = new string('a', 101) }), "BatchNumber");
        await AssertRefusedAsync(await flow.PostMeasurementAsync(begin, "2090-01-01T00:00:00Z"), "EndTime");
    }

    private async Task<(HttpClient Client, FlowTestData Flow)> StartAsync()
    {
        HttpClient client = await factory.CreateAuthenticatedClientInRoleAsync(Role.Admin, "mpdvaluesadmin");
        return (client, await FlowTestData.CreateAsync(factory, client));
    }

    private static async Task AssertRefusedAsync(HttpResponseMessage response, string field)
    {
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, body);
        Assert.Contains(field, body, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<JsonDocument> GetAsync(HttpClient client, string url) =>
        JsonDocument.Parse(await client.GetStringAsync(url, TestContext.Current.CancellationToken));
}
