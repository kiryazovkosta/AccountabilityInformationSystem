using System.Net;
using System.Text.Json;
using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Family;

/// <summary>
/// EndDate and Status are computed properties, so sorting on them used to give 500 (AIS-029).
/// Records are seeded relative to today, so the expected order holds whenever the test runs.
/// </summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class WarrantyRecordSortTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);

    [Theory]
    [InlineData("endDate", new[] { "A", "C", "B", "D" })]
    [InlineData("endDate desc", new[] { "D", "B", "C", "A" })]
    [InlineData("EndDate DESC", new[] { "D", "B", "C", "A" })]
    public async Task SortByEndDate_OrdersByPurchaseDatePlusDuration(string sort, string[] expected)
    {
        HttpClient client = await SeedAsync();

        IReadOnlyList<(string Model, string Status)> items = await ListAsync(client, sort);

        Assert.Equal(expected, items.Select(i => i.Model));
    }

    [Theory]
    [InlineData("status", "Active")]
    [InlineData("status desc", "Deactive")]
    public async Task SortByStatus_GroupsActiveAndExpired(string sort, string first)
    {
        HttpClient client = await SeedAsync();

        IReadOnlyList<(string Model, string Status)> items = await ListAsync(client, sort);

        Assert.Equal(4, items.Count);
        Assert.All(items.Take(2), i => Assert.Equal(first, i.Status));
        Assert.All(items.Skip(2), i => Assert.NotEqual(first, i.Status));
    }

    [Fact]
    public async Task SortByStatusThenModel_Works()
    {
        HttpClient client = await SeedAsync();

        IReadOnlyList<(string Model, string Status)> items = await ListAsync(client, "status,model");

        Assert.Equal(4, items.Count);
    }

    /// <summary>
    /// A: ended 2 years ago, B: ends in 1 year, C: ended 3 months ago, D: ends in 5 years.
    /// Purchase dates alone would order them A, B, C, D, which differs from the end-date order.
    /// </summary>
    private async Task<HttpClient> SeedAsync()
    {
        string username = $"wr_sort_{Guid.NewGuid():N}"[..24];
        HttpClient client = await factory.CreateAuthenticatedClientWithout2FaAsync(username);

        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        string ownerId = await dbContext.Users.Where(u => u.Username == username).Select(u => u.Id)
            .SingleAsync(TestContext.Current.CancellationToken);
        WarrantyBrand brand = new()
        {
            Id = $"wb_{Guid.NewGuid():N}",
            Name = $"Brand {Guid.NewGuid():N}",
            CreatedBy = "system",
            CreatedAt = DateTime.UtcNow
        };
        dbContext.WarrantyBrands.Add(brand);
        (string Model, DateOnly Purchased, int Months)[] rows =
        [
            ("A", Today.AddYears(-3), 12),
            ("B", Today.AddYears(-1), 24),
            ("C", Today.AddMonths(-6), 3),
            ("D", Today, 60),
        ];
        foreach ((string model, DateOnly purchased, int months) in rows)
        {
            dbContext.WarrantyRecords.Add(new WarrantyRecord
            {
                Id = $"wr_{Guid.NewGuid():N}",
                OwnerId = ownerId,
                WarrantyBrandId = brand.Id,
                Model = model,
                PurchaseDate = purchased,
                Duration = months,
                CreatedBy = username,
                CreatedAt = DateTime.UtcNow
            });
        }

        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        return client;
    }

    private static async Task<IReadOnlyList<(string Model, string Status)>> ListAsync(HttpClient client, string sort)
    {
        HttpResponseMessage response = await client.GetAsync(
            $"{Routes.WarrantyRecords.Base}?pageSize=100&sort={Uri.EscapeDataString(sort)}",
            TestContext.Current.CancellationToken);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(response.StatusCode == HttpStatusCode.OK, body);

        using JsonDocument json = JsonDocument.Parse(body);
        return [.. json.RootElement.GetProperty("items").EnumerateArray()
            .Select(i => (i.GetProperty("model").GetString()!, StatusText(i.GetProperty("status"))))];
    }

    private static string StatusText(JsonElement status) => status.ValueKind == JsonValueKind.Number
        ? ((WarrantyStatus)status.GetInt32()).ToString()
        : status.GetString()!;
}
