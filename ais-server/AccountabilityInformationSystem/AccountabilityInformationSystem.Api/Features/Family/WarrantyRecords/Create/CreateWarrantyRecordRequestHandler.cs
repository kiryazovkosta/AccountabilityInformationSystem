using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Domain.Entities.Common;
using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Family.WarrantyRecords.Shared;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Settings;
using AccountabilityInformationSystem.Api.Shared.Services.FileStoraging;
using AccountabilityInformationSystem.Api.Shared.Services.UserContexting;
using Mapster;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AccountabilityInformationSystem.Api.Features.Family.WarrantyRecords.Create;

public sealed partial class CreateWarrantyRecordRequestHandler(
    ApplicationDbContext dbContext,
    UserContext userContext,
    IFileStorage fileStorage,
    IOptions<UserLimitsOptions> limits,
    ILogger<CreateWarrantyRecordRequestHandler> logger)
{
    public async Task<Result<WarrantyRecordResponse>> Handle(CreateWarrantyRecordRequest request, CancellationToken cancellationToken)
    {
        User? user = await userContext.GetUserAsync(cancellationToken);
        if (user is null)
        {
            return Result<WarrantyRecordResponse>.Failure(
                new Error("User", "Non existing or unauthorized user!"),
                ResultFailureType.Unauthorized);
        }

        WarrantyBrand? warrantyBrand = await dbContext.WarrantyBrands
            .FirstOrDefaultAsync(b => b.Id == request.WarrantyBrandId, cancellationToken);
        if (warrantyBrand is null)
        {
            return Result<WarrantyRecordResponse>.Failure(
                new Error("WarrantyBrandId", "Warranty brand not found."),
                ResultFailureType.NotFound);
        }

        Error? overLimit = await FindLimitReachedAsync(request, user.Id, cancellationToken);
        if (overLimit is not null)
        {
            return Result<WarrantyRecordResponse>.Failure(overLimit, ResultFailureType.Conflict);
        }

        WarrantyRecord record = request.Adapt<WarrantyRecord>();
        record.OwnerId = user.Id;
        record.WarrantyBrand = warrantyBrand;
        List<StorageFile> uploaded = [];
        try
        {
            record.Receipt = await UploadAsync(request.Receipt, user.Username, uploaded, cancellationToken);
            record.FrontImage = await UploadAsync(request.FrontImage, user.Username, uploaded, cancellationToken);
            record.BackImage = await UploadAsync(request.BackImage, user.Username, uploaded, cancellationToken);

            await dbContext.WarrantyRecords.AddAsync(record, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception)
        {
            // Nothing points at these blobs once the record is not saved, so remove them.
            await DeleteUploadedAsync(uploaded);
            throw;
        }

        return Result<WarrantyRecordResponse>.Success(record.Adapt<WarrantyRecordResponse>(), ResultSuccessType.Created);
    }

    /// <summary>AIS-071: a maximum number of records and megabytes per user.</summary>
    private async Task<Error?> FindLimitReachedAsync(CreateWarrantyRecordRequest request, string ownerId, CancellationToken cancellationToken)
    {
        const long BytesPerMegabyte = 1024 * 1024;
        var used = await dbContext.WarrantyRecords
            .OwnedBy(ownerId)
            .GroupBy(_ => 1)
            .Select(records => new
            {
                Count = records.Count(),
                Bytes = records.Sum(r =>
                    (r.Receipt == null ? 0 : r.Receipt.SizeBytes)
                    + (r.FrontImage == null ? 0 : r.FrontImage.SizeBytes)
                    + (r.BackImage == null ? 0 : r.BackImage.SizeBytes))
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (used is null)
        {
            return null;
        }

        if (used.Count >= limits.Value.MaxWarrantyRecords)
        {
            return new Error("Model", $"You can keep at most {limits.Value.MaxWarrantyRecords} warranty records. Delete old ones first.");
        }

        long added = (request.Receipt?.Length ?? 0) + (request.FrontImage?.Length ?? 0) + (request.BackImage?.Length ?? 0);
        return used.Bytes + added > limits.Value.MaxWarrantyFilesMegabytes * BytesPerMegabyte
            ? new Error("Receipt", $"Your files can take at most {limits.Value.MaxWarrantyFilesMegabytes} MB. Delete old records first.")
            : null;
    }

    private async Task<StorageFile?> UploadAsync(
        IFormFile? file, string username, List<StorageFile> uploaded, CancellationToken cancellationToken)
    {
        StorageFile? stored = await fileStorage.UploadAsStorageFileAsync(file, username, true, cancellationToken);
        if (stored is not null)
        {
            uploaded.Add(stored);
        }

        return stored;
    }

    private async Task DeleteUploadedAsync(List<StorageFile> uploaded)
    {
        foreach (StorageFile file in uploaded)
        {
            try
            {
                // Not the request's token: a cancelled request must still clean up.
                await fileStorage.DeleteAsync(file.BlobName, file.IsPrivate, CancellationToken.None);
            }
            catch (Exception ex)
            {
                LogCleanupFailed(logger, ex, file.BlobName);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not delete blob {BlobName} after a failed warranty record create; it is left orphaned in storage.")]
    private static partial void LogCleanupFailed(ILogger logger, Exception exception, string blobName);
}
