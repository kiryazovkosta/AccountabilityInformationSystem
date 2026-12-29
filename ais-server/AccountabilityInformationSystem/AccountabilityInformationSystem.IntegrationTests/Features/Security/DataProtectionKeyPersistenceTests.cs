using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Shared.Constants;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

// AIS-007: the key ring that encrypts authenticator secrets is stored in the database, so a new instance,
// slot or container can still read the secrets.
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class DataProtectionKeyPersistenceTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    [Fact]
    public async Task KeyRing_ShouldBeStoredInTheDatabase()
    {
        // Arrange
        _ = factory.CreateClient();
        using IServiceScope scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>().CreateProtector("probe").Protect("x");
        ApplicationIdentityDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>();

        // Act
        List<string?> xml = await db.DataProtectionKeys.Select(key => key.Xml).ToListAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.NotEmpty(xml);
        Assert.All(xml, element => Assert.StartsWith("<key ", element, StringComparison.Ordinal));
    }

    [Fact]
    public async Task AuthenticatorSecret_ShouldBeReadable_ByAFreshInstanceThatOnlySharesTheDatabase()
    {
        // Arrange: store an authenticator key through the app (EncryptedUserStore encrypts it).
        await factory.CreateAuthenticatedClientWithout2FaAsync("dpkeys_user");
        string expected;
        string connectionString;
        string encrypted;
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            UserManager<IdentityUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            IdentityUser user = (await userManager.FindByNameAsync("dpkeys_user"))!;
            await userManager.ResetAuthenticatorKeyAsync(user);
            expected = (await userManager.GetAuthenticatorKeyAsync(user))!;
            ApplicationIdentityDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>();
            connectionString = db.Database.GetConnectionString()!;
            encrypted = await db.UserTokens
                .Where(token => token.UserId == user.Id && token.Name == ApplicationConstants.AuthenticatorTokenKey)
                .Select(token => token.Value!)
                .SingleAsync(TestContext.Current.CancellationToken);
        }

        // Act: a separate service provider, as a new App Service instance would have, with no shared files.
        ServiceCollection services = new();
        services.AddLogging();
        services.AddDbContext<ApplicationIdentityDbContext>(options => options.UseSqlServer(connectionString));
        services.AddDataProtection()
            .SetApplicationName(ApplicationConstants.ApplicationName)
            .PersistKeysToDbContext<ApplicationIdentityDbContext>();
        await using ServiceProvider freshInstance = services.BuildServiceProvider();
        string decrypted = freshInstance.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("TwoFactorSecret")
            .Unprotect(encrypted);

        // Assert
        Assert.NotEqual(expected, encrypted);
        Assert.Equal(expected, decrypted);
    }
}

// The legacy-folder import, on its own app instance and database.
[Collection(AisLegacyKeysIntegrationTestCollection.Name)]
public sealed class LegacyDataProtectionKeyImportTests(AisLegacyKeysWebApplicationFactory factory)
{
    [Fact]
    public void SecretEncryptedWithTheOldFolderKeys_ShouldStillDecrypt()
    {
        // Arrange
        _ = factory.CreateClient();
        IDataProtector protector = factory.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("TwoFactorSecret");

        // Act
        string secret = protector.Unprotect(factory.ProtectedSecret);

        // Assert
        Assert.Equal(AisLegacyKeysWebApplicationFactory.Secret, secret);
    }

    [Fact]
    public async Task OldFolderKeys_ShouldBeCopiedIntoTheDatabase()
    {
        // Arrange
        _ = factory.CreateClient();
        factory.Services.GetRequiredService<IDataProtectionProvider>().CreateProtector("probe").Protect("x");
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationIdentityDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>();

        // Act
        List<string?> names = await db.DataProtectionKeys.Select(key => key.FriendlyName).ToListAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.NotEmpty(factory.LegacyKeyIds);
        Assert.All(factory.LegacyKeyIds, id => Assert.Contains($"key-{id}", names));
    }
}
