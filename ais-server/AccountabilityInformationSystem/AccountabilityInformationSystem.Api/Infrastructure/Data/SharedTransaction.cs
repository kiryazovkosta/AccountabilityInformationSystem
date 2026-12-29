using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace AccountabilityInformationSystem.Api.Infrastructure.Data;

/// <summary>
/// Lets <see cref="ApplicationDbContext"/> work inside a transaction that
/// <see cref="ApplicationIdentityDbContext"/> started.
/// </summary>
internal static class SharedTransaction
{
    /// <summary>
    /// Creates an <see cref="ApplicationDbContext"/> on the connection and transaction of
    /// <paramref name="identityDbContext"/>. It is a new context, never the injected one: that one comes from a
    /// pool and would go back still holding this connection, so later requests would share it (AIS-062).
    /// Dispose it before the transaction. The connection stays owned by the identity context.
    /// </summary>
    public static async Task<ApplicationDbContext> CreateApplicationDbContextAsync(
        DbContextOptions<ApplicationDbContext> options,
        ApplicationIdentityDbContext identityDbContext,
        IDbContextTransaction transaction,
        CancellationToken cancellationToken)
    {
        DbContextOptions<ApplicationDbContext> sharedOptions = new DbContextOptionsBuilder<ApplicationDbContext>(options)
            .UseSqlServer(identityDbContext.Database.GetDbConnection())
            .Options;

        ApplicationDbContext context = new(sharedOptions);
        try
        {
            await context.Database.UseTransactionAsync(transaction.GetDbTransaction(), cancellationToken);
            return context;
        }
        catch
        {
            await context.DisposeAsync();
            throw;
        }
    }
}
