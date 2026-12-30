namespace AccountabilityInformationSystem.Api.Shared.Services.Clocking;

public static class UtcTime
{
    /// <summary>
    /// The same moment in UTC. A time without a zone is read as UTC (decided for AIS-078), so 12:00+02:00, 10:00Z and
    /// 10:00 are one and the same.
    /// </summary>
    public static DateTime From(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
