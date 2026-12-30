using AccountabilityInformationSystem.Api.Shared.Services.Clocking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace AccountabilityInformationSystem.Api.Infrastructure.Data.Configurations;

/// <summary>
/// Every date-time column holds UTC, but SQL Server does not keep that fact. This marks the values as UTC when they
/// are read, so the API returns them with a Z and a browser can show them in local time (AIS-078).
/// </summary>
public sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    value => UtcTime.From(value),
    value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
