namespace AccountabilityInformationSystem.Api.Shared.Services.DataProtecting;

/// <summary>Where ASP.NET Core kept data protection keys before they moved to the database (AIS-007).</summary>
public static class DataProtectionKeyStore
{
    public const string LegacyDirectorySetting = "DataProtection:LegacyKeysDirectory";

    /// <summary>
    /// The folder the framework used by default: an explicit setting wins, then the Azure App Service folder
    /// (%HOME%\ASP.NET\DataProtection-Keys), then the per-user folder used in local development.
    /// </summary>
    public static string? ResolveLegacyDirectory(IConfiguration configuration, Func<string, string?> getEnvironmentVariable)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(getEnvironmentVariable);

        if (configuration[LegacyDirectorySetting] is { Length: > 0 } configured)
        {
            return configured;
        }

        string? home = getEnvironmentVariable("HOME");
        if (!string.IsNullOrEmpty(getEnvironmentVariable("WEBSITE_INSTANCE_ID")) && !string.IsNullOrEmpty(home))
        {
            return Path.Combine(home, "ASP.NET", "DataProtection-Keys");
        }

        string? localAppData = getEnvironmentVariable("LOCALAPPDATA");
        if (!string.IsNullOrEmpty(localAppData))
        {
            return Path.Combine(localAppData, "ASP.NET", "DataProtection-Keys");
        }

        return string.IsNullOrEmpty(home) ? null : Path.Combine(home, ".aspnet", "DataProtection-Keys");
    }
}
