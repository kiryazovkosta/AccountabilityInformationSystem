using AccountabilityInformationSystem.Api.Domain.Entities.Abstraction;
using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;
using AccountabilityInformationSystem.Api.Features.Family.WarrantyBrands.Shared;
using AccountabilityInformationSystem.Api.Infrastructure.Data;
using AccountabilityInformationSystem.Api.Settings;
using AccountabilityInformationSystem.Api.Shared.Services.UserContexting;
using Mapster;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AccountabilityInformationSystem.Api.Features.Family.WarrantyBrands.Create;

public sealed class CreateWarrantyBrandRequestHandler(
    ApplicationDbContext dbContext,
    UserContext userContext,
    IOptions<UserLimitsOptions> limits)
{
    public async Task<Result<WarrantyBrandResponse>> Handle(
        CreateWarrantyBrandRequest request, 
        CancellationToken cancellationToken)
    {
        bool alreadyExists = await dbContext.WarrantyBrands.AnyAsync(rb => rb.Name  == request.Name, cancellationToken);
        if (alreadyExists)
        {
            return Result<WarrantyBrandResponse>.Failure(
                new Error("Name", "WarrantyBrand with the same name already exists!"),
                ResultFailureType.Conflict);
        }

        // AIS-071: everybody sees the brands and only an administrator can delete one.
        string? username = (await userContext.GetUserAsync(cancellationToken))?.Username;
        int added = await dbContext.WarrantyBrands.CountAsync(b => b.CreatedBy == username, cancellationToken);
        if (added >= limits.Value.MaxWarrantyBrands)
        {
            return Result<WarrantyBrandResponse>.Failure(
                new Error("Name", $"You can add at most {limits.Value.MaxWarrantyBrands} brands."),
                ResultFailureType.Conflict);
        }

        WarrantyBrand warrantyBrand = request.Adapt<WarrantyBrand>();
        await dbContext.WarrantyBrands.AddAsync(warrantyBrand, cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);
        WarrantyBrandResponse response = warrantyBrand.Adapt<WarrantyBrandResponse>();
        return Result<WarrantyBrandResponse>.Success(response, ResultSuccessType.Created);
    }
}
