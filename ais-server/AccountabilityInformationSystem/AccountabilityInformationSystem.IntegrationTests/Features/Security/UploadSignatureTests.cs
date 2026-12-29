using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;
using AccountabilityInformationSystem.Api.Features.Family.WarrantyRecords.Create;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>AIS-018: uploads are checked by their bytes, not by the name or Content-Type the client sends.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class UploadSignatureTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private static readonly byte[] RealPng = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0x00, 0x00, 0x00, 0x0D];
    private static readonly byte[] Html = "<html><script>alert(document.cookie)</script></html>"u8.ToArray();

    [Theory]
    [InlineData(nameof(CreateWarrantyRecordRequest.Receipt))]
    [InlineData(nameof(CreateWarrantyRecordRequest.FrontImage))]
    [InlineData(nameof(CreateWarrantyRecordRequest.BackImage))]
    public async Task HtmlRenamedToPng_IsRejected(string field)
    {
        HttpResponseMessage response = await CreateWithFileAsync(field, Html, "photo.png", "image/png");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task PdfSentAsPng_IsRejected()
    {
        HttpResponseMessage response = await CreateWithFileAsync(
            nameof(CreateWarrantyRecordRequest.FrontImage), "%PDF-1.7\n"u8.ToArray(), "photo.png", "image/png");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task RealPng_IsAccepted()
    {
        HttpResponseMessage response = await CreateWithFileAsync(
            nameof(CreateWarrantyRecordRequest.FrontImage), RealPng, "photo.png", "image/png");

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    private async Task<HttpResponseMessage> CreateWithFileAsync(string field, byte[] bytes, string fileName, string contentType)
    {
        HttpClient client = await factory.CreateAuthenticatedClientWithout2FaAsync("uploaduser");
        string brandId = await CreateWarrantyBrandAsync();

        using StringContent brand = new(brandId);
        using StringContent model = new("UP01");
        using StringContent duration = new("24");
        using StringContent purchaseDate = new(DateOnly.FromDateTime(DateTime.Today).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        using ByteArrayContent file = new(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        using MultipartFormDataContent content = new()
        {
            { brand, nameof(CreateWarrantyRecordRequest.WarrantyBrandId) },
            { model, nameof(CreateWarrantyRecordRequest.Model) },
            { duration, nameof(CreateWarrantyRecordRequest.Duration) },
            { purchaseDate, nameof(CreateWarrantyRecordRequest.PurchaseDate) },
            { file, field, fileName }
        };

        return await client.PostAsync(Routes.WarrantyRecords.Base, content, TestContext.Current.CancellationToken);
    }

    private async Task<string> CreateWarrantyBrandAsync()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        WarrantyBrand brand = new()
        {
            Id = $"wb_{Guid.NewGuid():N}",
            Name = $"Upload Brand {Guid.NewGuid():N}",
            CreatedBy = "system",
            CreatedAt = DateTime.UtcNow
        };
        dbContext.WarrantyBrands.Add(brand);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);
        return brand.Id;
    }
}
