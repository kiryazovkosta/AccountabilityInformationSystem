using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Domain.Entities.Identity;
using AccountabilityInformationSystem.Api.Features.Family.WarrantyBrands.Shared;
using AccountabilityInformationSystem.Api.Features.Family.WarrantyRecords.Shared;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Shared.Services.UserContexting;
using Microsoft.EntityFrameworkCore;

namespace AccountabilityInformationSystem.Api.Features.Family.WarrantyBrands.GetAll;

public sealed class GetWarrantyBrandsRequestHandler(ApplicationDbContext dbContext, UserContext userContext)
{
    public async Task<Result<WarrantyBrandsCollectionResponse>> Handle(
        GetWarrantyBrandsRequest request,
        CancellationToken cancellationToken)
    {
        _ = request;

        User? user = await userContext.GetUserAsync(cancellationToken);
        if (user is null)
        {
            return Result<WarrantyBrandsCollectionResponse>.Failure(
                new Error("User", "Non existing or unauthorized user!"),
                ResultFailureType.Unauthorized);
        }

        List<WarrantyBrandResponse> items = await dbContext.WarrantyBrands
            .AsNoTracking()
            .OrderBy(brand => brand.Name)
            .Select(brand => new WarrantyBrandResponse
            {
                Id = brand.Id,
                Name = brand.Name,
                Logo = brand.Logo,
                Warranties = dbContext.WarrantyRecords
                    .OwnedBy(user.Id)
                    .Where(record => record.WarrantyBrandId == brand.Id)
                    .OrderBy(record => record.Model)
                    .Select(record => record.Model)
                    .ToList(),
            })
            .ToListAsync(cancellationToken);

        return Result<WarrantyBrandsCollectionResponse>.Success(new WarrantyBrandsCollectionResponse
        {
            Items = items,
        });
    }
}
