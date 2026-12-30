using System.Globalization;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>AIS-033: cookie lifetimes follow Jwt:ExpirationInMinutes and Jwt:RefreshTokenExpirationDays.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class AuthCookieLifetimeTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private const string Password = "L1st@123!";

    [Fact]
    public async Task LoginCookies_FollowTheJwtSettings()
    {
        string username = $"cookie_{Guid.NewGuid():N}"[..20];
        await factory.CreateAuthenticatedClientWithout2FaAsync(username, Password);
        using WebApplicationFactory<Program> custom = factory.WithWebHostBuilder(b => b
            .UseSetting("Jwt:ExpirationInMinutes", "12")
            .UseSetting("Jwt:RefreshTokenExpirationDays", "2"));
        HttpClient client = custom.CreateClient();
        DateTimeOffset before = DateTimeOffset.UtcNow;

        HttpResponseMessage login = await client.PostAsJsonAsync(
            Routes.Auth.Login, new LoginUserRequest { Username = username, Password = Password, Remember = true }, TestContext.Current.CancellationToken);

        login.EnsureSuccessStatusCode();
        AssertExpiresIn(login, "accessToken", before, TimeSpan.FromMinutes(12));
        AssertExpiresIn(login, "refreshToken", before, TimeSpan.FromDays(2));
    }

    private static void AssertExpiresIn(HttpResponseMessage response, string name, DateTimeOffset before, TimeSpan expected)
    {
        string cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(name + "=", StringComparison.Ordinal));
        string expires = cookie.Split(';').Select(p => p.Trim())
            .Single(p => p.StartsWith("expires=", StringComparison.OrdinalIgnoreCase))["expires=".Length..];
        DateTimeOffset at = DateTimeOffset.Parse(expires, CultureInfo.InvariantCulture);
        TimeSpan lifetime = at - before;
        Assert.InRange(lifetime, expected - TimeSpan.FromMinutes(1), expected + TimeSpan.FromMinutes(1));
    }
}
