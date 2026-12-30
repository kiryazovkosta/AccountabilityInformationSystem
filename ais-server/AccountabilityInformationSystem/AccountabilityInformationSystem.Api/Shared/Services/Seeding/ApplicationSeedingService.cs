using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Middleware;
using AccountabilityInformationSystem.Api.Settings;
using AccountabilityInformationSystem.Api.Shared.Constants;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;

namespace AccountabilityInformationSystem.Api.Shared.Services.Seeding;

public sealed partial class ApplicationSeedingService(
    IServiceProvider serviceProvider,
    IOptions<SeedingOptions> options,
    ILogger<ApplicationSeedingService> logger) : IHostedService, IDisposable
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);
    private readonly SeedingOptions _options = options.Value;
    private readonly CancellationTokenSource _stopping = new();
    private Task _seeding = Task.CompletedTask;
    private bool _disposed;

    /// <summary>
    /// Waits a short time for the seeding, so a normal start behaves as before and a real error still stops it. When the
    /// database is paused (free Azure SQL offer) the API starts anyway and can answer 503 instead of not answering at all.
    /// </summary>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _seeding = SeedWhenDatabaseIsAvailableAsync(_stopping.Token);
        Task wait = Task.Delay(TimeSpan.FromSeconds(_options.StartupWaitSeconds), cancellationToken);
        if (await Task.WhenAny(_seeding, wait) == _seeding)
        {
            await _seeding;
            return;
        }

        cancellationToken.ThrowIfCancellationRequested();
        LogSeedingContinues(logger);
        _ = _seeding.ContinueWith(
            task => LogSeedingFailed(logger, task.Exception!),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted,
            TaskScheduler.Default);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_disposed)
        {
            return; // the test host disposes the services before it stops them
        }

        await _stopping.CancelAsync();
        await Task.WhenAny(_seeding, Task.Delay(Timeout.Infinite, cancellationToken));
    }

    public void Dispose()
    {
        if (!_disposed)
        {
            _disposed = true;
            _stopping.Cancel();
            _stopping.Dispose();
        }
    }

    private async Task SeedWhenDatabaseIsAvailableAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            try
            {
                await SeedAsync(cancellationToken);
                return;
            }
            catch (Exception exception) when (exception is RetryLimitExceededException
                || DatabaseUnavailableExceptionHandler.IsDatabaseUnavailable(exception))
            {
                LogDatabaseUnavailable(logger, exception.Message);
                await Task.Delay(RetryDelay, cancellationToken);
            }
        }
    }

    private async Task SeedAsync(CancellationToken cancellationToken)
    {
        using IServiceScope scope = serviceProvider.CreateScope();
        RoleManager<IdentityRole> roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();

        string[] roles = [Role.Admin, Role.FlowUser, Role.Member];
        foreach (string role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        UserManager<IdentityUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        if (string.IsNullOrEmpty(_options.AdminEmail) || string.IsNullOrEmpty(_options.AdminPassword))
        {
            // AIS-051: without an administrator nobody can manage the app, so say how to get one.
            if ((await userManager.GetUsersInRoleAsync(Role.Admin)).Count == 0)
            {
                LogNoAdministrator(logger);
            }

            return;
        }

        ApplicationIdentityDbContext identityDbContext = scope.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>();
        DbContextOptions<ApplicationDbContext> appDbOptions = scope.ServiceProvider.GetRequiredService<DbContextOptions<ApplicationDbContext>>();

        await identityDbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            if (await userManager.FindByEmailAsync(_options.AdminEmail) is not null)
            {
                return;
            }

            await using IDbContextTransaction tx = await identityDbContext.Database.BeginTransactionAsync(cancellationToken);
            await using ApplicationDbContext appDb = await SharedTransaction.CreateApplicationDbContextAsync(
                appDbOptions, identityDbContext, tx, cancellationToken);

            IdentityUser identityUser = new()
            {
                UserName = _options.AdminUsername,
                Email = _options.AdminEmail,
                EmailConfirmed = true,
            };

            IdentityResult result = await userManager.CreateAsync(identityUser, _options.AdminPassword);
            if (!result.Succeeded)
            {
                throw new InvalidOperationException(
                    $"Admin seeding failed: {string.Join(", ", result.Errors.Select(e => e.Description))}");
            }

            await userManager.AddToRoleAsync(identityUser, Role.Admin);

            appDb.Users.Add(new User
            {
                Id = $"u_{Guid.CreateVersion7()}",
                IdentityId = identityUser.Id,
                Username = _options.AdminUsername,
                Email = _options.AdminEmail,
                FirstName = _options.AdminFirstName,
                LastName = _options.AdminLastName,
                CreatedAt = DateTime.UtcNow,
                CreatedBy = EntitiesConstants.DefaultSystemUser,
            });
            await appDb.SaveChangesAsync(cancellationToken);

            await tx.CommitAsync(cancellationToken);
        });
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "There is no administrator, and none was created because Seeding:AdminEmail or Seeding:AdminPassword is empty. " +
            "Set both (user secrets locally, App Service settings in Azure) and restart.")]
    private static partial void LogNoAdministrator(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The database is not available yet; the seeding tries again. {Reason}")]
    private static partial void LogDatabaseUnavailable(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "The seeding is not finished; the API starts and the seeding goes on in the background.")]
    private static partial void LogSeedingContinues(ILogger logger);

    [LoggerMessage(Level = LogLevel.Error, Message = "The seeding in the background failed. Restart the API after fixing the cause.")]
    private static partial void LogSeedingFailed(ILogger logger, Exception exception);
}
