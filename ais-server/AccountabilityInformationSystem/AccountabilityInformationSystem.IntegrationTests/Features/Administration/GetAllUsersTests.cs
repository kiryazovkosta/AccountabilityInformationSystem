using System.Data.Common;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Administration.Users.GetAll;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Administration;

/// <summary>AIS-046: the admin user list is right and does not run a query per user.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class GetAllUsersTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    [Fact]
    public async Task List_ShowsRolesConfirmationAndLock_SortedByUsername()
    {
        string suffix = Guid.NewGuid().ToString("N")[..8];
        HttpClient admin = await factory.CreateAuthenticatedClientInRoleAsync(Role.Admin, $"ul_admin_{suffix}");
        await factory.CreateAuthenticatedClientWithout2FaAsync($"ul_locked_{suffix}");
        await factory.CreateAuthenticatedClientWithout2FaAsync($"ul_plain_{suffix}");
        await ChangeAsync($"ul_locked_{suffix}", async (users, user) =>
        {
            user.EmailConfirmed = false;
            await users.UpdateAsync(user);
            await users.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddMinutes(10));
        });
        await ChangeAsync($"ul_plain_{suffix}", async (users, user) =>
        {
            user.EmailConfirmed = true;
            await users.UpdateAsync(user);
        });

        List<UsersListResponse> list = (await admin.GetFromJsonAsync<List<UsersListResponse>>(
            "/api/admin/users", TestContext.Current.CancellationToken))!;

        UsersListResponse adminRow = list.Single(u => u.Username == $"ul_admin_{suffix}");
        UsersListResponse locked = list.Single(u => u.Username == $"ul_locked_{suffix}");
        UsersListResponse plain = list.Single(u => u.Username == $"ul_plain_{suffix}");
        Assert.Contains(Role.Admin, adminRow.Roles);
        Assert.Equal([Role.Member], plain.Roles);
        Assert.True(plain.IsConfirmed);
        Assert.False(plain.IsLocked);
        Assert.True(locked.IsLocked);
        Assert.False(locked.IsConfirmed);
        Assert.Equal([adminRow, locked, plain], list.Where(u => u.Username.EndsWith(suffix, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task List_TakesThreeQueries_HoweverManyUsers()
    {
        await factory.CreateAuthenticatedClientWithout2FaAsync($"ul_{Guid.NewGuid():N}"[..20]);
        await factory.CreateAuthenticatedClientWithout2FaAsync($"ul_{Guid.NewGuid():N}"[..20]);
        QueryCounter counter = new();
        string connectionString;
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            connectionString = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.GetConnectionString()!;
        }

        await using ApplicationDbContext app = new(Options<ApplicationDbContext>(connectionString, counter));
        await using ApplicationIdentityDbContext identity = new(Options<ApplicationIdentityDbContext>(connectionString, counter));

        await new GetAllUsersRequestHandler(app, identity, TimeProvider.System).Handle(new GetAllUsersRequest(), TestContext.Current.CancellationToken);

        Assert.Equal(3, counter.Count);
    }

    private static DbContextOptions<T> Options<T>(string connectionString, QueryCounter counter) where T : DbContext =>
        new DbContextOptionsBuilder<T>().UseSqlServer(connectionString).AddInterceptors(counter).Options;

    private async Task ChangeAsync(string username, Func<UserManager<IdentityUser>, IdentityUser, Task> change)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        UserManager<IdentityUser> users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        await change(users, (await users.FindByNameAsync(username))!);
    }

    private sealed class QueryCounter : DbCommandInterceptor
    {
        public int Count { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        {
            Count++;
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
