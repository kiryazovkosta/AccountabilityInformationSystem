using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>AIS-064: Safari only stores the API's cookies when they are Partitioned, SameSite=None and Secure.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class PartitionedCookieTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private const string Password = "P4rt@123!";
    private static readonly string[] AuthCookies = ["accessToken", "refreshToken", "XSRF-TOKEN", ".AspNetCore.Antiforgery.AIS"];

    [Fact]
    public async Task Login_SetsOnlyPartitionedCookies()
    {
        HttpResponseMessage login = await LoginAsync(CreateClient());

        foreach (string name in AuthCookies)
        {
            AssertPartitioned(Assert.Single(CookiesNamed(login, name)));
        }
    }

    [Fact]
    public async Task Refresh_RemovesTheOldCookieBeforeSettingThePartitionedOne()
    {
        HttpClient client = CreateClient();
        string cookies = (await LoginAsync(client)).ToCookieHeader();

        HttpResponseMessage refresh = await PostAsync(client, Routes.Auth.Refresh, cookies);

        refresh.EnsureSuccessStatusCode();
        foreach (string name in new[] { "accessToken", "refreshToken", "XSRF-TOKEN" })
        {
            string[] set = CookiesNamed(refresh, name);
            Assert.Equal(2, set.Length);
            Assert.StartsWith($"{name}=;", set[0], StringComparison.Ordinal);
            Assert.DoesNotContain("partitioned", set[0], StringComparison.OrdinalIgnoreCase);
            Assert.False(set[1].StartsWith($"{name}=;", StringComparison.Ordinal));
            AssertPartitioned(set[1]);
        }
    }

    [Fact]
    public async Task Logout_ClearsBothTheOldAndThePartitionedCookies()
    {
        HttpClient client = CreateClient();
        string cookies = (await LoginAsync(client)).ToCookieHeader();

        HttpResponseMessage logout = await PostAsync(client, Routes.Auth.Logout, cookies);

        logout.EnsureSuccessStatusCode();
        foreach (string name in AuthCookies)
        {
            string[] set = CookiesNamed(logout, name);
            Assert.Equal(2, set.Length);
            Assert.True(logout.IsCookieCleared(name));
            Assert.DoesNotContain("partitioned", set[0], StringComparison.OrdinalIgnoreCase);
            AssertPartitioned(set[1]);
        }
    }

    private HttpClient CreateClient()
        => factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false, BaseAddress = new Uri("https://localhost") });

    private async Task<HttpResponseMessage> LoginAsync(HttpClient client)
    {
        string username = $"part_{Guid.NewGuid():N}"[..20];
        await factory.CreateAuthenticatedClientWithout2FaAsync(username, Password);
        HttpResponseMessage login = await client.PostAsJsonAsync(
            Routes.Auth.Login, new LoginUserRequest { Username = username, Password = Password }, TestContext.Current.CancellationToken);
        login.EnsureSuccessStatusCode();
        return login;
    }

    private static async Task<HttpResponseMessage> PostAsync(HttpClient client, string route, string cookies)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, route);
        request.Headers.Add("Cookie", cookies);
        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static string[] CookiesNamed(HttpResponseMessage response, string name)
        => response.Headers.GetValues("Set-Cookie").Where(c => c.StartsWith($"{name}=", StringComparison.Ordinal)).ToArray();

    private static void AssertPartitioned(string cookie)
    {
        string[] attributes = cookie.Split(';').Skip(1).Select(a => a.Trim().ToUpperInvariant()).ToArray();
        Assert.Contains("PARTITIONED", attributes);
        Assert.Contains("SECURE", attributes);
        Assert.Contains("SAMESITE=NONE", attributes);
    }
}
