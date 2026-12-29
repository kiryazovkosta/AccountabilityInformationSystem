using AccountabilityInformationSystem.Api.Middleware;

namespace AccountabilityInformationSystem.UnitTests.Middleware;

public sealed class CsrfOriginPolicyTests
{
    private const string ApiOrigin = "https://ais-api.example.net";
    private static readonly HashSet<string> Allowed = CsrfOriginPolicy.NormalizeAll(["https://ais-client.example.net", "http://localhost:4200"]);

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public void IsAllowed_ShouldReject_UnsafeRequestFromForeignOrigin(string method)
    {
        Assert.False(CsrfOriginPolicy.IsAllowed(method, "https://evil.example", ApiOrigin, Allowed));
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public void IsAllowed_ShouldAccept_UnsafeRequestFromClientOrigin(string method)
    {
        Assert.True(CsrfOriginPolicy.IsAllowed(method, "https://ais-client.example.net", ApiOrigin, Allowed));
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("HEAD")]
    [InlineData("OPTIONS")]
    public void IsAllowed_ShouldAccept_SafeMethodsFromAnyOrigin(string method)
    {
        Assert.True(CsrfOriginPolicy.IsAllowed(method, "https://evil.example", ApiOrigin, Allowed));
    }

    [Fact]
    public void IsAllowed_ShouldAccept_RequestWithoutOriginHeader()
    {
        Assert.True(CsrfOriginPolicy.IsAllowed("POST", null, ApiOrigin, Allowed));
    }

    [Fact]
    public void IsAllowed_ShouldAccept_TheApisOwnOrigin()
    {
        Assert.True(CsrfOriginPolicy.IsAllowed("POST", ApiOrigin, ApiOrigin, Allowed));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not a url")]
    [InlineData("file://")]
    [InlineData("ftp://ais-client.example.net")]
    [InlineData("https://ais-client.example.net, https://evil.example")]
    [InlineData("https://ais-client.example.net/path")]
    [InlineData("https://user@ais-client.example.net")]
    public void IsAllowed_ShouldReject_MalformedOrOpaqueOrigins(string origin)
    {
        Assert.False(CsrfOriginPolicy.IsAllowed("POST", origin, ApiOrigin, Allowed));
    }

    [Theory]
    [InlineData("https://ais-client.example.net.evil.example")]
    [InlineData("https://evil-ais-client.example.net")]
    [InlineData("http://ais-client.example.net")]
    [InlineData("https://ais-client.example.net:8443")]
    [InlineData("http://localhost:4201")]
    [InlineData("https://localhost:4200")]
    public void IsAllowed_ShouldReject_LookAlikeOrigins(string origin)
    {
        Assert.False(CsrfOriginPolicy.IsAllowed("POST", origin, ApiOrigin, Allowed));
    }

    [Theory]
    [InlineData("HTTPS://AIS-CLIENT.EXAMPLE.NET")]
    [InlineData("https://ais-client.example.net/")]
    [InlineData("https://ais-client.example.net:443")]
    public void IsAllowed_ShouldAccept_EquivalentSpellingsOfAnAllowedOrigin(string origin)
    {
        Assert.True(CsrfOriginPolicy.IsAllowed("POST", origin, ApiOrigin, Allowed));
    }

    [Fact]
    public void IsAllowed_ShouldRejectEveryOrigin_WhenNoOriginsAreConfigured()
    {
        Assert.False(CsrfOriginPolicy.IsAllowed("POST", "https://ais-client.example.net", ApiOrigin, CsrfOriginPolicy.NormalizeAll(null)));
    }

    [Theory]
    [InlineData("https://Example.COM", "https://example.com")]
    [InlineData("https://example.com:443/", "https://example.com")]
    [InlineData("http://localhost:4200", "http://localhost:4200")]
    [InlineData("http://example.com:80", "http://example.com")]
    public void Normalize_ShouldProduceSchemeHostAndNonDefaultPort(string input, string expected)
    {
        Assert.Equal(expected, CsrfOriginPolicy.Normalize(input));
    }

    [Fact]
    public void NormalizeAll_ShouldDropInvalidEntries()
    {
        HashSet<string> result = CsrfOriginPolicy.NormalizeAll(["https://ok.example", "null", "", "javascript:alert(1)"]);

        Assert.Equal(["https://ok.example"], result);
    }
}
