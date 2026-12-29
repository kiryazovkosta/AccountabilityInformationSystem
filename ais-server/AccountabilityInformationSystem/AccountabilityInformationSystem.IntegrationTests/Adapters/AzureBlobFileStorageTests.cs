using System.Net;
using System.Text;
using AccountabilityInformationSystem.Api.Domain.Entities.Common;
using AccountabilityInformationSystem.Api.Settings;
using AccountabilityInformationSystem.Api.Shared.Services.FileStoraging;
using Azure.Storage.Blobs;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace AccountabilityInformationSystem.IntegrationTests.Adapters;

/// <summary>AIS-056: the real blob storage adapter against Azurite, Microsoft's storage emulator.</summary>
public sealed class AzureBlobFileStorageTests : IAsyncLifetime
{
    private const int BlobPort = 10000;

    // The emulator's public, documented account; it exists only inside the test container.
    private const string AccountName = "devstoreaccount1";
    private const string AccountKey = "Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==";

    private static readonly byte[] Jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 1, 2, 3, 4, 5, 6, 7, 8];
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.7 test receipt");

    private readonly IContainer _azurite = new ContainerBuilder("mcr.microsoft.com/azure-storage/azurite:3.38.0")
        .WithCommand("azurite-blob", "--blobHost", "0.0.0.0", "--skipApiVersionCheck", "--inMemoryPersistence")
        .WithPortBinding(BlobPort, assignRandomHostPort: true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("successfully listens"))
        .Build();

    private readonly HttpClient _http = new();
    private BlobServiceClient _service = null!;
    private AzureBlobFileStorage _storage = null!;

    public async ValueTask InitializeAsync()
    {
        await _azurite.StartAsync(TestContext.Current.CancellationToken);
        _service = new BlobServiceClient(
            $"DefaultEndpointsProtocol=http;AccountName={AccountName};AccountKey={AccountKey};" +
            $"BlobEndpoint=http://127.0.0.1:{_azurite.GetMappedPublicPort(BlobPort)}/{AccountName};");
        await _service.CreateBlobContainerAsync("public");
        await _service.CreateBlobContainerAsync("private");
        _storage = new AzureBlobFileStorage(_service, Options.Create(Settings()));
    }

    // Bound from configuration, as in the app, so both names of the public lifetime work (AIS-041 renames it).
    private static AzureStorageOptions Settings() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["PublicContainer"] = "public",
            ["PrivateContainer"] = "private",
            ["PrivateSasLifetimeMinutes"] = "10",
            ["PublicSasLifetimeDays"] = "1",
            ["PublicSasLifetimeHours"] = "24"
        })
        .Build()
        .Get<AzureStorageOptions>()!;

    public async ValueTask DisposeAsync()
    {
        _http.Dispose();
        await _azurite.DisposeAsync();
    }

    [Theory]
    [InlineData(true, "private")]
    [InlineData(false, "public")]
    public async Task Upload_StoresTheFile_AndTheReadLinkOpensIt(bool isPrivate, string container)
    {
        StorageFile file = (await _storage.UploadAsStorageFileAsync(
            FormFile("my photo.jpg", "image/jpeg", Jpeg), "kosta", isPrivate, TestContext.Current.CancellationToken))!;

        using HttpResponseMessage download = await _http.GetAsync(_storage.GetReadUrl(file.BlobName, isPrivate), TestContext.Current.CancellationToken);

        Assert.True(await ExistsAsync(container, file.BlobName));
        Assert.EndsWith(".jpg", file.BlobName, StringComparison.Ordinal);
        Assert.DoesNotContain("photo", file.BlobName, StringComparison.Ordinal);
        Assert.Equal(("my photo.jpg", "image/jpeg", (long)Jpeg.Length, "kosta", isPrivate),
            (file.OriginalFileName, file.ContentType, file.SizeBytes, file.CreatedBy, file.IsPrivate));
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal("image/jpeg", download.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Jpeg, await download.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task APdf_IsServedAsADownload()
    {
        StorageFile file = (await _storage.UploadAsStorageFileAsync(
            FormFile("receipt.pdf", "application/pdf", Pdf), "kosta", cancellationToken: TestContext.Current.CancellationToken))!;

        using HttpResponseMessage download = await _http.GetAsync(_storage.GetReadUrl(file.BlobName, true), TestContext.Current.CancellationToken);

        Assert.Equal("attachment", download.Content.Headers.ContentDisposition?.DispositionType);
    }

    [Fact]
    public async Task AFile_CannotBeReadWithoutAValidLink()
    {
        StorageFile first = (await _storage.UploadAsStorageFileAsync(FormFile("a.jpg", "image/jpeg", Jpeg), "kosta", cancellationToken: TestContext.Current.CancellationToken))!;
        StorageFile second = (await _storage.UploadAsStorageFileAsync(FormFile("b.jpg", "image/jpeg", Jpeg), "kosta", cancellationToken: TestContext.Current.CancellationToken))!;
        Uri link = _storage.GetReadUrl(first.BlobName, true);
        Uri unsigned = new(link.GetLeftPart(UriPartial.Path));
        Uri otherFile = new(link.AbsoluteUri.Replace(first.BlobName, second.BlobName, StringComparison.Ordinal));

        using HttpResponseMessage withoutSignature = await _http.GetAsync(unsigned, TestContext.Current.CancellationToken);
        using HttpResponseMessage wrongFile = await _http.GetAsync(otherFile, TestContext.Current.CancellationToken);
        using HttpResponseMessage delete = await _http.DeleteAsync(link, TestContext.Current.CancellationToken);

        Assert.False(withoutSignature.IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, wrongFile.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
    }

    [Fact]
    public async Task Delete_RemovesTheFile_AndMayBeRepeated()
    {
        StorageFile file = (await _storage.UploadAsStorageFileAsync(FormFile("a.jpg", "image/jpeg", Jpeg), "kosta", cancellationToken: TestContext.Current.CancellationToken))!;

        await _storage.DeleteAsync(file.BlobName, isPrivate: true, TestContext.Current.CancellationToken);
        await _storage.DeleteAsync(file.BlobName, isPrivate: true, TestContext.Current.CancellationToken);

        Assert.False(await ExistsAsync("private", file.BlobName));
    }

    [Fact]
    public async Task NoFile_StoresNothing() =>
        Assert.Null(await _storage.UploadAsStorageFileAsync(null, "kosta", cancellationToken: TestContext.Current.CancellationToken));

    private async Task<bool> ExistsAsync(string container, string blob) =>
        await _service.GetBlobContainerClient(container).GetBlobClient(blob).ExistsAsync(TestContext.Current.CancellationToken);

    private static FormFile FormFile(string name, string contentType, byte[] content) =>
        new(new MemoryStream(content), 0, content.Length, "file", name) { Headers = new HeaderDictionary(), ContentType = contentType };
}
