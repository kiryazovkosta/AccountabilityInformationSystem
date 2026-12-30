using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using AccountabilityInformationSystem.Api.Domain.Entities;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Infrastructure;

/// <summary>A warehouse with an ikunk, a measuring point and a product, for tests about measurement data.</summary>
public sealed class FlowTestData
{
    private readonly HttpClient _client;
    private int _number;

    private FlowTestData(HttpClient client) => _client = client;

    public required string WarehouseId { get; init; }
    public required string IkunkId { get; init; }
    public required string PointId { get; init; }
    public required string ProductId { get; init; }

    /// <param name="direction">0 incoming, 1 outgoing, 2 both.</param>
    public static async Task<FlowTestData> CreateAsync(
        AisWithAutoEmailConfirmWebApplicationFactory factory, HttpClient client, int direction = 2)
    {
        string id = Guid.NewGuid().ToString("N");
        const string activeFrom = "2024-01-01";
        const string activeTo = "2099-12-31";
        string warehouseId = await PostAsync(client, Routes.Warehouses.Base, new { name = "W" + id, fullName = "W" + id, orderPosition = 1, exciseNumber = $"BGNCA{Random.Shared.Next(0, 99999999):D8}", activeFrom, activeTo });
        string ikunkId = await PostAsync(client, Routes.Ikunks.Base, new { name = "I" + id, fullName = "I" + id, orderPosition = 1, activeFrom, activeTo, warehouseId });
        string pointId = await PostAsync(client, Routes.MeasuringPoints.Base, new { name = "M" + id, fullName = "M" + id, controlPoint = $"BGNCA{Random.Shared.NextInt64(0, 99999999999999):D14}", orderPosition = 1, flowDirection = direction, transport = 0, activeFrom, activeTo, ikunkId });
        string productTypeId = await PostAsync(client, Routes.ProductTypes.Base, new { name = "P" + id, fullName = "P" + id });

        using IServiceScope scope = factory.Services.CreateScope();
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
        return new FlowTestData(client) { WarehouseId = warehouseId, IkunkId = ikunkId, PointId = pointId, ProductId = "pr_" + id };
    }

    public Task<HttpResponseMessage> PostMeasurementAsync(object begin, object end, object? values = null, int direction = 0, int? number = null)
    {
        Dictionary<string, object?> body = new()
        {
            ["measurementPointId"] = PointId,
            ["number"] = number ?? ++_number,
            ["beginTime"] = begin,
            ["endTime"] = end,
            ["flowDirectionType"] = direction,
            ["productId"] = ProductId
        };
        foreach (JsonProperty property in JsonSerializer.SerializeToElement(values ?? new { }).EnumerateObject())
        {
            body[property.Name] = property.Value;
        }

        return _client.PostAsJsonAsync(Routes.MeasurementPointsData.Base, body, TestContext.Current.CancellationToken);
    }

    public async Task<string> AddMeasurementAsync(object begin, object end, object? values = null, int direction = 0) =>
        await ReadIdAsync(await PostMeasurementAsync(begin, end, values, direction));

    private static async Task<string> PostAsync(HttpClient client, string url, object body) =>
        await ReadIdAsync(await client.PostAsJsonAsync(url, body, TestContext.Current.CancellationToken));

    private static async Task<string> ReadIdAsync(HttpResponseMessage response)
    {
        string content = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.Created, content);
        using JsonDocument json = JsonDocument.Parse(content);
        return json.RootElement.GetProperty("id").GetString()!;
    }
}
