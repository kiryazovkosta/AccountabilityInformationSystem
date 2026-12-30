using System.Collections.Concurrent;
using System.Dynamic;
using System.Reflection;
using AccountabilityInformationSystem.Api.Shared.Models;

namespace AccountabilityInformationSystem.Api.Shared.Services.DataShaping;

public sealed class DataShapingService
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> PropertyCache = new();

    /// <summary>Returns the requested fields. With <paramref name="links"/> given, they are always included.</summary>
    public ExpandoObject ShapeData<T>(T entity, string? fields, List<LinkResponse>? links = null)
    {
        fields = AppendId(fields);

        HashSet<string> fieldsSet = fields?
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(f => f.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];

        PropertyInfo[] propertyInfos = PropertyCache.GetOrAdd(
            typeof(T),
            t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance));

        if (fieldsSet.Any())
        {
            propertyInfos = propertyInfos
                .Where(pi => fieldsSet.Contains(pi.Name))
                .ToArray();
        }

        IDictionary<string, object?> shapedObject = new ExpandoObject();
        foreach (PropertyInfo propertyInfo in propertyInfos)
        {
            shapedObject[propertyInfo.Name] = propertyInfo.GetValue(entity);
        }

        if (links is not null)
        {
            shapedObject.Remove(nameof(ILinksResponse.Links));
            shapedObject["links"] = links;
        }

        return (ExpandoObject)shapedObject;
    }

    public List<ExpandoObject> ShapeCollectionData<T>(
        IEnumerable<T> entities,
        string? fields,
        Func<T, List<LinkResponse>>? linksFactory = null)
    {
        fields = AppendId(fields);

        HashSet<string> fieldsSet = fields?
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(f => f.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase) ?? [];

        PropertyInfo[] propertyInfos = PropertyCache.GetOrAdd(
            typeof(T),
            t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance));

        if (fieldsSet.Any())
        {
            propertyInfos = propertyInfos
                .Where(pi => fieldsSet.Contains(pi.Name))
                .ToArray();
        }

        if (linksFactory is not null)
        {
            // AIS-092: otherwise the answer has the empty Links of the entity next to the real ones.
            propertyInfos = propertyInfos.Where(pi => pi.Name != nameof(ILinksResponse.Links)).ToArray();
        }

        List<ExpandoObject> shapedData = [];
        foreach (T entity in entities)
        {
            IDictionary<string, object?> shapedObject = new ExpandoObject();

            foreach (PropertyInfo propertyInfo in propertyInfos)
            {
                shapedObject[propertyInfo.Name] = propertyInfo.GetValue(entity);
            }

            if (linksFactory is not null)
            {
                shapedObject["links"] = linksFactory(entity);
            }

            shapedData.Add((ExpandoObject)shapedObject);
        }

        return shapedData;
    }

    public bool Validate<T>(string? fields)
    {
        if (string.IsNullOrWhiteSpace(fields))
        {
            return true;
        }

        HashSet<string> fieldsSet = fields
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(f => f.Trim())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        PropertyInfo[] propertyInfos = PropertyCache.GetOrAdd(
            typeof(T),
            t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance));

        return fieldsSet.All(
            field => propertyInfos.Any(
                p => p.Name.Equals(field, StringComparison.OrdinalIgnoreCase)));
    }

    private string? AppendId(string? fields)
    {
        if (!string.IsNullOrWhiteSpace(fields))
        {
           return "id," + fields;
        }

        return fields;
    }
}
