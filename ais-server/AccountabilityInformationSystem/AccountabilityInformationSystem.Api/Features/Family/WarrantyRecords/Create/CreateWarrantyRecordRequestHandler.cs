using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Domain.Entities.Common;
using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Family.WarrantyRecords.Shared;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Shared.Services.FileStoraging;
using AccountabilityInformationSystem.Api.Shared.Services.UserContexting;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace AccountabilityInformationSystem.Api.Features.Family.WarrantyRecords.Create;

public sealed partial class CreateWarrantyRecordRequestHandler(
    ApplicationDbContext dbContext,
    UserContext userContext,
    IFileStorage fileStorage,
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
