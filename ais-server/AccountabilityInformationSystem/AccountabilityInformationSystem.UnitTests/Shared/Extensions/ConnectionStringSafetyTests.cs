using System.Text.Json;
using AccountabilityInformationSystem.Api.Shared.Extensions;

namespace AccountabilityInformationSystem.UnitTests.Shared.Extensions;

public sealed class ConnectionStringSafetyTests
{
    [Fact]
    public void SafeAzureSqlString_HasNoProblems()
    {
        IReadOnlyList<string> problems = ConnectionStringSafety.FindProblems(
            "Server=tcp:ais.database.windows.net,1433;Database=ais;User ID=ais_api;Password=x;Encrypt=True;TrustServerCertificate=False");

        Assert.Empty(problems);
    }

    [Fact]
    public void OldProductionPlaceholder_ReportsSaAndTrustedCertificate()
    {
        IReadOnlyList<string> problems = ConnectionStringSafety.FindProblems(
            "Server=ais.mssql,1433;Database=AccountabilityInformationSystemDb;User Id=sa;Password=p;Trust Server Certificate=true;MultipleActiveResultSets=true");

        Assert.Equal(2, problems.Count);
        Assert.Contains(problems, p => p.Contains("sa", StringComparison.Ordinal));
        Assert.Contains(problems, p => p.Contains("TrustServerCertificate", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Server=s;Database=d;User ID=SA;Password=p;Encrypt=True")]
    [InlineData("Server=s;Database=d;User ID=u;Password=p;Encrypt=False")]
    [InlineData("Server=s;Database=d;User ID=u;Password=p;Encrypt=True;TrustServerCertificate=True")]
    public void EachUnsafeSetting_IsReported(string connectionString)
    {
        Assert.Single(ConnectionStringSafety.FindProblems(connectionString));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void MissingString_IsNotReported(string? connectionString)
    {
        Assert.Empty(ConnectionStringSafety.FindProblems(connectionString));
    }

    [Fact]
    public void UnparsableString_IsReportedWithoutThrowing()
    {
        Assert.Single(ConnectionStringSafety.FindProblems("this is not a connection string"));
    }

    [Fact]
    public void ProductionSettingsFile_HasNoConnectionStringPlaceholder()
    {
        string path = Path.Combine(FindApiProjectDirectory(), "appsettings.Production.json");
        using JsonDocument settings = JsonDocument.Parse(File.ReadAllText(path));

        Assert.False(settings.RootElement.TryGetProperty("ConnectionStrings", out _));
    }

    private static string FindApiProjectDirectory()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            string candidate = Path.Combine(directory.FullName, "AccountabilityInformationSystem.Api");
            if (File.Exists(Path.Combine(candidate, "appsettings.Production.json")))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("AccountabilityInformationSystem.Api project directory not found.");
    }
}
