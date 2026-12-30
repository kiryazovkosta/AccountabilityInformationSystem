using System.Dynamic;
using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Shared.Extensions;
using AccountabilityInformationSystem.Api.Shared.Models;
using AccountabilityInformationSystem.Api.Shared.Services.DataShaping;
using AccountabilityInformationSystem.Api.Shared.Services.Sorting;
using Mapster;
using Microsoft.EntityFrameworkCore;

namespace AccountabilityInformationSystem.Api.Features.ExciseNoms.Shared.GetAll;

public class GetAllExciseNomenclaturesRequestHandler<TEntity>(
    SortMappingProvider sortMappingProvider,
    DataShapingService dataShapingService,
    ApplicationDbContext dbContext)
        where TEntity : AuditableEntity, IEntity, IExciseEntity, new()
{ 
    public async Task<Result<PaginationResponse<ExpandoObject>>> Handle(
        GetAllExciseNomenclaturesRequest<TEntity> request, 
        CancellationToken cancellationToken)
    {
        if (!sortMappingProvider.ValidateMappings<ExciseNomenclatureResponse, TEntity>(request.Query.Sort))
        {
            return Result<PaginationResponse<ExpandoObject>>.Failure(
                new Error(ErrorCodes.InvalidSort, $"Invalid sort parameter: {request.Query.Sort}"));
        }

        if (!dataShapingService.Validate<ExciseNomenclatureResponse>(request.Query.Fields))
        {
            return Result<PaginationResponse<ExpandoObject>>.Failure(
                new Error(ErrorCodes.InvalidFields, $"Invalid fields parameter: {request.Query.Fields}"));
        }

        request.Query.Search = request.Query.Search?.Trim().ToLower();
        string? pattern = LikePattern.Containing(request.Query.Search);

        SortMapping[] sortMappings = sortMappingProvider.GetMappings<ExciseNomenclatureResponse, TEntity>();

        IQueryable<ExciseNomenclatureResponse> queryable = dbContext
            .Set<TEntity>()
            .Where(pt =>
                pattern == null ||
                EF.Functions.Like(pt.DescriptionBg, pattern, LikePattern.Escape) ||
                EF.Functions.Like(pt.DescriptionEn, pattern, LikePattern.Escape)
            )
            .Where(en => request.Query.IsUsed == null || en.IsUsed == request.Query.IsUsed)
            .ApplySort(request.Query.Sort, sortMappings)
            .AsNoTracking()
            .ProjectToType<ExciseNomenclatureResponse>();

        PaginationResponse<ExpandoObject> response = new()
        {
            Page = request.Query.Page,
            PageSize = request.Query.PageSize,
            TotalCount = await queryable.CountAsync(cancellationToken),
            Items = dataShapingService.ShapeCollectionData(
                await queryable
                    .Skip((request.Query.Page - 1) * request.Query.PageSize)
                    .Take(request.Query.PageSize)
                    .ToListAsync(cancellationToken),
                request.Query.Fields)
        };

        return Result<PaginationResponse<ExpandoObject>>.Success(response);
    }
}
