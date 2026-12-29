using System.Reflection.Metadata;
using AccountabilityInformationSystem.Api.Domain.Entities.Common;
using AccountabilityInformationSystem.Api.Settings;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using Azure.Storage.Sas;
using Microsoft.Extensions.Options;
using static System.Reflection.Metadata.BlobBuilder;

namespace AccountabilityInformationSystem.Api.Shared.Services.FileStoraging;

public sealed class AzureBlobFileStorage(
    BlobServiceClient blobService,
    IOptions<AzureStorageOptions> options) : IFileStorage
{
    private readonly AzureStorageOptions _options = options.Value;

    private string ContainerFor(bool isPrivate) => 
        isPrivate ? _options.PrivateContainer : _options.PublicContainer;

    public async Task<string> UploadAsync(
        Stream content, 
        string fileName, 
        string contentType, 
        bool isPrivate, 
        CancellationToken cancellationToken)
    {
        BlobContainerClient bliobContainer = blobService.GetBlobContainerClient(ContainerFor(isPrivate));

        // AIS-018: the extension and headers follow the detected type. A PDF is always downloaded, never shown inline.
        string extension = FileSignature.ExtensionFor(contentType);
        string blobName = $"af_{Guid.CreateVersion7():N}{(extension.Length > 0 ? extension : Path.GetExtension(fileName))}";
        BlobClient blobClient = bliobContainer.GetBlobClient(blobName);

        await blobClient.UploadAsync(content,
            new BlobHttpHeaders
            {
                ContentType = contentType,
                ContentDisposition = contentType == FileSignature.Pdf ? "attachment" : null
            },
            cancellationToken: cancellationToken);

        return blobName;
    }

    public Uri GetReadUrl(string blobName, bool isPrivate)
    {
        BlobClient blobClient = blobService.GetBlobContainerClient(ContainerFor(isPrivate)).GetBlobClient(blobName);

        TimeSpan lifetime = isPrivate
            ? TimeSpan.FromMinutes(_options.PrivateSasLifetimeMinutes)
            : TimeSpan.FromHours(_options.PublicSasLifetimeHours);

        BlobSasBuilder? sas = new(BlobSasPermissions.Read, DateTimeOffset.UtcNow.Add(lifetime))
        {
            BlobContainerName = blobClient.BlobContainerName,
            BlobName = blobClient.Name,

            // Real storage is https only; the local emulator uses http.
            Protocol = blobClient.Uri.Scheme == Uri.UriSchemeHttps ? SasProtocol.Https : SasProtocol.HttpsAndHttp
        };

        return blobClient.GenerateSasUri(sas);
    }

    public Task DeleteAsync(string blobName, bool isPrivate, CancellationToken cancellationToken)
    {
        return blobService.GetBlobContainerClient(ContainerFor(isPrivate))
            .GetBlobClient(blobName)
            .DeleteIfExistsAsync(cancellationToken: cancellationToken);
    }

    public async Task<StorageFile?> UploadAsStorageFileAsync(
        IFormFile? file, 
        string username, 
        bool isPrivate = true, 
        CancellationToken cancellationToken = default)
    {
        if (file == null)
        {
            return null;
        }

        string contentType = FileSignature.Detect(file) ?? "application/octet-stream";
        await using Stream stream = file.OpenReadStream();
        string blobName = await UploadAsync(
            stream, file.FileName, contentType, isPrivate, cancellationToken);

        return new StorageFile
        {
            Id = $"sf_{Guid.CreateVersion7()}",
            BlobName = blobName,
            IsPrivate = isPrivate,
            OriginalFileName = file.FileName,
            ContentType = contentType,
            SizeBytes = file.Length,
            CreatedBy = username,
            CreatedAt = DateTime.UtcNow
        };
    }
}
