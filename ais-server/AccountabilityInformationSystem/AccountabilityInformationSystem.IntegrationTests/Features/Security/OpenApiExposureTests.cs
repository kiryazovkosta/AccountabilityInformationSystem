using System.Net;
using AccountabilityInformationSystem.Api.Shared.Extensions;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>AIS-015: the API description is not served when it is switched off (the production default).</summary>
[Collection(AisAuthIntegrationTestCollection.Name)]
public sealed class OpenApiExposureTests(AisAuthWebApplicationFactory factory)
{
    public static TheoryData<string> Paths => ["/openapi/v1.json", "/scalar/v1"];

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task ApiDescription_IsServed_InDevelopment(string path)
    {
        HttpClient client = factory.CreateClient();

        HttpResponseMessage response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Paths))]
    public async Task ApiDescription_IsNotServed_WhenSwitchedOff(string path)
    {
        using WebApplicationFactory<Program> off = factory.WithWebHostBuilder(
            builder => builder.UseSetting(OpenApiExposure.SettingKey, "false"));
        HttpClient client = off.CreateClient();

        HttpResponseMessage response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
