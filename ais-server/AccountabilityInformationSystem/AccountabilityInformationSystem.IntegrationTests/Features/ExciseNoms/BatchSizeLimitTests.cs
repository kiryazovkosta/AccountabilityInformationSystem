using System.Net;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.ExciseNoms.Shared.CreateBatch;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.ExciseNoms;

/// <summary>AIS-044: every batch endpoint refuses more than 500 entries and limits the request body.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class BatchSizeLimitTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    [Theory]
    [InlineData(Routes.ExciseNoms.ApCodes.Base)]
    [InlineData(Routes.ExciseNoms.BrandNames.Base)]
    [InlineData(Routes.ExciseNoms.CnCodes.Base)]
    public async Task TooManyEntries_Gives400(string route)
    {
        HttpClient client = await factory.CreateAuthenticatedClientInRoleAsync(Role.FlowUser, $"batch_{Guid.NewGuid():N}"[..20]);
        object entry = new { code = "A100", descriptionBg = "Описание", descriptionEn = "Description", isUsed = false };

        HttpResponseMessage response = await client.PostAsJsonAsync(
            $"{route}/batch",
            new { entries = Enumerable.Repeat(entry, CreateExciseNomenclatureBatchLimits.MaxEntries + 1) },
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("at most 500", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken), StringComparison.Ordinal);
    }

    [Fact]
    public void EveryBatchEndpoint_HasTheBodyLimit()
    {
        // The test server does not enforce body limits (Kestrel does), so check that the endpoints ask for it.
        List<RouteEndpoint> batches = [.. factory.Services.GetServices<EndpointDataSource>()
            .SelectMany(source => source.Endpoints).OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.RawText!.EndsWith("/batch", StringComparison.Ordinal)).Distinct()];

        Assert.NotEmpty(batches);
        Assert.All(batches, e => Assert.Equal(
            CreateExciseNomenclatureBatchLimits.MaxRequestBytes,
            e.Metadata.GetMetadata<IRequestSizeLimitMetadata>()?.MaxRequestBodySize));
    }
}
