using System.Net;
using System.Text.Json;
using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Family;

/// <summary>AIS-063: brands are shared, but the warranties under a brand are shown only to the user who owns them.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class WarrantyBrandPrivacyTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    [Fact]
    public async Task GetAll_ShouldShowEachUserOnlyTheirOwnModels()
    {
        // Arrange
        (HttpClient alice, string aliceId) = await CreateUserAsync();
        (HttpClient bob, string bobId) = await CreateUserAsync();
        (HttpClient newcomer, _) = await CreateUserAsync();
        string brandId = await SeedBrandAsync(
            (aliceId, "Alice TV"), (aliceId, "Alice Phone"), (bobId, "Bob Laptop"), (null, "Legacy without owner"));

        // Act + Assert
        Assert.Equal(["Alice Phone", "Alice TV"], await ModelsAsync(alice, brandId));
        Assert.Equal(["Bob Laptop"], await ModelsAsync(bob, brandId));
        Assert.Empty(await ModelsAsync(newcomer, brandId));
    }

    [Fact]
    public async Task NoBrandAnswer_ShouldContainAnotherUsersModel()
    {
        // Arrange
        string secret = $"Secret{Guid.NewGuid():N}"[..20];
        (_, string ownerId) = await CreateUserAsync();
        (HttpClient other, string otherId) = await CreateUserAsync();
        string brandId = await SeedBrandAsync((ownerId, secret), (otherId, "Mine"));

        // Act
        using JsonDocument records = await GetJsonAsync(other, $"{Routes.WarrantyRecords.Base}?pageSize=100");
        string recordId = Assert.Single(records.RootElement.GetProperty("items").EnumerateArray()).GetProperty("id").GetString()!;
        using JsonDocument record = await GetJsonAsync(other, $"{Routes.WarrantyRecords.Base}/{recordId}");
        using JsonDocument brand = await GetJsonAsync(other, $"{Routes.WarrantyBrands.Base}/{brandId}");
        using JsonDocument brands = await GetJsonAsync(other, Routes.WarrantyBrands.Base);

        // Assert
        Assert.All(
            new[] { records, record, brand, brands },
            json => Assert.DoesNotContain(secret, json.RootElement.GetRawText(), StringComparison.Ordinal));
    }

    private async Task<(HttpClient Client, string UserId)> CreateUserAsync()
    {
        string username = $"wb_priv_{Guid.NewGuid():N}"[..24];
        HttpClient client = await factory.CreateAuthenticatedClientWithout2FaAsync(username);
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        string id = await db.Users.Where(u => u.Username == username).Select(u => u.Id).SingleAsync(TestContext.Current.CancellationToken);
        return (client, id);
    }

    private async Task<string> SeedBrandAsync(params (string? OwnerId, string Model)[] records)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        string brandId = $"wb_{Guid.NewGuid():N}";
        db.WarrantyBrands.Add(new WarrantyBrand
        {
            Id = brandId,
            Name = $"Brand {Guid.NewGuid():N}",
            CreatedBy = "system",
            CreatedAt = DateTime.UtcNow
        });
        db.WarrantyRecords.AddRange(records.Select(r => new WarrantyRecord
        {
            Id = $"wr_{Guid.NewGuid():N}",
            OwnerId = r.OwnerId,
            WarrantyBrandId = brandId,
            Model = r.Model,
            PurchaseDate = new DateOnly(2025, 1, 1),
            Duration = 24,
            CreatedBy = "system",
            CreatedAt = DateTime.UtcNow
        }));
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return brandId;
    }

    private static async Task<string[]> ModelsAsync(HttpClient client, string brandId)
    {
        using JsonDocument json = await GetJsonAsync(client, Routes.WarrantyBrands.Base);
        JsonElement brand = json.RootElement.GetProperty("items").EnumerateArray()
            .Single(b => b.GetProperty("id").GetString() == brandId);
        return [.. brand.GetProperty("warranties").EnumerateArray().Select(w => w.GetString()!)];
    }

    private static async Task<JsonDocument> GetJsonAsync(HttpClient client, string url)
    {
        HttpResponseMessage response = await client.GetAsync(url, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }
}
