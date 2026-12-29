using System.Text;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Settings;
using AccountabilityInformationSystem.Api.Shared.Services.Tokenizing;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace AccountabilityInformationSystem.UnitTests.Services;

/// <summary>AIS-039: only tokens signed the way TokenProvider signs them are accepted.</summary>
public class AccessTokenValidationTests
{
    private static readonly JwtAuthOptions Options = OptionsWithKey(new string('k', 64));

    [Fact]
    public async Task AcceptsATokenFromTokenProvider()
    {
        string token = new TokenProvider(Microsoft.Extensions.Options.Options.Create(Options), TimeProvider.System)
            .Create(new AccessTokenRequest("u1", "kosta", ["Admin"])).AccessToken;

        TokenValidationResult result = await ValidateAsync(token);

        Assert.True(result.IsValid, result.Exception?.Message);
        Assert.Equal("kosta", result.ClaimsIdentity.Name);
        Assert.True(result.ClaimsIdentity.HasClaim(System.Security.Claims.ClaimTypes.Role, "Admin"));
    }

    [Theory]
    [InlineData(SecurityAlgorithms.HmacSha512, true)]
    [InlineData(SecurityAlgorithms.HmacSha384, false)]
    [InlineData(SecurityAlgorithms.HmacSha256, false)]
    public async Task AcceptsOnlyThePinnedAlgorithm_EvenWithTheRightKey(string algorithm, bool accepted)
    {
        TokenValidationResult result = await ValidateAsync(CreateToken(algorithm, Options.Key));

        Assert.Equal(accepted, result.IsValid);
    }

    [Fact]
    public async Task RefusesAnUnsignedToken() =>
        Assert.False((await ValidateAsync(CreateToken(algorithm: null, Options.Key))).IsValid);

    [Fact]
    public async Task RefusesATokenSignedWithAnotherKey() =>
        Assert.False((await ValidateAsync(CreateToken(SecurityAlgorithms.HmacSha512, new string('x', 64)))).IsValid);

    [Fact]
    public async Task RefusesAnExpiredToken() =>
        Assert.False((await ValidateAsync(CreateToken(SecurityAlgorithms.HmacSha512, Options.Key, DateTime.UtcNow.AddHours(-1)))).IsValid);

    private static Task<TokenValidationResult> ValidateAsync(string token) =>
        new JsonWebTokenHandler().ValidateTokenAsync(token, AccessTokenValidation.CreateParameters(Options));

    private static string CreateToken(string? algorithm, string key, DateTime? expires = null)
    {
        DateTime end = expires ?? DateTime.UtcNow.AddMinutes(5);
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Options.Issuer,
            Audience = Options.Audience,
            NotBefore = end.AddMinutes(-10),
            IssuedAt = end.AddMinutes(-10),
            Expires = end,
            Claims = new Dictionary<string, object> { [JwtRegisteredClaimNames.Sub] = "u1" },
            SigningCredentials = algorithm is null
                ? null
                : new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), algorithm)
        });
    }

    private static JwtAuthOptions OptionsWithKey(string key) => new()
    {
        Issuer = "issuer",
        Audience = "audience",
        Key = key,
        ExpirationInMinutes = 5
    };
}
