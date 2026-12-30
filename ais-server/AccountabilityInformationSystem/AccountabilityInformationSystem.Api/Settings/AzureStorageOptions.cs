using System.ComponentModel.DataAnnotations;

namespace AccountabilityInformationSystem.Api.Settings;

public sealed class AzureStorageOptions
{
    public const string SectionName = "AzureStorage";
    public string? ConnectionString { get; set; }
    public required string PublicContainer { get; set; }
    public required string PrivateContainer { get; set; }

    /// <summary>Links to receipts and photos of the back side. The default covers a missing setting (AIS-102).</summary>
    [Range(1, 1440)]
    public int PrivateSasLifetimeMinutes { get; set; } = 10;

    /// <summary>
    /// AIS-041: links to product photos. A new link is made on every read, so it only has to outlive an open page.
    /// Replaces PublicSasLifetimeDays (365); a value left under the old name in App Service is ignored.
    /// </summary>
    [Range(1, 168)]
    public int PublicSasLifetimeHours { get; set; } = 24;
}
