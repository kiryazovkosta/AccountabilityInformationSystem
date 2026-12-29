using System.Net;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.ForgotPassword;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

// AIS-004: per-IP rate limits on the anonymous sign-in endpoints. Each test uses its own client address
// (X-Forwarded-For, as the Azure App Service front end sends it), so the tests do not share a bucket.
[Collection(AisLowRateLimitIntegrationTestCollection.Name)]
public sealed class AuthRateLimitingTests(AisLowRateLimitWebApplicationFactory factory)
{
    [Fact]
    public async Task Login_ShouldReturn429_AfterTheCredentialLimit()
    {
        // Arrange
        HttpClient client = ClientFrom("203.0.113.10");
        for (int attempt = 0; attempt < AisLowRateLimitWebApplicationFactory.CredentialLimit; attempt++)
        {
            HttpResponseMessage allowed = await LoginAsync(client, $"nobody{attempt}");
            Assert.Equal(HttpStatusCode.Unauthorized, allowed.StatusCode);
        }

        // Act
        HttpResponseMessage response = await LoginAsync(client, "nobody-extra");

        // Assert
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.True(response.Headers.Contains("Retry-After"));
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
        Assert.Equal(429, problem!.Status);
    }

    [Fact]
    public async Task Login_ShouldNotBeLimited_ForAnotherClientAddress()
    {
        // Arrange
        HttpClient busy = ClientFrom("203.0.113.11");
        for (int attempt = 0; attempt <= AisLowRateLimitWebApplicationFactory.CredentialLimit; attempt++)
        {
            await LoginAsync(busy, $"busy{attempt}");
        }

        HttpClient other = ClientFrom("203.0.113.12");

        // Act
        HttpResponseMessage response = await LoginAsync(other, "someone");

        // Assert
        Assert.Equal(HttpStatusCode.TooManyRequests, (await LoginAsync(busy, "busy-again")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_ShouldUseTheAddressAddedByTheProxy_NotOneTheClientMadeUp()
    {
        // Arrange: the client puts a fresh fake address first on every request, but the front end appends the
        // real one last; only the last entry is trusted, so all requests share one bucket.
        HttpClient client = factory.CreateClient();
        HttpStatusCode last = HttpStatusCode.OK;

        // Act
        for (int attempt = 0; attempt <= AisLowRateLimitWebApplicationFactory.CredentialLimit; attempt++)
        {
            using HttpRequestMessage request = new(HttpMethod.Post, Routes.Auth.Login)
            {
                Content = JsonContent.Create(new LoginUserRequest { Username = $"spoof{attempt}", Password = "Wr0ng@pass" })
            };
            request.Headers.Add("X-Forwarded-For", $"198.51.100.{attempt + 1}, 203.0.113.13");
            HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);
            last = response.StatusCode;
        }

        // Assert
        Assert.Equal(HttpStatusCode.TooManyRequests, last);
    }

    [Fact]
    public async Task ForgotPassword_ShouldReturn429_AfterTheEmailLimit()
    {
        // Arrange
        HttpClient client = ClientFrom("203.0.113.14");
        for (int attempt = 0; attempt < AisLowRateLimitWebApplicationFactory.EmailLimit; attempt++)
        {
            HttpResponseMessage allowed = await ForgotPasswordAsync(client);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, allowed.StatusCode);
        }

        // Act
        HttpResponseMessage response = await ForgotPasswordAsync(client);

        // Assert
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
    }

    [Fact]
    public async Task EmailLimit_ShouldNotUseUpTheCredentialLimit()
    {
        // Arrange
        HttpClient client = ClientFrom("203.0.113.15");
        for (int attempt = 0; attempt <= AisLowRateLimitWebApplicationFactory.EmailLimit; attempt++)
        {
            await ForgotPasswordAsync(client);
        }

        // Act
        HttpResponseMessage response = await LoginAsync(client, "separate-bucket");

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ReadEndpoints_ShouldNotBeRateLimited()
    {
        // Arrange
        HttpClient client = ClientFrom("203.0.113.16");

        // Act
        HttpStatusCode[] codes = new HttpStatusCode[AisLowRateLimitWebApplicationFactory.CredentialLimit * 3];
        for (int index = 0; index < codes.Length; index++)
        {
            codes[index] = (await client.GetAsync("/api/identity/auth/csrf-token", TestContext.Current.CancellationToken)).StatusCode;
        }

        // Assert
        Assert.DoesNotContain(HttpStatusCode.TooManyRequests, codes);
    }

    private HttpClient ClientFrom(string address)
    {
        HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", address);
        return client;
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string username) =>
        client.PostAsJsonAsync(
            Routes.Auth.Login,
            new LoginUserRequest { Username = username, Password = "Wr0ng@pass" },
            TestContext.Current.CancellationToken);

    private static Task<HttpResponseMessage> ForgotPasswordAsync(HttpClient client) =>
        client.PostAsJsonAsync(
            Routes.Auth.ForgotPassword,
            new ForgotPasswordRequest { Username = "nobody" },
            TestContext.Current.CancellationToken);
}
