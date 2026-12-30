using AccountabilityInformationSystem.Api.Domain.Entities.Common;
using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;
using AccountabilityInformationSystem.Api.Shared.Services.FileStoraging;
using AccountabilityInformationSystem.Api.Shared.Services.Mapping;
using AccountabilityInformationSystem.Api.Shared.Services.Sorting;

namespace AccountabilityInformationSystem.Api.Features.Family.WarrantyRecords.Shared;

internal static class WarrantyRecordMappings
{
    /// <summary>The <see cref="WarrantyRecord.EndDate"/> formula, written for System.Linq.Dynamic.Core.</summary>
    internal const string EndDateExpression =
        nameof(WarrantyRecord.PurchaseDate) + ".AddMonths(" + nameof(WarrantyRecord.Duration) + ")";

    public static readonly SortMappingDefinition<WarrantyRecordListResponse, WarrantyRecord> SortMapping = new()
    {
        Mappings =
        [
            new SortMapping(nameof(WarrantyRecordListResponse.Model), nameof(WarrantyRecord.Model)),
            new SortMapping(nameof(WarrantyRecordListResponse.PurchaseDate), nameof(WarrantyRecord.PurchaseDate)),
            new SortMapping(nameof(WarrantyRecordListResponse.WarrantyBrandName), $"{nameof(WarrantyRecord.WarrantyBrand)}.{nameof(WarrantyBrand.Name)}"),
            new SortMapping(nameof(WarrantyRecordListResponse.ReceiptExists), nameof(WarrantyRecord.Receipt)),
            new SortMapping(nameof(WarrantyRecordListResponse.FrontImageExists), nameof(WarrantyRecord.FrontImage)),
            new SortMapping(nameof(WarrantyRecordListResponse.BackImageExists), nameof(WarrantyRecord.BackImage)),
            new SortMapping(nameof(WarrantyRecordListResponse.Duration), nameof(WarrantyRecord.Duration)),
            // EndDate and Status are computed in C#, so EF cannot sort on them. Sort on the expression
            // they come from instead: EF translates DateOnly.AddMonths to DATEADD(month, ...).
            new SortMapping(nameof(WarrantyRecordListResponse.EndDate), EndDateExpression),
            // Active (0) means EndDate is today or later, so sorting by EndDate descending puts every
            // active record before every expired one: the same order as Status ascending.
            new SortMapping(nameof(WarrantyRecordListResponse.Status), EndDateExpression, Reverse: true)
        ]
    };

    public static WarrantyRecordResponse FillFileUrls(
        this WarrantyRecordResponse response,
        WarrantyRecord record,
        IFileStorage fileStorage)
    {
        SetUrl(response.Receipt, record.Receipt, fileStorage);
        SetUrl(response.FrontImage, record.FrontImage, fileStorage);
        SetUrl(response.BackImage, record.BackImage, fileStorage);
        return response;
    }

    private static void SetUrl(StorageFileResponse? response, StorageFile? file, IFileStorage fileStorage)
    {
        if (response is not null && file is not null)
        {
            response.Url = fileStorage.GetReadUrl(file.BlobName, file.IsPrivate).ToString();
        }
    }
}

public sealed record StorageFileResponse : IMapFrom<StorageFile>
{
    public string Id { get; init; }
    public string OriginalFileName { get; init; }
    public string ContentType { get; init; }
    public long SizeBytes { get; init; }
    public string? Url { get; set; }
}
