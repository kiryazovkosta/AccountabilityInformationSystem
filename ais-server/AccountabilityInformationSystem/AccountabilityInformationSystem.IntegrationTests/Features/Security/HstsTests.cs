using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>AIS-040: Strict-Transport-Security outside Development.</summary>
[Collection(AisAuthIntegrationTestCollection.Name)]
public sealed class HstsTests(AisAuthWebApplicationFactory factory)
{
    private const string Header = "Strict-Transport-Security";

    [Fact]
    public async Task OutsideDevelopment_AnHttpsRequestBehindTheProxy_GetsTheHeader()
    {
        // App Service ends TLS at its front end and says so in X-Forwarded-Proto.
        using HttpResponseMessage response = await GetAsync("Staging", forwardedProto: "https");

        Assert.Equal("max-age=31536000", Assert.Single(response.Headers.GetValues(Header)));
    }

    [Fact]
    public async Task OutsideDevelopment_APlainHttpRequest_DoesNot()
    {
        using HttpResponseMessage response = await GetAsync("Staging", forwardedProto: "http");

        Assert.False(response.Headers.Contains(Header));
    }

    [Fact]
    public async Task InDevelopment_TheHeaderIsNotSent()
    {
        using HttpResponseMessage response = await GetAsync("Development", forwardedProto: "https");

        Assert.False(response.Headers.Contains(Header));
    }

    private async Task<HttpResponseMessage> GetAsync(string environment, string forwardedProto)
    {
        using WebApplicationFactory<Program> app = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);

            // appsettings.Development.json has these; outside Development they come from App Service settings.
            builder.UseSetting("Jwt:Issuer", "issuer");
            builder.UseSetting("Jwt:Audience", "audience");
            builder.UseSetting("Cors:AllowedOrigins:0", "https://client.example");
            builder.UseSetting("AzureStorage:PublicContainer", "public");
            builder.UseSetting("AzureStorage:PrivateContainer", "private");
        });
        HttpClient client = app.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://api.example"),
            AllowAutoRedirect = false
        });
        using HttpRequestMessage request = new(HttpMethod.Get, "/api/warehouses");
        request.Headers.Add("X-Forwarded-Proto", forwardedProto);
        request.Headers.Add("X-Forwarded-For", "203.0.113.7");
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }
}
