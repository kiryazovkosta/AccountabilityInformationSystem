using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace AccountabilityInformationSystem.Api.Shared.Models;

public record QueryParameters : AcceptHeaderQueryParameter
{
    /// <summary>Upper bound for <see cref="Page"/>, so (Page - 1) * PageSize can never overflow.</summary>
    public const int MaxPage = 1_000_000;

    public const int MaxPageSize = 100;

    [FromQuery(Name = "q")]
    public string? Search { get; set; }
    public string? Sort { get; init; }
    public string? Fields { get; init; }

    // AIS-021: [ApiController] answers 400 for values outside these ranges, before any query runs.
    [Range(1, MaxPage, ErrorMessage = "Page must be between 1 and {2}.")]
    public int Page { get; init; } = 1;

    [Range(1, MaxPageSize, ErrorMessage = "PageSize must be between 1 and {2}.")]
    public int PageSize { get; init; } = 10;
}
