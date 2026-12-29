using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Options;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>AIS-048: the API does not start with a weak or missing signing key.</summary>
[Collection(AisAuthIntegrationTestCollection.Name)]
public sealed class JwtSettingsStartupTests(AisAuthWebApplicationFactory factory)
{
    [Theory]
    [InlineData("too-short-secret", "Jwt:Key must be at least 64 bytes.")]
    [InlineData("", "Jwt:Key is missing.")]
    public void Start_FailsAndNamesTheSetting_WithoutShowingTheKey(string key, string message)
    {
        using WebApplicationFactory<Program> app = factory.WithWebHostBuilder(builder => builder.UseSetting("Jwt:Key", key));

        OptionsValidationException error = Assert.Throws<OptionsValidationException>(() => app.CreateClient());

        Assert.Contains(message, error.Message, StringComparison.Ordinal);
        if (key.Length > 0)
        {
            Assert.DoesNotContain(key, error.Message, StringComparison.Ordinal);
        }
    }
}
