using Microsoft.Data.SqlClient;

namespace AccountabilityInformationSystem.Api.Shared.Extensions;

/// <summary>
/// AIS-016: warns at startup outside Development when the database connection runs as <c>sa</c> or does not verify
/// the server certificate. It only logs, so a deploy never fails because of it; fix the App Service connection string.
/// </summary>
public static partial class ConnectionStringSafety
{
    public static IReadOnlyList<string> FindProblems(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return [];
        }

        SqlConnectionStringBuilder builder;
        try
        {
            builder = new SqlConnectionStringBuilder(connectionString);
        }
        catch (ArgumentException)
        {
            return ["the connection string cannot be parsed"];
        }

        List<string> problems = [];
        if (string.Equals(builder.UserID, "sa", StringComparison.OrdinalIgnoreCase))
        {
            problems.Add("it signs in as sa; use a login with only db_datareader and db_datawriter (or Managed Identity)");
        }

        if (builder.TrustServerCertificate)
        {
            problems.Add("TrustServerCertificate=true accepts any server certificate; set it to false");
        }

        if (builder.Encrypt == SqlConnectionEncryptOption.Optional)
        {
            problems.Add("Encrypt is off; set Encrypt=True");
        }

        return problems;
    }

    public static void WarnAboutUnsafeConnectionString(this WebApplication app, string connectionName)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (app.Environment.IsDevelopment())
        {
            return;
        }

        foreach (string problem in FindProblems(app.Configuration.GetConnectionString(connectionName)))
        {
            LogUnsafeConnectionString(app.Logger, connectionName, problem);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Connection string {ConnectionName} is unsafe: {Problem}.")]
    private static partial void LogUnsafeConnectionString(ILogger logger, string connectionName, string problem);
}
