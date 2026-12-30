using System.Linq.Dynamic.Core;
using AccountabilityInformationSystem.Api.Shared.Services.Sorting;

namespace AccountabilityInformationSystem.Api.Shared.Extensions;

internal static class QueryableExtensions
{
    private const string UniqueField = "Id";

    public static IQueryable<T> ApplySort<T>(
        this IQueryable<T> query,
        string? sort,
        SortMapping[] mappings,
        string defaultOrderBy = "Id")
    {
        string[] sortFields = (sort ?? string.Empty)
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

        List<string> orderByParts = new();
        foreach (string field in sortFields)
        {
            (string sortField, bool isDescending) = ParseSortField(field);

            SortMapping? mapping = mappings.FirstOrDefault(m =>
                m.SortField.Equals(sortField, StringComparison.OrdinalIgnoreCase));

            if (mapping is null)
            {
                continue;
            }

            string direction = isDescending ^ mapping.Reverse ? "DESC" : "ASC";
            orderByParts.Add($"{mapping.PropertyName} {direction}");
        }

        // AIS-085: a sort value without any field, such as ",", means the default order.
        if (orderByParts.Count == 0)
        {
            orderByParts.Add(defaultOrderBy);
        }

        // AIS-087: rows with the same value need a fixed order, or they repeat or go missing between pages.
        if (!orderByParts.Any(part => part.Split(' ')[0] == UniqueField))
        {
            orderByParts.Add(UniqueField);
        }

        return query.OrderBy(string.Join(", ", orderByParts));
    }

    private static (string SortField, bool IsDescending) ParseSortField(string field)
    {
        string[] parts = field.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string sortField = parts[0];
        bool isDescending = parts.Length > 1 && parts[1].Equals("desc", StringComparison.OrdinalIgnoreCase);
        return (sortField, isDescending);
    }
}
