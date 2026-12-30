using System.Net.Http.Headers;
using System.Net.Http.Json;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Login;
using AccountabilityInformationSystem.Api.Features.Identity.Auth.Register;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Shared.Constants;
using AccountabilityInformationSystem.Api.Shared.Services.FileStoraging;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure.Stubs;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Testcontainers.MsSql;

namespace AccountabilityInformationSystem.IntegrationTests.Infrastructure;

public class AisAuthWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly MsSqlContainer _mssqlContainer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .Build();

    protected virtual int CredentialPermitLimit => 100_000;

    protected virtual int EmailPermitLimit => 100_000;

    public new async Task DisposeAsync()
    {
        await _mssqlContainer.StopAsync();
    }

    public async ValueTask InitializeAsync()
    {
        await _mssqlContainer.StartAsync();
    }

    protected override IHost CreateHost(IHostBuilder builder)
    {
        string connectionString = _mssqlContainer.GetConnectionString();

        using ApplicationDbContext appDb = new(
            new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlServer(connectionString, sql =>
                    sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, SchemasConstants.Application))
                .Options);
        appDb.Database.Migrate();

        using ApplicationIdentityDbContext identityDb = new(
            new DbContextOptionsBuilder<ApplicationIdentityDbContext>()
                .UseSqlServer(connectionString, sql =>
                    sql.MigrationsHistoryTable(HistoryRepository.DefaultTableName, SchemasConstants.Identity))
                .Options);
        identityDb.Database.Migrate();

        return base.CreateHost(builder);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.UseSetting(
            "ConnectionStrings:AccountabilityInformationSystemDb",
            _mssqlContainer.GetConnectionString());

        // Every test signs in from the same address, so the per-IP rate limits (AIS-004) are raised here.
        // AuthRateLimitingTests uses its own factory with low limits.
        builder.UseSetting("AuthProtection:CredentialPermitLimit", CredentialPermitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("AuthProtection:EmailPermitLimit", EmailPermitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture));

        // One test user may make many changes per minute; UserLimitsTests lowers this (AIS-071).
        builder.UseSetting("UserLimits:WritePermitLimit", "100000");

        // The tests need the roles, so they always wait for the seeding, also on a slow machine.
        builder.UseSetting("Seeding:StartupWaitSeconds", "120");

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddScoped<IEmailSender, NullEmailSender>();

            services.RemoveAll<IFileStorage>();
            services.AddSingleton<IFileStorage, FakeFileStorage>();

            services.PostConfigure<AntiforgeryOptions>(options =>
            {
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            });
        });
    }

    public async Task<HttpClient> CreateAuthenticatedClientWithout2FaAsync(
        string username = "warehouseuser",
        string password = "K0st@123!")
    {
        HttpClient client = CreateClient();

        using IServiceScope scope = Services.CreateScope();
        using ApplicationDbContext dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        bool userExists = await dbContext.Users.AnyAsync(x => x.Username == username);

        if (!userExists)
        {
            HttpResponseMessage registerResponse = await client.PostAsJsonAsync(Routes.Auth.Register,
                new RegisterUserRequest
                {
                    Username = username,
                    Email = $"{username}@example.com",
                    FirstName = "Warehouse",
                    LastName = "User",
                    Password = password,
                    ConfirmPassword = password,
                    Enable2Fa = false
                });
            registerResponse.EnsureSuccessStatusCode();
        }

        HttpResponseMessage loginResponse = await client.PostAsJsonAsync(Routes.Auth.Login,
            new LoginUserRequest { Username = username, Password = password });
        loginResponse.EnsureSuccessStatusCode();

        string accessToken = loginResponse.GetCookieValue("accessToken");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        return client;
    }

    /// <summary>
    /// Signs in as <paramref name="username"/> after adding the user to <paramref name="role"/>,
    /// so the access token carries the role claim.
    /// </summary>
    public async Task<HttpClient> CreateAuthenticatedClientInRoleAsync(
        string role,
        string username = "masterdataadmin",
        string password = "K0st@123!")
    {
        await CreateAuthenticatedClientWithout2FaAsync(username, password);

        using (IServiceScope scope = Services.CreateScope())
        {
            UserManager<IdentityUser> userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            IdentityUser identityUser = (await userManager.FindByNameAsync(username))!;
            if (!await userManager.IsInRoleAsync(identityUser, role))
            {
                IdentityResult result = await userManager.AddToRoleAsync(identityUser, role);
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException($"Could not add {username} to {role}.");
                }
            }
        }

        return await CreateAuthenticatedClientWithout2FaAsync(username, password);
    }
}
