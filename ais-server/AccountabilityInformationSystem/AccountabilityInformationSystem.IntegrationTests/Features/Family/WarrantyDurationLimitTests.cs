using System.Globalization;
using System.Net;
using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Family.WarrantyRecords.Create;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Infrastructure.Migrations.Application;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Family;

// AIS-010: the probe created a record with Duration = 2000000000; it was saved, then the list returned 500.
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class WarrantyDurationLimitTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private const string Username = "durationuser";

    [Theory]
    [InlineData("601")]
    [InlineData("2000000000")]
    public async Task Create_ShouldReturnBadRequest_AndSaveNothing_ForATooLongDuration(string duration)
    {
        // Arrange
        HttpClient client = await factory.CreateAuthenticatedClientWithout2FaAsync(Username);
        string model = $"Too long {Guid.NewGuid():N}";

        // Act
        HttpResponseMessage response = await CreateAsync(client, model, duration, "2026-01-01");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await db.WarrantyRecords.AnyAsync(record => record.Model == model, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Create_ShouldAcceptTheLongestAllowedDuration()
    {
        // Arrange
        HttpClient client = await factory.CreateAuthenticatedClientWithout2FaAsync(Username);

        // Act
        HttpResponseMessage response = await CreateAsync(client, $"Fifty years {Guid.NewGuid():N}", "600", "2026-01-01");

        // Assert
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Create_ShouldReturnBadRequest_ForAPurchaseDateThatWouldOverflow()
    {
        // Arrange
        HttpClient client = await factory.CreateAuthenticatedClientWithout2FaAsync(Username);

        // Act
        HttpResponseMessage response = await CreateAsync(client, $"Far future {Guid.NewGuid():N}", "12", "9999-12-01");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CapDurationMigration_ShouldRepairAnOldBadRow_SoTheListWorksAgain()
    {
        // Arrange: a row saved before the limit existed, written straight to the database.
        HttpClient client = await factory.CreateAuthenticatedClientWithout2FaAsync("durationlegacy");
        string recordId = $"wr_{Guid.NewGuid():N}";
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            User owner = await db.Users.SingleAsync(user => user.Username == "durationlegacy", TestContext.Current.CancellationToken);
            WarrantyBrand brand = new()
            {
                Id = $"wb_{Guid.NewGuid():N}",
                Name = $"Legacy Brand {Guid.NewGuid():N}",
                CreatedBy = "system",
                CreatedAt = DateTime.UtcNow
            };
            db.WarrantyBrands.Add(brand);
            db.WarrantyRecords.Add(new WarrantyRecord
            {
                Id = recordId,
                OwnerId = owner.Id,
                WarrantyBrandId = brand.Id,
                Model = "Legacy",
                PurchaseDate = new DateOnly(2026, 1, 1),
                Duration = 12,
                CreatedBy = owner.Username,
                CreatedAt = DateTime.UtcNow
            });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE [family].[WarrantyRecords] SET [Duration] = 2000000000 WHERE [Id] = {0}",
                [recordId],
                TestContext.Current.CancellationToken);
        }

        // Act
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.ExecuteSqlRawAsync(CapWarrantyDuration.CapDurationSql, TestContext.Current.CancellationToken);
        }

        HttpResponseMessage list = await client.GetAsync(Routes.WarrantyRecords.Base, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        using IServiceScope check = factory.Services.CreateScope();
        ApplicationDbContext checkDb = check.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        WarrantyRecord repaired = await checkDb.WarrantyRecords.SingleAsync(record => record.Id == recordId, TestContext.Current.CancellationToken);
        Assert.Equal(600, repaired.Duration);
    }

    private async Task<HttpResponseMessage> CreateAsync(HttpClient client, string model, string duration, string purchaseDate)
    {
        string brandId;
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            WarrantyBrand brand = new()
            {
                Id = $"wb_{Guid.NewGuid():N}",
                Name = $"Duration Brand {Guid.NewGuid():N}",
                CreatedBy = "system",
                CreatedAt = DateTime.UtcNow
            };
            db.WarrantyBrands.Add(brand);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            brandId = brand.Id;
        }

        using StringContent brandContent = new(brandId);
        using StringContent modelContent = new(model);
        using StringContent durationContent = new(duration);
        using StringContent purchaseDateContent = new(purchaseDate.ToString(CultureInfo.InvariantCulture));
        using MultipartFormDataContent content = new()
        {
            { brandContent, nameof(CreateWarrantyRecordRequest.WarrantyBrandId) },
            { modelContent, nameof(CreateWarrantyRecordRequest.Model) },
            { durationContent, nameof(CreateWarrantyRecordRequest.Duration) },
            { purchaseDateContent, nameof(CreateWarrantyRecordRequest.PurchaseDate) }
        };

        return await client.PostAsync(Routes.WarrantyRecords.Base, content, TestContext.Current.CancellationToken);
    }
}
