using System.Net;
using AccountabilityInformationSystem.Api.Domain.Entities.Common;
using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>AIS-071: one signed-in user cannot add without limit.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class UserLimitsTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    [Fact]
    public async Task Writes_AreLimitedPerUser_NotForOthers_AndReadingStaysFree()
    {
        using WebApplicationFactory<Program> app = With(("WritePermitLimit", "3"));
        (HttpClient busy, _) = await CreateUserAsync(app);
        (HttpClient other, _) = await CreateUserAsync(app);
        for (int i = 0; i < 3; i++)
        {
            Assert.Equal(HttpStatusCode.Created, (await AddBrandAsync(busy)).StatusCode);
        }

        HttpResponseMessage refused = await AddBrandAsync(busy);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.True(refused.Headers.Contains("Retry-After"));
        Assert.Equal(HttpStatusCode.Created, (await AddBrandAsync(other)).StatusCode);
        Assert.Equal(
            HttpStatusCode.OK,
            (await busy.GetAsync(Routes.WarrantyBrands.Base, TestContext.Current.CancellationToken)).StatusCode);
    }

    [Fact]
    public async Task Brands_HaveAMaximumPerUser()
    {
        using WebApplicationFactory<Program> app = With(("MaxWarrantyBrands", "2"));
        (HttpClient client, _) = await CreateUserAsync(app);
        (HttpClient other, _) = await CreateUserAsync(app);
        await AddBrandAsync(client);
        await AddBrandAsync(client);

        HttpResponseMessage refused = await AddBrandAsync(client);

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("at most 2 brands", await ReadAsync(refused), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Created, (await AddBrandAsync(other)).StatusCode);
    }

    [Fact]
    public async Task Warranties_HaveAMaximumNumberPerUser()
    {
        using WebApplicationFactory<Program> app = With(("MaxWarrantyRecords", "1"));
        (HttpClient client, _) = await CreateUserAsync(app);
        (HttpClient other, _) = await CreateUserAsync(app);
        string brandId = await SeedBrandAsync();
        Assert.Equal(HttpStatusCode.Created, (await AddWarrantyAsync(client, brandId)).StatusCode);

        HttpResponseMessage refused = await AddWarrantyAsync(client, brandId);

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("at most 1 warranty records", await ReadAsync(refused), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Created, (await AddWarrantyAsync(other, brandId)).StatusCode);
    }

    [Fact]
    public async Task WarrantyFiles_HaveAMaximumSizePerUser()
    {
        using WebApplicationFactory<Program> app = With(("MaxWarrantyFilesMegabytes", "2"));
        (HttpClient client, string userId) = await CreateUserAsync(app);
        string brandId = await SeedBrandAsync();
        await SeedWarrantyAsync(userId, brandId, receiptBytes: 1024 * 1024, frontBytes: 1024 * 1024);

        HttpResponseMessage withFile = await AddWarrantyAsync(client, brandId, withReceipt: true);
        HttpResponseMessage withoutFile = await AddWarrantyAsync(client, brandId);

        Assert.Equal(HttpStatusCode.Conflict, withFile.StatusCode);
        Assert.Contains("at most 2 MB", await ReadAsync(withFile), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Created, withoutFile.StatusCode);
    }

    private WebApplicationFactory<Program> With(params (string Name, string Value)[] limits) =>
        factory.WithWebHostBuilder(builder =>
        {
            foreach ((string name, string value) in limits)
            {
                builder.UseSetting($"UserLimits:{name}", value);
            }
        });

    private async Task<(HttpClient Client, string UserId)> CreateUserAsync(WebApplicationFactory<Program> app)
    {
        string username = $"limit_{Guid.NewGuid():N}"[..20];
        HttpClient signedIn = await factory.CreateAuthenticatedClientWithout2FaAsync(username);
        HttpClient client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = signedIn.DefaultRequestHeaders.Authorization;
        using IServiceScope scope = factory.Services.CreateScope();
        string id = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Users
            .Where(u => u.Username == username).Select(u => u.Id).SingleAsync(TestContext.Current.CancellationToken);
        return (client, id);
    }

    private static Task<HttpResponseMessage> AddBrandAsync(HttpClient client) =>
        client.PostAsync(
            Routes.WarrantyBrands.Base,
            new MultipartFormDataContent { { new StringContent($"Brand {Guid.NewGuid():N}"), "Name" } },
            TestContext.Current.CancellationToken);

    private static Task<HttpResponseMessage> AddWarrantyAsync(HttpClient client, string brandId, bool withReceipt = false)
    {
        MultipartFormDataContent form = new()
        {
            { new StringContent(brandId), "WarrantyBrandId" },
            { new StringContent("TV"), "Model" },
            { new StringContent("2025-01-01"), "PurchaseDate" },
            { new StringContent("24"), "Duration" }
        };
        if (withReceipt)
        {
            ByteArrayContent file = new("%PDF-1.7 receipt"u8.ToArray());
            file.Headers.ContentType = new("application/pdf");
            form.Add(file, "Receipt", "receipt.pdf");
        }

        return client.PostAsync(Routes.WarrantyRecords.Base, form, TestContext.Current.CancellationToken);
    }

    private static Task<string> ReadAsync(HttpResponseMessage response) =>
        response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

    private async Task<string> SeedBrandAsync()
    {
        string id = $"wb_{Guid.NewGuid():N}";
        await SeedAsync(db => db.WarrantyBrands.Add(
            new WarrantyBrand { Id = id, Name = $"Brand {id}", CreatedBy = "system", CreatedAt = DateTime.UtcNow }));
        return id;
    }

    private Task SeedWarrantyAsync(string ownerId, string brandId, long receiptBytes, long frontBytes) =>
        SeedAsync(db => db.WarrantyRecords.Add(new WarrantyRecord
        {
            Id = $"wr_{Guid.NewGuid():N}",
            OwnerId = ownerId,
            WarrantyBrandId = brandId,
            Model = "Seeded",
            PurchaseDate = new DateOnly(2025, 1, 1),
            Duration = 24,
            Receipt = StoredFile(receiptBytes),
            FrontImage = StoredFile(frontBytes),
            CreatedBy = "system",
            CreatedAt = DateTime.UtcNow
        }));

    private static StorageFile StoredFile(long bytes) => new()
    {
        Id = $"sf_{Guid.NewGuid():N}",
        BlobName = $"blob-{Guid.NewGuid():N}",
        IsPrivate = true,
        OriginalFileName = "file.pdf",
        ContentType = "application/pdf",
        SizeBytes = bytes,
        CreatedBy = "system",
        CreatedAt = DateTime.UtcNow
    };

    private async Task SeedAsync(Action<ApplicationDbContext> add)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        add(db);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }
}
