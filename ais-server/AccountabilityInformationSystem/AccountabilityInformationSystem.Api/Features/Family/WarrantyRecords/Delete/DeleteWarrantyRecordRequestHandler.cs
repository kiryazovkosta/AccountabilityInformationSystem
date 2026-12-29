using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Domain.Entities.Common;
using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Family.WarrantyRecords.Shared;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Shared.Services.FileStoraging;
using AccountabilityInformationSystem.Api.Shared.Services.UserContexting;
using Microsoft.EntityFrameworkCore;

namespace AccountabilityInformationSystem.Api.Features.Family.WarrantyRecords.Delete;

public sealed partial class DeleteWarrantyRecordRequestHandler(
    ApplicationDbContext dbContext,
    IFileStorage fileStorage,
    UserContext userContext,
    ILogger<DeleteWarrantyRecordRequestHandler> logger)
{
    public async Task<Result> Handle(DeleteWarrantyRecordRequest request, CancellationToken cancellationToken)
    {
        User? user = await userContext.GetUserAsync(cancellationToken);
        if (user is null)
        {
            return Result.Failure(
                new Error("User", "Non existing or unauthorized user!"),
                ResultFailureType.Unauthorized);
        }

        // Another user's record answers 404, exactly like a missing one.
        WarrantyRecord? record = await dbContext.WarrantyRecords
            .OwnedBy(user.Id)
            .Include(w => w.Receipt)
            .Include(w => w.FrontImage)
            .Include(w => w.BackImage)
            .FirstOrDefaultAsync(w => w.Id == request.Id, cancellationToken);

        if (record is null)
        {
            return Result.Failure(new Error("Id", "Warranty record with specific id does not exist!"), ResultFailureType.NotFound);
        }

        StorageFile[] files = [.. new[] { record.Receipt, record.FrontImage, record.BackImage }.OfType<StorageFile>()];
        dbContext.StorageFiles.RemoveRange(files);
        dbContext.WarrantyRecords.Remove(record);

        // Remove the rows first: if the save fails the record keeps all its files. A blob that
        // cannot be removed afterwards is only an orphan in storage, which the user never sees.
        await dbContext.SaveChangesAsync(cancellationToken);

        foreach (StorageFile file in files)
        {
            try
            {
                await fileStorage.DeleteAsync(file.BlobName, file.IsPrivate, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogBlobDeleteFailed(logger, ex, file.BlobName, record.Id);
            }
        }

        return Result.Success(ResultSuccessType.NoContent);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not delete blob {BlobName} of deleted warranty record {RecordId}; it is left orphaned in storage.")]
    private static partial void LogBlobDeleteFailed(ILogger logger, Exception exception, string blobName, string recordId);
}
