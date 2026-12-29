using System.Net;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>AIS-017: signed-in responses are never cached for others, by the server or by shared proxies.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class ResponseCachingTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    public static TheoryData<string> ExciseRoutes =>
    [
        Routes.ExciseNoms.ApCodes.Base,
        Routes.ExciseNoms.BrandNames.Base,
        Routes.ExciseNoms.CnCodes.Base
    ];

    [Theory]
    [MemberData(nameof(ExciseRoutes))]
    public async Task SignedInResponse_IsPrivate(string route)
    {
        HttpClient client = await factory.CreateAuthenticatedClientWithout2FaAsync("cacheuser");

        HttpResponseMessage response = await client.GetAsync($"{route}?page=1&pageSize=5", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.False(response.Headers.CacheControl?.Public ?? false, "Cache-Control must not be public");
        Assert.True(response.Headers.CacheControl?.Private ?? false, "Cache-Control must be private");
    }

    [Theory]
    [MemberData(nameof(ExciseRoutes))]
    public async Task AnonymousCaller_DoesNotGetASignedInUsersCachedResponse(string route)
    {
        string url = $"{route}?page=1&pageSize=7&cacheProbe={Guid.NewGuid():N}";
        HttpClient signedIn = await factory.CreateAuthenticatedClientWithout2FaAsync("cacheuser");
        HttpResponseMessage first = await signedIn.GetAsync(url, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        HttpClient anonymous = factory.CreateClient();
        HttpResponseMessage second = await anonymous.GetAsync(url, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, second.StatusCode);
    }
}
