using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;

namespace AccountabilityInformationSystem.Api.Features.Family.WarrantyRecords.Shared;

/// <summary>
/// Warranty records are private to the user who created them. Every read, list and delete
/// must go through <see cref="OwnedBy"/> so another user's records behave as if they did not exist.
/// </summary>
public static class WarrantyRecordQueryExtensions
{
    public static IQueryable<WarrantyRecord> OwnedBy(this IQueryable<WarrantyRecord> query, string userId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        return query.Where(record => record.OwnerId == userId);
    }
}
