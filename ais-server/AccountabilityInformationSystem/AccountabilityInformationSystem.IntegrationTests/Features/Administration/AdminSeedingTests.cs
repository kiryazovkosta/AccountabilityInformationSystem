using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Settings;
using AccountabilityInformationSystem.Api.Shared.Services.Seeding;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Administration;

/// <summary>AIS-051: a missing administrator is logged instead of silently ignored.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class AdminSeedingTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private const string Password = "S33d@123!";

    [Fact]
    public async Task WarnsOnlyWhileThereIsNoAdministrator()
    {
        List<IdentityUser> removed = await RemoveAdministratorsAsync();
        try
        {
            Assert.Contains("There is no administrator", Assert.Single(await SeedAsync(new SeedingOptions { AdminEmail = "seed@example.com" })), StringComparison.Ordinal);

            string name = $"seed_{Guid.NewGuid():N}"[..20];
            Assert.Empty(await SeedAsync(new SeedingOptions
            {
                AdminEmail = $"{name}@example.com",
                AdminUsername = name,
                AdminFirstName = "Seeded",
                AdminLastName = "Admin",
                AdminPassword = Password
            }));
            using (IServiceScope scope = factory.Services.CreateScope())
            {
                UserManager<IdentityUser> users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
                Assert.Equal(name, Assert.Single(await users.GetUsersInRoleAsync(Role.Admin)).UserName);
            }

            Assert.Empty(await SeedAsync(new SeedingOptions())); // an administrator exists, so no warning
        }
        finally
        {
            await RestoreAdministratorsAsync(removed);
        }
    }

    private async Task<List<string>> SeedAsync(SeedingOptions options)
    {
        WarningLog log = new();
        ApplicationSeedingService service = new(factory.Services, Options.Create(options), log);
        await service.StartAsync(TestContext.Current.CancellationToken);
        return log.Warnings;
    }

    private async Task<List<IdentityUser>> RemoveAdministratorsAsync()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        UserManager<IdentityUser> users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        List<IdentityUser> admins = [.. await users.GetUsersInRoleAsync(Role.Admin)];
        foreach (IdentityUser admin in admins)
        {
            await users.RemoveFromRoleAsync(admin, Role.Admin);
        }

        return admins;
    }

    private async Task RestoreAdministratorsAsync(List<IdentityUser> admins)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        UserManager<IdentityUser> users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        foreach (IdentityUser admin in admins)
        {
            await users.AddToRoleAsync((await users.FindByIdAsync(admin.Id))!, Role.Admin);
        }
    }

    private sealed class WarningLog : ILogger<ApplicationSeedingService>
    {
        public List<string> Warnings { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel >= LogLevel.Warning)
            {
                Warnings.Add(formatter(state, exception));
            }
        }
    }
}
