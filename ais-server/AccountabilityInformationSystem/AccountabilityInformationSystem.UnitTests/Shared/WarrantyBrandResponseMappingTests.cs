using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;
using AccountabilityInformationSystem.Api.Features.Family.WarrantyBrands.Shared;
using Mapster;

namespace AccountabilityInformationSystem.UnitTests.Shared;

/// <summary>AIS-063: mapping a brand must never carry the private warranty records along.</summary>
public sealed class WarrantyBrandResponseMappingTests
{
    [Fact]
    public void Adapt_LeavesWarrantiesEmpty_EvenWhenTheRecordsAreLoaded()
    {
        WarrantyBrand brand = new() { Id = "wb_1", Name = "Acme", Logo = "logo.png" };
        brand.WarrantyRecords.Add(new WarrantyRecord { Id = "wr_1", Model = "Private TV" });

        WarrantyBrandResponse response = brand.Adapt<WarrantyBrandResponse>();

        Assert.Equal("Acme", response.Name);
        Assert.Equal("logo.png", response.Logo);
        Assert.Empty(response.Warranties);
    }
}
