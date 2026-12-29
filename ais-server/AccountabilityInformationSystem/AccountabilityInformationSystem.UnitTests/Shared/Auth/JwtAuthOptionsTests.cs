using System.ComponentModel.DataAnnotations;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Shared;
using AccountabilityInformationSystem.Api.Settings;
using AccountabilityInformationSystem.Api.Shared.Services.Tokenizing;
using Microsoft.Extensions.Options;

namespace AccountabilityInformationSystem.UnitTests.Shared.Auth;

/// <summary>AIS-048: the Jwt settings are checked before the app starts.</summary>
public class JwtAuthOptionsTests
{
    [Fact]
    public void GoodSettings_AreAccepted() => Assert.Empty(Validate(Options()));

    /// <summary>An environment that never set the lifetimes must still start.</summary>
    [Fact]
    public void Lifetimes_HaveDefaults()
    {
        JwtAuthOptions options = new() { Issuer = "i", Audience = "a", Key = new string('k', 64) };

        Assert.Empty(Validate(options));
        Assert.Equal((30, 7), (options.ExpirationInMinutes, options.RefreshTokenExpirationDays));
    }

    [Theory]
    [InlineData("", "a", 64, 30, 7, "Jwt:Issuer is missing.")]
    [InlineData("i", "", 64, 30, 7, "Jwt:Audience is missing.")]
    [InlineData("i", "a", 0, 30, 7, "Jwt:Key is missing.")]
    [InlineData("i", "a", 63, 30, 7, "Jwt:Key must be at least 64 bytes.")]
    [InlineData("i", "a", 64, 0, 7, "Jwt:ExpirationInMinutes must be at least 1.")]
    [InlineData("i", "a", 64, 30, 0, "Jwt:RefreshTokenExpirationDays must be at least 1.")]
    public void AWrongSetting_IsNamed(string issuer, string audience, int keyLength, int minutes, int days, string message) =>
        Assert.Equal(message, Assert.Single(Validate(Options(issuer, audience, keyLength, minutes, days))).ErrorMessage);

    /// <summary>
    /// The minimum is the token library's own, so a deployment where login works today cannot fail the new check.
    /// </summary>
    [Theory]
    [InlineData(JwtAuthOptions.MinKeyBytes, true)]
    [InlineData(JwtAuthOptions.MinKeyBytes - 1, false)]
    public void MinimumKeyLength_IsWhatSigningNeeds(int keyLength, bool canSign)
    {
        TokenProvider provider = new(Microsoft.Extensions.Options.Options.Create(Options(keyLength: keyLength)), TimeProvider.System);

        Exception? error = Record.Exception(() => provider.Create(new AccessTokenRequest("u1", "kosta", [])));

        Assert.Equal(canSign, error is null);
    }

    private static List<ValidationResult> Validate(JwtAuthOptions options)
    {
        List<ValidationResult> results = [];
        Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);
        return results;
    }

    private static JwtAuthOptions Options(
        string issuer = "i", string audience = "a", int keyLength = 64, int minutes = 30, int days = 7) => new()
        {
            Issuer = issuer,
            Audience = audience,
            Key = new string('k', keyLength),
            ExpirationInMinutes = minutes,
            RefreshTokenExpirationDays = days
        };
}
