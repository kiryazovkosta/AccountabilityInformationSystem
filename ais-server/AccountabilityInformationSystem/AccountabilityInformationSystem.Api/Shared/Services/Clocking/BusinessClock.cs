using AccountabilityInformationSystem.Api.Domain.Entities.Family.Warranty;

namespace AccountabilityInformationSystem.Api.Shared.Services.Clocking;

/// <summary>Today's date where the business runs, not on the server (App Service runs in UTC).</summary>
public interface IBusinessClock
{
    DateOnly Today { get; }

    /// <summary>The business date at a moment given in UTC.</summary>
    DateOnly DateOf(DateTime utc);
}

public sealed class BusinessClock(TimeProvider timeProvider, TimeZoneInfo timeZone) : IBusinessClock
{
    /// <summary>Used when the <c>App:TimeZone</c> setting is missing.</summary>
    public const string DefaultTimeZoneId = "Europe/Sofia";

    public TimeZoneInfo TimeZone { get; } = timeZone;

    public DateOnly Today => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), TimeZone).DateTime);

    public DateOnly DateOf(DateTime utc) => DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(UtcTime.From(utc), TimeZone));

    /// <summary>
    /// Finds <paramref name="timeZoneId"/> (IANA or Windows id) on this machine. Windows without
    /// ICU knows only Windows ids, so an IANA id is converted before the second try.
    /// </summary>
    public static TimeZoneInfo FindTimeZone(string? timeZoneId)
    {
        string id = string.IsNullOrWhiteSpace(timeZoneId) ? DefaultTimeZoneId : timeZoneId.Trim();
        if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out TimeZoneInfo? zone))
        {
            return zone;
        }

        if (TimeZoneInfo.TryConvertIanaIdToWindowsId(id, out string? windowsId)
            && TimeZoneInfo.TryFindSystemTimeZoneById(windowsId, out zone))
        {
            return zone;
        }

        throw new InvalidOperationException($"Time zone '{id}' (App:TimeZone) is not known on this machine.");
    }
}

internal static class BusinessClockExtensions
{
    public static IServiceCollection AddBusinessClock(this IServiceCollection services, IConfiguration configuration)
    {
        string? configured = configuration["App:TimeZone"];
        services.AddSingleton<IBusinessClock>(sp =>
        {
            TimeZoneInfo zone;
            try
            {
                zone = BusinessClock.FindTimeZone(configured);
            }
            catch (InvalidOperationException ex)
            {
                // A wrong setting must not take the API down; dates are then a few hours off at most.
                zone = TimeZoneInfo.Utc;
                sp.GetRequiredService<ILoggerFactory>().CreateLogger<BusinessClock>()
                    .LogWarning(ex, "Falling back to UTC for business dates.");
            }

            return new BusinessClock(sp.GetRequiredService<TimeProvider>(), zone);
        });
        return services;
    }

    /// <summary>
    /// <see cref="WarrantyRecord.Status"/> is computed on the entity, where DI cannot reach, so give
    /// it the app's clock once at startup.
    /// </summary>
    public static WebApplication UseBusinessClockForWarranties(this WebApplication app)
    {
        IBusinessClock clock = app.Services.GetRequiredService<IBusinessClock>();
        WarrantyRecord.Today = () => clock.Today;
        return app;
    }
}
