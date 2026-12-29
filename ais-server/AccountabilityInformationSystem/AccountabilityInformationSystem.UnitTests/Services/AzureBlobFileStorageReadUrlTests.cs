using System.ComponentModel.DataAnnotations;
using System.Globalization;
using AccountabilityInformationSystem.Api.Settings;
using AccountabilityInformationSystem.Api.Shared.Services.FileStoraging;
using Azure.Storage;
using Azure.Storage.Blobs;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace AccountabilityInformationSystem.UnitTests.Services;

/// <summary>AIS-041: read links are short-lived, read-only and https only. Signing needs no network.</summary>
public class AzureBlobFileStorageReadUrlTests
{
    [Theory]
    [InlineData(true, "private", 10)]
    [InlineData(false, "public", 24 * 60)]
    public void ReadUrl_ExpiresAfterTheConfiguredTime(bool isPrivate, string container, int minutes)
    {
        DateTimeOffset before = DateTimeOffset.UtcNow;

        Uri url = Storage("https://account.blob.core.windows.net").GetReadUrl("photo.jpg", isPrivate);

        Dictionary<string, StringValues> query = QueryHelpers.ParseQuery(url.Query);
        DateTimeOffset expires = DateTimeOffset.Parse(query["se"].ToString(), CultureInfo.InvariantCulture);
        Assert.Equal($"/{container}/photo.jpg", url.AbsolutePath);
        Assert.InRange(expires, before.AddMinutes(minutes).AddSeconds(-1), DateTimeOffset.UtcNow.AddMinutes(minutes));
        Assert.Equal("r", query["sp"].ToString());
        Assert.Equal("https", query["spr"].ToString());
    }

    [Fact]
    public void ReadUrl_StillWorksWithTheHttpEmulator()
    {
        Uri url = Storage("http://127.0.0.1:10000/devstoreaccount1").GetReadUrl("photo.jpg", isPrivate: false);

        Assert.Equal("https,http", QueryHelpers.ParseQuery(url.Query)["spr"].ToString());
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(24, true)]
    [InlineData(168, true)]
    [InlineData(24 * 365, false)]
    public void PublicLifetime_IsAtMostAWeek(int hours, bool valid)
    {
        AzureStorageOptions options = new() { PublicContainer = "public", PrivateContainer = "private", PublicSasLifetimeHours = hours };

        Assert.Equal(valid, Validator.TryValidateObject(options, new ValidationContext(options), null, validateAllProperties: true));
    }

    private static AzureBlobFileStorage Storage(string address) => new(
        new BlobServiceClient(new Uri(address), new StorageSharedKeyCredential("account", Convert.ToBase64String(new byte[32]))),
        Options.Create(new AzureStorageOptions
        {
            PublicContainer = "public",
            PrivateContainer = "private",
            PrivateSasLifetimeMinutes = 10
        }));
}
