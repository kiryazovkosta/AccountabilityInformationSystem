using AccountabilityInformationSystem.Api.Shared.Constants;
using AccountabilityInformationSystem.Api.Shared.Services.DataProtecting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;

namespace AccountabilityInformationSystem.IntegrationTests.Infrastructure;

/// <summary>
/// Starts the API with an old file-system key ring that already encrypted a 2FA secret, as on App Service
/// before AIS-007, to prove the key is copied into the database and the secret can still be read.
/// </summary>
public sealed class AisLegacyKeysWebApplicationFactory : AisAuthWebApplicationFactory
{
    public const string Secret = "JBSWY3DPEHPK3PXP";

    public AisLegacyKeysWebApplicationFactory()
    {
        LegacyDirectory = Directory.CreateTempSubdirectory("ais-legacy-keys-");
        IDataProtectionProvider legacyProvider = DataProtectionProvider.Create(
            LegacyDirectory,
            builder => builder.SetApplicationName(ApplicationConstants.ApplicationName));
        ProtectedSecret = legacyProvider.CreateProtector("TwoFactorSecret").Protect(Secret);
        LegacyKeyIds = [.. LegacyDirectory.GetFiles("key-*.xml").Select(file => file.Name["key-".Length..^".xml".Length])];
    }

    public DirectoryInfo LegacyDirectory { get; }

    public string ProtectedSecret { get; }

    public IReadOnlyList<string> LegacyKeyIds { get; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting(DataProtectionKeyStore.LegacyDirectorySetting, LegacyDirectory.FullName);
    }
}

[CollectionDefinition(Name)]
public sealed class AisLegacyKeysIntegrationTestCollection : ICollectionFixture<AisLegacyKeysWebApplicationFactory>
{
    public const string Name = "AIS Legacy Data Protection Keys Integration Tests";
}
