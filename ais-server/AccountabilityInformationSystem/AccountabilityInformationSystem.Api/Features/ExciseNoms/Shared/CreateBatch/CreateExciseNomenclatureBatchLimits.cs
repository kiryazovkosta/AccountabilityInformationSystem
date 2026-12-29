namespace AccountabilityInformationSystem.Api.Features.ExciseNoms.Shared.CreateBatch;

/// <summary>AIS-044: a larger import has to be sent in several requests.</summary>
public static class CreateExciseNomenclatureBatchLimits
{
    public const int MaxEntries = 500;

    /// <summary>Request body limit in bytes: 500 entries with the longest texts, even when JSON escapes every Cyrillic letter.</summary>
    public const int MaxRequestBytes = 8 * 1024 * 1024;
}
