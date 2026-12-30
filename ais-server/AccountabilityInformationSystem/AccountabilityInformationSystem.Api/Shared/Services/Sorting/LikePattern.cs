namespace AccountabilityInformationSystem.Api.Shared.Services.Sorting;

/// <summary>Builds LIKE patterns in which %, _ and [ of the search text are ordinary characters (AIS-086).</summary>
public static class LikePattern
{
    public const string Escape = "\\";

    /// <summary>A pattern that finds the text anywhere, or null when there is nothing to search for.</summary>
    public static string? Containing(string? search) =>
        search is null
            ? null
            : "%" + search
                .Replace("\\", "\\\\", StringComparison.Ordinal)
                .Replace("%", "\\%", StringComparison.Ordinal)
                .Replace("_", "\\_", StringComparison.Ordinal)
                .Replace("[", "\\[", StringComparison.Ordinal) + "%";
}
