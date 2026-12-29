using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using AccountabilityInformationSystem.Api.Domain.Entities.Common;
using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;
using AccountabilityInformationSystem.Api.Features.Family.WarrantyRecords.Create;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Shared.Services.FileStoraging;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Family;

/// <summary>
/// AIS-030: a record and its files must not drift apart. Delete removes the rows before the
/// blobs, so a storage failure cannot leave a record with missing files; a failed create removes
/// the blobs it already uploaded.
/// </summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class WarrantyRecordFileConsistencyTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private static readonly byte[] Png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];

    [Fact]
    public async Task Delete_StillDeletesTheRecord_WhenBlobStorageFails()
    {
        ScriptedFileStorage storage = new() { FailDeletes = true };
        (HttpClient client, string ownerId) = await ClientWithStorageAsync(storage);
        (string recordId, string fileId) = await SeedRecordWithReceiptAsync(ownerId);

        HttpResponseMessage response = await client.DeleteAsync($"{Routes.WarrantyRecords.Base}/{recordId}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        Assert.False(await db.WarrantyRecords.AnyAsync(r => r.Id == recordId, TestContext.Current.CancellationToken));
        Assert.False(await db.StorageFiles.AnyAsync(f => f.Id == fileId, TestContext.Current.CancellationToken));
        Assert.Single(storage.DeleteAttempts);
    }

    [Fact]
    public async Task Delete_RemovesTheBlobOnlyAfterTheRowIsGone()
    {
        ScriptedFileStorage storage = new();
        (HttpClient client, string ownerId) = await ClientWithStorageAsync(storage);
        (string recordId, string _) = await SeedRecordWithReceiptAsync(ownerId);
        storage.OnDelete = async () =>
        {
            using IServiceScope scope = factory.Services.CreateScope();
            ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            storage.RecordExistedAtDelete = await db.WarrantyRecords.AnyAsync(r => r.Id == recordId);
        };

        HttpResponseMessage response = await client.DeleteAsync($"{Routes.WarrantyRecords.Base}/{recordId}", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(storage.RecordExistedAtDelete);
    }

    [Fact]
    public async Task Create_RemovesUploadedBlobs_WhenALaterUploadFails()
    {
        ScriptedFileStorage storage = new() { FailUploadNumber = 2 };
        (HttpClient client, string _) = await ClientWithStorageAsync(storage);
        string model = $"Fails {Guid.NewGuid():N}";

        HttpResponseMessage response = await PostRecordAsync(client, model);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Single(storage.Uploaded);
        Assert.Equal(storage.Uploaded, storage.DeleteAttempts);
        Assert.False(await RecordExistsAsync(model));
    }

    [Fact]
    public async Task Create_RemovesUploadedBlobs_WhenTheSaveFails()
    {
        // A content type longer than the column makes SaveChanges fail after both uploads.
        ScriptedFileStorage storage = new() { ContentTypeOverride = new string('x', 300) };
        (HttpClient client, string _) = await ClientWithStorageAsync(storage);
        string model = $"Fails {Guid.NewGuid():N}";

        HttpResponseMessage response = await PostRecordAsync(client, model);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal(2, storage.Uploaded.Count);
        Assert.Equal(storage.Uploaded.Order(), storage.DeleteAttempts.Order());
        Assert.False(await RecordExistsAsync(model));
    }

    [Fact]
    public async Task Create_KeepsTheBlobs_WhenItSucceeds()
    {
        ScriptedFileStorage storage = new();
        (HttpClient client, string _) = await ClientWithStorageAsync(storage);

        HttpResponseMessage response = await PostRecordAsync(client, $"Works {Guid.NewGuid():N}");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(2, storage.Uploaded.Count);
        Assert.Empty(storage.DeleteAttempts);
    }

    private async Task<(HttpClient Client, string OwnerId)> ClientWithStorageAsync(ScriptedFileStorage storage)
    {
        string username = $"wr_files_{Guid.NewGuid():N}"[..24];
        HttpClient signedIn = await factory.CreateAuthenticatedClientWithout2FaAsync(username);

        WebApplicationFactory<Program> custom = factory.WithWebHostBuilder(b =>
            b.ConfigureTestServices(s => s.AddSingleton<IFileStorage>(storage)));
        HttpClient client = custom.CreateClient();
        client.DefaultRequestHeaders.Authorization = signedIn.DefaultRequestHeaders.Authorization;

        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        string ownerId = await db.Users.Where(u => u.Username == username).Select(u => u.Id).SingleAsync(TestContext.Current.CancellationToken);
        return (client, ownerId);
    }

    private async Task<string> SeedBrandAsync()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        WarrantyBrand brand = new() { Id = $"wb_{Guid.NewGuid():N}", Name = $"Brand {Guid.NewGuid():N}", CreatedBy = "system", CreatedAt = DateTime.UtcNow };
        db.WarrantyBrands.Add(brand);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return brand.Id;
    }

    private async Task<(string RecordId, string FileId)> SeedRecordWithReceiptAsync(string ownerId)
    {
        string brandId = await SeedBrandAsync();
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        StorageFile file = new()
        {
            Id = $"sf_{Guid.NewGuid():N}", BlobName = $"blob_{Guid.NewGuid():N}.pdf", IsPrivate = true,
            OriginalFileName = "r.pdf", ContentType = "application/pdf", SizeBytes = 5, CreatedBy = "system", CreatedAt = DateTime.UtcNow
        };
        WarrantyRecord record = new()
        {
            Id = $"wr_{Guid.NewGuid():N}", OwnerId = ownerId, WarrantyBrandId = brandId, Model = "With receipt",
            PurchaseDate = new DateOnly(2025, 1, 1), Duration = 24, Receipt = file, CreatedBy = "system", CreatedAt = DateTime.UtcNow
        };
        db.WarrantyRecords.Add(record);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return (record.Id, file.Id);
    }

    private async Task<HttpResponseMessage> PostRecordAsync(HttpClient client, string model)
    {
        string brandId = await SeedBrandAsync();
        using StringContent brand = new(brandId);
        using StringContent modelContent = new(model);
        using StringContent duration = new("24");
        using StringContent purchased = new(new DateOnly(2025, 1, 1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        using ByteArrayContent front = new(Png);
        front.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using ByteArrayContent back = new(Png);
        back.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using MultipartFormDataContent content = new()
        {
            { brand, nameof(CreateWarrantyRecordRequest.WarrantyBrandId) },
            { modelContent, nameof(CreateWarrantyRecordRequest.Model) },
            { duration, nameof(CreateWarrantyRecordRequest.Duration) },
            { purchased, nameof(CreateWarrantyRecordRequest.PurchaseDate) },
            { front, nameof(CreateWarrantyRecordRequest.FrontImage), "front.png" },
            { back, nameof(CreateWarrantyRecordRequest.BackImage), "back.png" },
        };
        return await client.PostAsync(Routes.WarrantyRecords.Base, content, TestContext.Current.CancellationToken);
    }

    private async Task<bool> RecordExistsAsync(string model)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await db.WarrantyRecords.AnyAsync(r => r.Model == model, TestContext.Current.CancellationToken);
    }

    private sealed class ScriptedFileStorage : IFileStorage
    {
        private int _uploads;

        public bool FailDeletes { get; init; }
        public int FailUploadNumber { get; init; }
        public string? ContentTypeOverride { get; init; }
        public Func<Task>? OnDelete { get; set; }
        public bool? RecordExistedAtDelete { get; set; }
        public ConcurrentQueue<string> UploadedQueue { get; } = new();
        public ConcurrentQueue<string> DeleteQueue { get; } = new();
        public List<string> Uploaded => [.. UploadedQueue];
        public List<string> DeleteAttempts => [.. DeleteQueue];

        public Task<string> UploadAsync(Stream content, string fileName, string contentType, bool isPrivate, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Uri GetReadUrl(string blobName, bool isPrivate) => new($"https://fake-storage.local/{blobName}");

        public async Task DeleteAsync(string blobName, bool isPrivate, CancellationToken cancellationToken)
        {
            DeleteQueue.Enqueue(blobName);
            if (OnDelete is not null)
            {
                await OnDelete();
            }

            if (FailDeletes)
            {
                throw new IOException("Storage is down.");
            }
        }

        public Task<StorageFile?> UploadAsStorageFileAsync(IFormFile? file, string username, bool isPrivate = true, CancellationToken cancellationToken = default)
        {
            if (file is null)
            {
                return Task.FromResult<StorageFile?>(null);
            }

            if (Interlocked.Increment(ref _uploads) == FailUploadNumber)
            {
                throw new IOException("Upload failed.");
            }

            string blobName = $"blob_{Guid.NewGuid():N}.png";
            UploadedQueue.Enqueue(blobName);
            return Task.FromResult<StorageFile?>(new StorageFile
            {
                Id = $"sf_{Guid.NewGuid():N}", BlobName = blobName, IsPrivate = isPrivate, OriginalFileName = file.FileName,
                ContentType = ContentTypeOverride ?? file.ContentType, SizeBytes = file.Length, CreatedBy = username, CreatedAt = DateTime.UtcNow
            });
        }
    }
}
