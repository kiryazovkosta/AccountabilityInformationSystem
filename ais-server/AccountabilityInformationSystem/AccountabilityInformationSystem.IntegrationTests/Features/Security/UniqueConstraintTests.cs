using AccountabilityInformationSystem.Api.Domain.Entities.Excise;
using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Infrastructure.Migrations.Application;
using AccountabilityInformationSystem.Api.Middleware;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Security;

/// <summary>
/// AIS-035: a duplicate that slips past a create handler's AnyAsync check (two parallel requests)
/// is stopped by a unique index, and the API answers 409 instead of 500.
/// </summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class UniqueConstraintTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    [Fact]
    public async Task UniqueIndexes_Exist()
    {
        foreach ((string schema, string table, string _, string index) in AddUniqueNomenclatureCodes.Indexes)
        {
            using IServiceScope scope = factory.Services.CreateScope();
            ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            string objectName = $"[{schema}].[{table}]";
            int found = await db.Database
                .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM sys.indexes WHERE name = {index} AND is_unique = 1 AND object_id = OBJECT_ID({objectName})")
                .SingleAsync(TestContext.Current.CancellationToken);
            Assert.True(found == 1, $"{index} is missing");
        }
    }

    [Fact]
    public async Task DuplicateWarrantyBrand_IsRejectedByTheDatabase_AndAnswers409()
    {
        string name = $"Dup brand {Guid.NewGuid():N}";
        await InsertAsync(db => db.WarrantyBrands.Add(Brand(name)));

        DbUpdateException ex = await Assert.ThrowsAsync<DbUpdateException>(() => InsertAsync(db => db.WarrantyBrands.Add(Brand(name))));

        await AssertAnswers409Async(ex);
    }

    [Fact]
    public async Task DuplicateCnCode_IsRejectedByTheDatabase_AndAnswers409()
    {
        string code = Random.Shared.Next(10_000_000, 99_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture);
        await InsertAsync(db => db.CnCodes.Add(CnCode(code)));

        DbUpdateException ex = await Assert.ThrowsAsync<DbUpdateException>(() => InsertAsync(db => db.CnCodes.Add(CnCode(code))));

        await AssertAnswers409Async(ex);
    }

    [Fact]
    public async Task OtherDatabaseErrors_AreNotTurnedInto409()
    {
        // A value longer than the column is a DbUpdateException too, but not a duplicate.
        DbUpdateException ex = await Assert.ThrowsAsync<DbUpdateException>(() =>
            InsertAsync(db => db.WarrantyBrands.Add(Brand(new string('x', 5000)))));

        Assert.False(UniqueConstraintExceptionHandler.IsUniqueViolation(ex));
        Assert.False(UniqueConstraintExceptionHandler.IsUniqueViolation(new InvalidOperationException("x")));
    }

    [Fact]
    public async Task MigrationSql_SkipsTheIndexWhileDuplicatesExist()
    {
        string table = $"DupProbe_{Guid.NewGuid():N}";
        string index = $"IX_{table}_Name";
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        CancellationToken ct = TestContext.Current.CancellationToken;
        await db.Database.ExecuteSqlRawAsync($"CREATE TABLE [dbo].[{table}] ([Name] nvarchar(50) NOT NULL); INSERT INTO [dbo].[{table}] VALUES (N'a'), (N'a'), (N'b');", ct);
        try
        {
            string sql = AddUniqueNomenclatureCodes.CreateIfNoDuplicatesSql("dbo", table, "Name", index);

            await db.Database.ExecuteSqlRawAsync(sql, ct);
            Assert.Equal(0, await IndexCountAsync(db, index));

            await db.Database.ExecuteSqlRawAsync($"DELETE TOP (1) FROM [dbo].[{table}] WHERE [Name] = N'a';", ct);
            await db.Database.ExecuteSqlRawAsync(sql, ct);
            await db.Database.ExecuteSqlRawAsync(sql, ct); // running it again is harmless
            Assert.Equal(1, await IndexCountAsync(db, index));
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync($"DROP TABLE [dbo].[{table}];", CancellationToken.None);
        }
    }

    private async Task AssertAnswers409Async(Exception ex)
    {
        Assert.True(UniqueConstraintExceptionHandler.IsUniqueViolation(ex));

        using IServiceScope scope = factory.Services.CreateScope();
        DefaultHttpContext http = new() { RequestServices = scope.ServiceProvider };
        http.Response.Body = new MemoryStream();
        UniqueConstraintExceptionHandler handler = new(scope.ServiceProvider.GetRequiredService<IProblemDetailsService>());

        bool handled = await handler.TryHandleAsync(http, ex, TestContext.Current.CancellationToken);

        Assert.True(handled);
        Assert.Equal(StatusCodes.Status409Conflict, http.Response.StatusCode);
    }

    private static Task<int> IndexCountAsync(ApplicationDbContext db, string index) =>
        db.Database.SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM sys.indexes WHERE name = {index}")
            .SingleAsync(TestContext.Current.CancellationToken);

    private async Task InsertAsync(Action<ApplicationDbContext> add)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ApplicationDbContext db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        add(db);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
    }

    private static WarrantyBrand Brand(string name) =>
        new() { Id = $"wb_{Guid.NewGuid():N}", Name = name, CreatedBy = "system", CreatedAt = DateTime.UtcNow };

    private static CnCode CnCode(string code) => new()
    {
        Id = $"cn_{Guid.NewGuid():N}"[..20], Code = code, DescriptionBg = "Тест", DescriptionEn = "Test",
        IsUsed = true, CreatedBy = "system", CreatedAt = DateTime.UtcNow
    };
}
