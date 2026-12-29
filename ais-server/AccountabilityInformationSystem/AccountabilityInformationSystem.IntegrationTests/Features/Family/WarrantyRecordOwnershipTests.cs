using System.Globalization;
using System.Net;
using System.Text.Json;
using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;
using AccountabilityInformationSystem.Api.Features.Family.WarrantyRecords.Create;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Infrastructure.Migrations.Application;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Family;

/// <summary>
/// Warranty records are private to the user who created them (AIS-001): other users must not
/// list, open or delete them, and must get the same 404 as for a record that does not exist.
/// </summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class WarrantyRecordOwnershipTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    [Fact]
    public async Task Create_ShouldSetOwnerToTheSignedInUser()
    {
        // Arrange
        string owner = NewUsername();
        HttpClient ownerClient = await factory.CreateAuthenticatedClientWithout2FaAsync(owner);

        // Act
        string recordId = await CreateRecordAsync(ownerClient, "Owned TV");

        // Assert
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        WarrantyRecord record = await dbContext.WarrantyRecords.SingleAsync(r => r.Id == recordId, TestContext.Current.CancellationToken);
        Assert.Equal(await GetUserIdAsync(owner), record.OwnerId);
    }

    [Fact]
    public async Task GetById_ShouldReturnRecord_ToItsOwner()
    {
        // Arrange
        HttpClient ownerClient = await factory.CreateAuthenticatedClientWithout2FaAsync(NewUsername());
        string recordId = await CreateRecordAsync(ownerClient, "Owner can read");

        // Act
        HttpResponseMessage response = await ownerClient.GetAsync(RecordUrl(recordId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Owner can read", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task GetById_ShouldReturnNotFound_ForAnotherUsersRecord()
    {
        // Arrange
        HttpClient ownerClient = await factory.CreateAuthenticatedClientWithout2FaAsync(NewUsername());
        HttpClient otherClient = await factory.CreateAuthenticatedClientWithout2FaAsync(NewUsername());
        string recordId = await CreateRecordAsync(ownerClient, "Private TV");

        // Act
        HttpResponseMessage response = await otherClient.GetAsync(RecordUrl(recordId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain("Private TV", body);
    }

    [Fact]
    public async Task GetById_ShouldAnswerTheSame_ForAnotherUsersRecordAndAMissingRecord()
    {
        // Arrange
        HttpClient ownerClient = await factory.CreateAuthenticatedClientWithout2FaAsync(NewUsername());
        HttpClient otherClient = await factory.CreateAuthenticatedClientWithout2FaAsync(NewUsername());
        string recordId = await CreateRecordAsync(ownerClient, "Probe target");

        // Act
        HttpResponseMessage foreign = await otherClient.GetAsync(RecordUrl(recordId), TestContext.Current.CancellationToken);
        HttpResponseMessage missing = await otherClient.GetAsync(RecordUrl($"wr_{Guid.NewGuid():N}"), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(missing.StatusCode, foreign.StatusCode);
        Assert.Equal(
            Detail(await missing.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)),
            Detail(await foreign.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task GetAll_ShouldListOnlyTheCallersRecords()
    {
        // Arrange
        HttpClient aliceClient = await factory.CreateAuthenticatedClientWithout2FaAsync(NewUsername());
        HttpClient bobClient = await factory.CreateAuthenticatedClientWithout2FaAsync(NewUsername());
        string aliceFirst = await CreateRecordAsync(aliceClient, "Alice TV");
        string aliceSecond = await CreateRecordAsync(aliceClient, "Alice Phone");
        string bobRecord = await CreateRecordAsync(bobClient, "Bob Laptop");

        // Act
        (int aliceTotal, string[] aliceIds) = await ListAsync(aliceClient);
        (int bobTotal, string[] bobIds) = await ListAsync(bobClient);

        // Assert
        Assert.Equal(2, aliceTotal);
        Assert.Equal(new[] { aliceFirst, aliceSecond }.Order(StringComparer.Ordinal), aliceIds.Order(StringComparer.Ordinal));
        Assert.Equal(1, bobTotal);
        Assert.Equal([bobRecord], bobIds);
    }

    [Fact]
    public async Task GetAll_ShouldNotFindAnotherUsersRecord_WhenSearching()
    {
        // Arrange
        string marker = $"Secret{Guid.NewGuid():N}"[..20];
        HttpClient ownerClient = await factory.CreateAuthenticatedClientWithout2FaAsync(NewUsername());
        HttpClient otherClient = await factory.CreateAuthenticatedClientWithout2FaAsync(NewUsername());
        await CreateRecordAsync(ownerClient, marker);

        // Act
        (int total, string[] ids) = await ListAsync(otherClient, $"q={marker}");

        // Assert
        Assert.Equal(0, total);
        Assert.Empty(ids);
    }

    [Fact]
    public async Task GetAll_ShouldReturnEmptyList_ForANewUser()
    {
        // Arrange
        HttpClient ownerClient = await factory.CreateAuthenticatedClientWithout2FaAsync(NewUsername());
        await CreateRecordAsync(ownerClient, "Someone else's");
        HttpClient newClient = await factory.CreateAuthenticatedClientWithout2FaAsync(NewUsername());

        // Act
        (int total, string[] ids) = await ListAsync(newClient);

        // Assert
        Assert.Equal(0, total);
        Assert.Empty(ids);
    }

    [Fact]
    public async Task Delete_ShouldReturnNotFoundAndKeepRecord_ForAnotherUsersRecord()
    {
        // Arrange
        HttpClient ownerClient = await factory.CreateAuthenticatedClientWithout2FaAsync(NewUsername());
        HttpClient otherClient = await factory.CreateAuthenticatedClientWithout2FaAsync(NewUsername());
        string recordId = await CreateRecordAsync(ownerClient, "Do not delete me");

        // Act
        HttpResponseMessage response = await otherClient.DeleteAsync(RecordUrl(recordId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        HttpResponseMessage ownerView = await ownerClient.GetAsync(RecordUrl(recordId), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, ownerView.StatusCode);
    }

    [Fact]
    public async Task Delete_ShouldRemoveRecord_WhenCalledByOwner()
    {
        // Arrange
        HttpClient ownerClient = await factory.CreateAuthenticatedClientWithout2FaAsync(NewUsername());
        string recordId = await CreateRecordAsync(ownerClient, "Delete me");

        // Act
        HttpResponseMessage response = await ownerClient.DeleteAsync(RecordUrl(recordId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        HttpResponseMessage after = await ownerClient.GetAsync(RecordUrl(recordId), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.NotFound, after.StatusCode);
    }

    [Fact]
    public async Task Endpoints_ShouldReturnUnauthorized_WithoutSignIn()
    {
        // Arrange
        HttpClient ownerClient = await factory.CreateAuthenticatedClientWithout2FaAsync(NewUsername());
        string recordId = await CreateRecordAsync(ownerClient, "Anonymous cannot see");
        HttpClient anonymous = factory.CreateClient();

        // Act
        HttpResponseMessage list = await anonymous.GetAsync(Routes.WarrantyRecords.Base, TestContext.Current.CancellationToken);
        HttpResponseMessage get = await anonymous.GetAsync(RecordUrl(recordId), TestContext.Current.CancellationToken);
        HttpResponseMessage delete = await anonymous.DeleteAsync(RecordUrl(recordId), TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, get.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, delete.StatusCode);
    }

    [Fact]
    public async Task RecordWithoutOwner_ShouldBeInvisibleToEveryone()
    {
        // Arrange: a legacy row the migration could not match to a user
        string creator = NewUsername();
        HttpClient creatorClient = await factory.CreateAuthenticatedClientWithout2FaAsync(creator);
        string recordId = await SeedRecordAsync(ownerId: null, createdBy: creator);

        // Act
        HttpResponseMessage get = await creatorClient.GetAsync(RecordUrl(recordId), TestContext.Current.CancellationToken);
        HttpResponseMessage delete = await creatorClient.DeleteAsync(RecordUrl(recordId), TestContext.Current.CancellationToken);
        (_, string[] ids) = await ListAsync(creatorClient);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.DoesNotContain(recordId, ids);
    }

    [Fact]
    public async Task MigrationBackfill_ShouldAssignOwnerFromCreatedBy_AndLeaveUnknownCreatorsWithoutOwner()
    {
        // Arrange
        string creator = NewUsername();
        HttpClient creatorClient = await factory.CreateAuthenticatedClientWithout2FaAsync(creator);
        string matched = await SeedRecordAsync(ownerId: null, createdBy: creator);
        string unmatched = await SeedRecordAsync(ownerId: null, createdBy: $"deleted-user-{Guid.NewGuid():N}");

        // Act
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            ApplicationDbContext dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await dbContext.Database.ExecuteSqlRawAsync(AddWarrantyRecordOwner.BackfillOwnerSql, TestContext.Current.CancellationToken);
        }

        // Assert
        using IServiceScope assertScope = factory.Services.CreateScope();
        ApplicationDbContext db = assertScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.Equal(await GetUserIdAsync(creator), (await db.WarrantyRecords.SingleAsync(r => r.Id == matched, TestContext.Current.CancellationToken)).OwnerId);
        Assert.Null((await db.WarrantyRecords.SingleAsync(r => r.Id == unmatched, TestContext.Current.CancellationToken)).OwnerId);

        HttpResponseMessage get = await creatorClient.GetAsync(RecordUrl(matched), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, get.StatusCode);
    }

    private static string NewUsername() => $"wr_owner_{Guid.NewGuid():N}"[..24];

    private static string RecordUrl(string id) => $"{Routes.WarrantyRecords.Base}/{id}";

    private static string? Detail(string problemJson) =>
        JsonDocument.Parse(problemJson).RootElement.TryGetProperty("detail", out JsonElement detail) ? detail.GetString() : null;

    private static async Task<(int Total, string[] Ids)> ListAsync(HttpClient client, string? query = null)
    {
        HttpResponseMessage response = await client.GetAsync(
            $"{Routes.WarrantyRecords.Base}?pageSize=100{(query is null ? string.Empty : "&" + query)}",
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        int total = json.RootElement.GetProperty("totalCount").GetInt32();
        string[] ids = [.. json.RootElement.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("id").GetString()!)];
        return (total, ids);
    }

    private async Task<string> CreateRecordAsync(HttpClient client, string model)
    {
        string brandId = await SeedBrandAsync();
        using StringContent brandContent = new(brandId);
        using StringContent modelContent = new(model);
        using StringContent durationContent = new("24");
        using StringContent purchaseDateContent = new(new DateOnly(2025, 1, 1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        using MultipartFormDataContent content = new()
        {
            { brandContent, nameof(CreateWarrantyRecordRequest.WarrantyBrandId) },
            { modelContent, nameof(CreateWarrantyRecordRequest.Model) },
            { durationContent, nameof(CreateWarrantyRecordRequest.Duration) },
            { purchaseDateContent, nameof(CreateWarrantyRecordRequest.PurchaseDate) }
        };

        HttpResponseMessage response = await client.PostAsync(Routes.WarrantyRecords.Base, content, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return json.RootElement.GetProperty("id").GetString()!;
    }

    private async Task<string> SeedBrandAsync()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        WarrantyBrand brand = new()
        {
            Id = $"wb_{Guid.NewGuid():N}",
            Name = $"Brand {Guid.NewGuid():N}",
            CreatedBy = "system",
            CreatedAt = DateTime.UtcNow
        };
        dbContext.WarrantyBrands.Add(brand);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        return brand.Id;
    }

    private async Task<string> SeedRecordAsync(string? ownerId, string createdBy)
    {
        string brandId = await SeedBrandAsync();
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        WarrantyRecord record = new()
        {
            Id = $"wr_{Guid.NewGuid():N}",
            OwnerId = ownerId,
            WarrantyBrandId = brandId,
            Model = "Legacy",
            PurchaseDate = new DateOnly(2025, 1, 1),
            Duration = 24,
            CreatedBy = createdBy,
            CreatedAt = DateTime.UtcNow
        };
        dbContext.WarrantyRecords.Add(record);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        // The audit interceptor overwrites CreatedBy with the current (here: no) user, so set it explicitly.
        await dbContext.WarrantyRecords
            .Where(r => r.Id == record.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.CreatedBy, createdBy), TestContext.Current.CancellationToken);
        return record.Id;
    }

    private async Task<string> GetUserIdAsync(string username)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await dbContext.Users.Where(u => u.Username == username).Select(u => u.Id).SingleAsync(TestContext.Current.CancellationToken);
    }
}
