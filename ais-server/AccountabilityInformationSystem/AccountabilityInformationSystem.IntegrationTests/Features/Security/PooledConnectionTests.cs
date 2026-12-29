using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>
/// AIS-062: registration writes to both contexts in one transaction. It must not leave a pooled
/// context on another context's connection, or two later requests use the same connection.
/// </summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class PooledConnectionTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    private const int Leases = 64; // more contexts than the tests ever put in the pool

    [Fact]
    public async Task AfterRegistration_EveryPooledContextHasItsOwnConnection()
    {
        await factory.CreateAuthenticatedClientWithout2FaAsync($"pool_{Guid.NewGuid():N}"[..20]);
        List<IServiceScope> scopes = [.. Enumerable.Range(0, Leases).Select(_ => factory.Services.CreateScope())];
        try
        {
            List<DbConnection> connections = [.. scopes.SelectMany(s => new[]
            {
                s.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.GetDbConnection(),
                s.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>().Database.GetDbConnection()
            })];

            Assert.Equal(connections.Count, connections.Distinct(ReferenceEqualityComparer.Instance).Count());
        }
        finally
        {
            scopes.ForEach(s => s.Dispose());
        }
    }

    [Fact]
    public async Task ParallelCreates_AfterRegistrations_NeverAnswer500()
    {
        for (int round = 0; round < 4; round++)
        {
            HttpClient client = await factory.CreateAuthenticatedClientInRoleAsync(Role.Admin, $"par_{Guid.NewGuid():N}"[..20]);
            int first = Random.Shared.Next(10_000_000, 99_999_900);

            HttpStatusCode[] codes = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(async () =>
                (await client.PostAsJsonAsync(
                    Routes.ExciseNoms.CnCodes.Base,
                    new { code = $"{first + i}", descriptionBg = "Тест", descriptionEn = "Test", isUsed = true },
                    TestContext.Current.CancellationToken)).StatusCode)));

            Assert.All(codes, code => Assert.Equal(HttpStatusCode.Created, code));
        }
    }

    [Fact]
    public async Task FailedRegistration_LeavesNoUserInEitherContext()
    {
        // Rename only the application row, so Identity accepts the new name but the Users insert breaks its unique index.
        string existing = $"dup_{Guid.NewGuid():N}"[..20];
        await factory.CreateAuthenticatedClientWithout2FaAsync(existing);
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        ApplicationIdentityDbContext identity = scope.ServiceProvider.GetRequiredService<ApplicationIdentityDbContext>();
        string added = $"new_{Guid.NewGuid():N}"[..20];
        string email = await db.Users.Where(u => u.Username == existing).Select(u => u.Email).SingleAsync(TestContext.Current.CancellationToken);
        await db.Users.Where(u => u.Username == existing)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.Username, added), TestContext.Current.CancellationToken);

        HttpResponseMessage response = await factory.CreateClient().PostAsJsonAsync(Routes.Auth.Register, new
        {
            username = added, email = $"other_{email}", password = "L1st@123!", confirmPassword = "L1st@123!",
            firstName = "Test", lastName = "User", enable2Fa = false
        }, TestContext.Current.CancellationToken);

        // 500 today, 409 once unique violations are mapped (AIS-035); never a validation error, which would prove nothing.
        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.InternalServerError, HttpStatusCode.Conflict });
        Assert.False(await identity.Users.AnyAsync(u => u.UserName == added, TestContext.Current.CancellationToken));
        Assert.Equal(1, await db.Users.CountAsync(u => u.Username == added, TestContext.Current.CancellationToken));
    }
}
