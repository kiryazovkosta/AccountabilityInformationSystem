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

        // Duration 0 makes EndDate the purchase date itself. With AddMonths(-1) the test failed on
        // the 31st: Dec 31 minus a month is Nov 30, and Nov 30 plus a month is Dec 30, not Dec 31.
        WarrantyRecord endsToday = new() { PurchaseDate = today, Duration = 0 };
        WarrantyRecord endedYesterday = new() { PurchaseDate = today.AddDays(-1), Duration = 0 };

        Assert.Equal(today, WarrantyRecord.Today());
        Assert.Equal(WarrantyStatus.Active, endsToday.Status);
        Assert.Equal(WarrantyStatus.Deactive, endedYesterday.Status);
    }
}
