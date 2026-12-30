using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;
using AccountabilityInformationSystem.Api.Shared.Services.Mapping;

namespace AccountabilityInformationSystem.Api.Features.Family.WarrantyBrands.Shared;

public sealed record WarrantyBrandResponse : IMapFrom<WarrantyBrand>
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string? Logo { get; init; }

    /// <summary>
    /// Models of the signed-in user's own warranties of this brand. Brands are shared but warranty records are private,
    /// so this is never mapped from the entity (AIS-063): only a handler that knows the user may fill it.
    /// </summary>
    public List<string> Warranties { get; init; } = [];
}
