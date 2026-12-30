using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Domain.Entities.Flow;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Flow.MeasurementPointsData.Shared;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Shared.Services.Clocking;
using AccountabilityInformationSystem.Api.Shared.Services.UserContexting;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace AccountabilityInformationSystem.Api.Features.Flow.MeasurementPointsData.Create;

public sealed class CreateMeasuringPointDataRequestHandler(
    ApplicationDbContext dbContext,
    UserContext userContext,
    MeasuringPointDataLinkService measuringPointDataLinkService,
    IBusinessClock clock)
{
    public async Task<Result<MeasurementPointDataResponse>> Handle(CreateMeasuringPointDataRequest request, CancellationToken cancellationToken)
    {
        User? user = await userContext.GetUserAsync(cancellationToken);
        if (user is null)
        {
            return Result<MeasurementPointDataResponse>.Failure(
                new Error("user", "Unauthorized"),
                ResultFailureType.Unauthorized);
        }

        MeasurementPoint? point = await dbContext.MeasurementPoints
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == request.MeasurementPointId, cancellationToken);
        if (point is null)
        {
            return Result<MeasurementPointDataResponse>.Failure(
                new Error("measurementPointId", "MeasurementPoint with specific id does not exists!"));
        }

        // AIS-076. The end may be midnight after the last active day.
        if (clock.DateOf(request.BeginTime) < point.ActiveFrom || clock.DateOf(request.EndTime) > point.ActiveTo.AddDays(1))
        {
            return Result<MeasurementPointDataResponse>.Failure(
                new Error("beginTime", $"The measuring point is active only from {point.ActiveFrom:yyyy-MM-dd} to {point.ActiveTo:yyyy-MM-dd}."));
        }

        if (point.FlowDirection != FlowDirectionType.Both && request.FlowDirectionType != point.FlowDirection)
        {
            return Result<MeasurementPointDataResponse>.Failure(
                new Error("flowDirectionType", $"The measuring point only measures the direction {point.FlowDirection}."));
        }

        if (!await dbContext.Products.AnyAsync(i => i.Id == request.ProductId, cancellationToken))
        {
            return Result<MeasurementPointDataResponse>.Failure(
                new Error("productId", "Product with specific id does not exists!"));
        }

        if (await dbContext.MeasurementPointsData.AnyAsync(
            mpd => mpd.MeasurementPointId == request.MeasurementPointId &&
            mpd.Number == request.Number &&
            mpd.BeginTime == request.BeginTime &&
            mpd.EndTime == request.EndTime &&
            mpd.FlowDirectionType == request.FlowDirectionType, cancellationToken))
        {
            return Result<MeasurementPointDataResponse>.Failure(
                new Error("uniqueness", "Measurement point data with specific parameters already exists!"),
                ResultFailureType.Conflict);
        }

        MeasurementPointData measuringPointData = request.Adapt<MeasurementPointData>();
        await dbContext.MeasurementPointsData.AddAsync(measuringPointData, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        MeasurementPointDataResponse measurementPointResponse = measuringPointData.Adapt<MeasurementPointDataResponse>() with
        {
            Links = measuringPointDataLinkService.CreateLinksForMeasuringPointData(measuringPointData.Id)
        };

        return Result<MeasurementPointDataResponse>.Success(measurementPointResponse);
    }
}
