using System.Net;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>AIS-042: production answers only on its own host names (AllowedHosts in appsettings.Production.json).</summary>
[Collection(AisAuthIntegrationTestCollection.Name)]
public sealed class HostFilteringTests(AisAuthWebApplicationFactory factory)
{
    [Theory]
    [InlineData("ais-api-ctexecaagrhfepdf.westeurope-01.azurewebsites.net", HttpStatusCode.Unauthorized)]
    [InlineData("api.elemiko.com", HttpStatusCode.Unauthorized)] // room for a custom domain
    [InlineData("localhost:8080", HttpStatusCode.Unauthorized)] // App Service start-up check
    [InlineData("evil.example", HttpStatusCode.BadRequest)]
    [InlineData("other-app.azurewebsites.net", HttpStatusCode.BadRequest)]
    [InlineData("elemiko.com.evil.example", HttpStatusCode.BadRequest)]
    public async Task InProduction_OnlyKnownHostsAreServed(string host, HttpStatusCode expected)
    {
        using WebApplicationFactory<Program> app = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");

            // These come from App Service settings in production.
            builder.UseSetting("Jwt:Issuer", "issuer");
            builder.UseSetting("Jwt:Audience", "audience");
            builder.UseSetting("AzureStorage:PublicContainer", "public");
            builder.UseSetting("AzureStorage:PrivateContainer", "private");
            builder.UseSetting(
                "APPLICATIONINSIGHTS_CONNECTION_STRING",
                "InstrumentationKey=00000000-0000-0000-0000-000000000000;IngestionEndpoint=https://localhost:1/;LiveEndpoint=https://localhost:1/");
        });
        using HttpRequestMessage request = new(HttpMethod.Get, "/api/warehouses");
        request.Headers.Host = host;

        HttpResponseMessage response = await app.CreateClient().SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(expected, response.StatusCode);
    }
}
