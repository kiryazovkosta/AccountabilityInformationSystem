using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;
using AccountabilityInformationSystem.Api.Shared.Services.Clocking;
using AccountabilityInformationSystem.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace AccountabilityInformationSystem.IntegrationTests.Features.Family;

/// <summary>AIS-032: warranty status uses the business date (Europe/Sofia), not the server's date.</summary>
[Collection(AisWithAutoEmailConfirmIntegrationTestCollection.Name)]
public sealed class WarrantyStatusClockTests(AisWithAutoEmailConfirmWebApplicationFactory factory)
{
    [Fact]
    public void App_UsesSofiaTime()
    {
        BusinessClock clock = Assert.IsType<BusinessClock>(factory.Services.GetRequiredService<IBusinessClock>());

        DateTimeOffset now = DateTimeOffset.UtcNow;
        Assert.Equal(TimeZoneInfo.FindSystemTimeZoneById("Europe/Sofia").GetUtcOffset(now), clock.TimeZone.GetUtcOffset(now));
    }

    [Fact]
    public void WarrantyStatus_ReadsTheAppClock()
    {
        _ = factory.Services; // the host has started, so startup has wired the clock
        IBusinessClock clock = factory.Services.GetRequiredService<IBusinessClock>();
        DateOnly today = clock.Today;

        WarrantyRecord endsToday = new() { PurchaseDate = today.AddMonths(-1), Duration = 1 };
        WarrantyRecord endedYesterday = new() { PurchaseDate = today.AddDays(-1).AddMonths(-1), Duration = 1 };

        Assert.Equal(today, WarrantyRecord.Today());
        Assert.Equal(WarrantyStatus.Active, endsToday.Status);
        Assert.Equal(WarrantyStatus.Deactive, endedYesterday.Status);
    }
}
