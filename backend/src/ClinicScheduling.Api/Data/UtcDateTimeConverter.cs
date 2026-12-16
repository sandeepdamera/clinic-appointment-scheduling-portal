using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ClinicScheduling.Api.Data;

/// <summary>
/// All times are stored as UTC in datetime2 columns. SQL Server does not keep DateTimeKind, so mark values
/// read back as UTC; otherwise they serialize without a "Z" and browsers treat them as local time.
/// </summary>
public class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
    v => v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime(),
    v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
