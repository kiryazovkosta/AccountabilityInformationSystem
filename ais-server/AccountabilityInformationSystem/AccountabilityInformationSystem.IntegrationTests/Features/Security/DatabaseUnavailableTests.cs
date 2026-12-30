using System.Net.Http.Json;
using System.Net;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Mvc;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>A sleeping or unreachable database gives 503, so the client can wait instead of signing the user out.</summary>
public sealed class DatabaseUnavailableTests
{
    private const string ClientOrigin = "http://localhost:4200"; // Cors:AllowedOrigins in appsettings.Development.json

    [Fact]
    public async Task Refresh_ShouldReturn503WithRetryAfter_WhenDatabaseCannotBeReached()
    {
        await using NoDatabaseFactory factory = new();
        using HttpRequestMessage request = new(HttpMethod.Post, Routes.Auth.Refresh);
        request.Headers.Add("Cookie", "refreshToken=some-token");

        await AssertUnavailableAsync(factory, request);
    }

    [Fact]
    public async Task Me_ShouldReturn401_ForAVisitor_AlthoughTheApiStartedWithoutADatabase()
    {
        await using NoDatabaseFactory factory = new();

        HttpResponseMessage response = await factory.CreateClient().GetAsync(
            "api/identity/users/me", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Login_ShouldReturn503WithRetryAfter_WhenDatabaseCannotBeReached()
    {
        await using NoDatabaseFactory factory = new();
        using HttpRequestMessage request = new(HttpMethod.Post, Routes.Auth.Login)
        {
            Content = JsonContent.Create(new LoginUserRequest { Username = "somebody", Password = "S0me@123!" })
        };

        await AssertUnavailableAsync(factory, request);
    }

    private static async Task AssertUnavailableAsync(NoDatabaseFactory factory, HttpRequestMessage request)
    {
        request.Headers.Add("Origin", ClientOrigin);
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

        HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(TimeSpan.FromSeconds(10), response.Headers.RetryAfter?.Delta);
        // Without the CORS header the browser hides the status from the client.
        Assert.Equal(ClientOrigin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.False(response.Headers.Contains("Set-Cookie"));
        ProblemDetails? problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(TestContext.Current.CancellationToken);
        Assert.Equal("The server is starting. Please try again in a minute.", problem?.Detail);
    }

    private sealed class NoDatabaseFactory : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing"); // Development would run the migrations at start
            builder.UseSetting("ConnectionStrings:AccountabilityInformationSystemDb",
                "Server=127.0.0.1,1;Database=none;User Id=x;Password=x;Encrypt=False;Connect Timeout=2");
            builder.UseSetting("Aspire:Microsoft:EntityFrameworkCore:SqlServer:DisableRetry", "true");
            builder.UseSetting("Seeding:StartupWaitSeconds", "1");
            builder.UseSetting("Cors:AllowedOrigins:0", ClientOrigin);
        }
    }
}
