using System.Net;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>AIS-075: "Remember me" decides whether the browser keeps the sign-in after it is closed.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class RememberMeTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private const string Password = "K0st@123!";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cookies_HaveAnExpiryDate_OnlyWithRememberMe_AlsoAfterARefresh(bool remember)
    {
        string username = $"remember_{remember}".ToLowerInvariant();
        await factory.CreateAuthenticatedClientWithout2FaAsync(username, Password);
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        HttpResponseMessage login = await client.PostAsJsonAsync(
            Routes.Auth.Login,
            new LoginUserRequest { Username = username, Password = Password, Remember = remember },
            TestContext.Current.CancellationToken);
        using HttpRequestMessage refresh = new(HttpMethod.Post, Routes.Auth.Refresh);
        refresh.Headers.Add("Cookie", $"refreshToken={Uri.EscapeDataString(login.GetCookieValue("refreshToken"))}");
        HttpResponseMessage refreshed = await client.SendAsync(refresh, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, refreshed.StatusCode);
        foreach (HttpResponseMessage response in new[] { login, refreshed })
        {
            Assert.Equal(remember, HasExpiry(response, "accessToken"));
            Assert.Equal(remember, HasExpiry(response, "refreshToken"));
        }
    }

    // The last one: the first may delete the old cookie without the Partitioned attribute.
    private static bool HasExpiry(HttpResponseMessage response, string name) =>
        response.Headers.GetValues("Set-Cookie")
            .Last(c => c.StartsWith($"{name}=", StringComparison.Ordinal))
            .Contains("expires=", StringComparison.OrdinalIgnoreCase);
}
