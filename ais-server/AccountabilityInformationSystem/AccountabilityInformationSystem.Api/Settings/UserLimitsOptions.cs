using System.ComponentModel.DataAnnotations;

namespace AccountabilityInformationSystem.Api.Settings;

/// <summary>
/// AIS-071: what one signed-in user may add, so that a single account cannot fill the database or the storage.
/// The defaults are the production values; override them under the "UserLimits" section.
/// </summary>
public sealed class UserLimitsOptions
{
    public const string SectionName = "UserLimits";

    /// <summary>Changes (POST, PUT, PATCH, DELETE) per user per <see cref="WriteWindowSeconds"/>.</summary>
    [Range(1, int.MaxValue)]
    public int WritePermitLimit { get; init; } = 60;

    [Range(1, 86_400)]
    public int WriteWindowSeconds { get; init; } = 60;

    [Range(1, int.MaxValue)]
    public int MaxWarrantyRecords { get; init; } = 500;

    /// <summary>Receipts and photos of all warranty records of one user together.</summary>
    [Range(1, int.MaxValue)]
    public int MaxWarrantyFilesMegabytes { get; init; } = 1024;

    /// <summary>Everybody sees the brands and only an administrator can delete one.</summary>
    [Range(1, int.MaxValue)]
    public int MaxWarrantyBrands { get; init; } = 100;
}
