using System.Net;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Register;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>
/// AIS-002: a page on another site must not be able to make the browser send a state-changing
/// request with the user's SameSite=None cookies. These tests send what a browser would: the
/// session cookies plus the page's Origin header, and no Authorization header.
/// </summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class CsrfOriginValidationTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private const string Password = "K0st@123!";
    private const string EvilOrigin = "https://evil.example";
    private const string ClientOrigin = "http://localhost:4200"; // Cors:AllowedOrigins in appsettings.Development.json

    [Fact]
    public async Task MultipartFormPost_ShouldBeBlocked_FromForeignOrigin()
    {
        (HttpClient client, string cookies) = await SignInAsBrowserAsync();
        string name = $"Evil brand {Guid.NewGuid():N}";

        HttpResponseMessage response = await SendAsync(client, HttpMethod.Post, Routes.WarrantyBrands.Base, cookies, EvilOrigin, BrandForm(name));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.False(await BrandExistsAsync(name));
    }

    [Fact]
    public async Task MultipartFormPost_ShouldWork_FromClientOrigin()
    {
        (HttpClient client, string cookies) = await SignInAsBrowserAsync();
        string name = $"Client brand {Guid.NewGuid():N}";

        HttpResponseMessage response = await SendAsync(client, HttpMethod.Post, Routes.WarrantyBrands.Base, cookies, ClientOrigin, BrandForm(name));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.True(await BrandExistsAsync(name));
    }

    [Fact]
    public async Task JsonPost_ShouldBeBlocked_FromForeignOrigin()
    {
        (HttpClient client, string cookies) = await SignInAsBrowserAsync();

        HttpResponseMessage response = await SendAsync(client, HttpMethod.Post, Routes.Warehouses.Base, cookies, EvilOrigin,
            JsonContent.Create(new { name = "WHX", fullName = "x", description = "x", orderPosition = 1, exciseNumber = "BGNCA00009998", activeFrom = "2024-01-01", activeTo = "2099-12-31" }));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task OtherUnsafeMethods_ShouldBeBlocked_FromForeignOrigin(string method)
    {
        (HttpClient client, string cookies) = await SignInAsBrowserAsync();
        string url = method == "PATCH"
            ? $"{Routes.ExciseNoms.ApCodes.Base}/ap_missing/toggle-status"
            : $"{Routes.Warehouses.Base}/wh_missing";

        HttpResponseMessage response = await SendAsync(client, new HttpMethod(method), url, cookies, EvilOrigin,
            method == "PUT" ? JsonContent.Create(new { name = "x" }) : null);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("null")]
    [InlineData("https://localhost:4200.evil.example")]
    [InlineData("http://localhost:4201")]
    public async Task UnsafeRequest_ShouldBeBlocked_FromOpaqueOrLookAlikeOrigin(string origin)
    {
        (HttpClient client, string cookies) = await SignInAsBrowserAsync();

        HttpResponseMessage response = await SendAsync(client, HttpMethod.Post, Routes.WarrantyBrands.Base, cookies, origin, BrandForm($"x {Guid.NewGuid():N}"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Login_ShouldBeBlocked_FromForeignOrigin_AndSetNoCookies()
    {
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        string username = await RegisterAsync(client);

        HttpResponseMessage response = await SendAsync(client, HttpMethod.Post, Routes.Auth.Login, cookies: null, EvilOrigin,
            JsonContent.Create(new LoginUserRequest { Username = username, Password = Password }));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task Logout_ShouldBeBlocked_FromForeignOrigin_AndKeepTheSession()
    {
        (HttpClient client, string cookies) = await SignInAsBrowserAsync();

        HttpResponseMessage logout = await SendAsync(client, HttpMethod.Post, Routes.Auth.Logout, cookies, EvilOrigin);
        HttpResponseMessage refresh = await SendAsync(client, HttpMethod.Post, Routes.Auth.Refresh, cookies, ClientOrigin);

        Assert.Equal(HttpStatusCode.Forbidden, logout.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, refresh.StatusCode);
    }

    [Fact]
    public async Task Refresh_ShouldBeBlocked_FromForeignOrigin()
    {
        (HttpClient client, string cookies) = await SignInAsBrowserAsync();

        HttpResponseMessage response = await SendAsync(client, HttpMethod.Post, Routes.Auth.Refresh, cookies, EvilOrigin);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.False(response.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task Get_ShouldNotBeBlocked_ByOrigin()
    {
        (HttpClient client, string cookies) = await SignInAsBrowserAsync();

        HttpResponseMessage response = await SendAsync(client, HttpMethod.Get, Routes.WarrantyBrands.Base, cookies, EvilOrigin);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task UnsafeRequest_ShouldWork_WithoutOriginHeader()
    {
        // Non-browser clients (tools, tests, a mobile app) send no Origin; a cross-site page cannot.
        (HttpClient client, string cookies) = await SignInAsBrowserAsync();

        HttpResponseMessage response = await SendAsync(client, HttpMethod.Post, Routes.WarrantyBrands.Base, cookies, origin: null, BrandForm($"No origin {Guid.NewGuid():N}"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task UnsafeRequest_ShouldWork_FromTheApisOwnOrigin()
    {
        (HttpClient client, string cookies) = await SignInAsBrowserAsync();
        string apiOrigin = client.BaseAddress!.GetLeftPart(UriPartial.Authority);

        HttpResponseMessage response = await SendAsync(client, HttpMethod.Post, Routes.WarrantyBrands.Base, cookies, apiOrigin, BrandForm($"Same origin {Guid.NewGuid():N}"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task BlockedRequest_ShouldReturnProblemDetails()
    {
        (HttpClient client, string cookies) = await SignInAsBrowserAsync();

        HttpResponseMessage response = await SendAsync(client, HttpMethod.Post, Routes.WarrantyBrands.Base, cookies, EvilOrigin, BrandForm("x"));

        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("origin is not allowed", await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
    }

    private static MultipartFormDataContent BrandForm(string name) => new() { { new StringContent(name), "Name" } };

    private async Task<string> RegisterAsync(HttpClient client)
    {
        string username = $"csrf_{Guid.NewGuid():N}"[..20];
        HttpResponseMessage register = await client.PostAsJsonAsync(Routes.Auth.Register, new RegisterUserRequest
        {
            Username = username,
            Email = $"{username}@example.com",
            FirstName = "Csrf",
            LastName = "User",
            Password = Password,
            ConfirmPassword = Password,
            Enable2Fa = false
        }, TestContext.Current.CancellationToken);
        register.EnsureSuccessStatusCode();
        return username;
    }

    /// <summary>Signs in like the client does and returns the cookies a browser would send back.</summary>
    private async Task<(HttpClient Client, string Cookies)> SignInAsBrowserAsync()
    {
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        string username = await RegisterAsync(client);

        HttpResponseMessage login = await SendAsync(client, HttpMethod.Post, Routes.Auth.Login, cookies: null, ClientOrigin,
            JsonContent.Create(new LoginUserRequest { Username = username, Password = Password }));
        login.EnsureSuccessStatusCode();
        return (client, login.ToCookieHeader());
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client, HttpMethod method, string url, string? cookies, string? origin, HttpContent? content = null)
    {
        using HttpRequestMessage request = new(method, url) { Content = content };
        if (cookies is not null)
        {
            request.Headers.Add("Cookie", cookies);
        }

        if (origin is not null)
        {
            request.Headers.TryAddWithoutValidation("Origin", origin);
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private async Task<bool> BrandExistsAsync(string name)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await dbContext.WarrantyBrands.AnyAsync(b => b.Name == name, TestContext.Current.CancellationToken);
    }
}
