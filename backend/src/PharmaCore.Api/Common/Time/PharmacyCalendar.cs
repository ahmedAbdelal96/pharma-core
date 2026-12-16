using Microsoft.Extensions.Options;

namespace PharmaCore.Api.Common.Time;

public sealed class PharmacyCalendar : IPharmacyCalendar
{
    private readonly TimeZoneInfo timeZone;

    public PharmacyCalendar(IOptions<PharmacyTimeOptions> options)
    {
        var configuredId = options.Value.TimeZoneId?.Trim();
        if (string.IsNullOrWhiteSpace(configuredId))
            throw new InvalidOperationException("PharmacyTime:TimeZoneId must be configured.");

        try
        {
            timeZone = TimeZoneInfo.FindSystemTimeZoneById(configuredId);
        }
        catch (TimeZoneNotFoundException exception)
        {
            throw new InvalidOperationException($"PharmacyTime:TimeZoneId '{configuredId}' is not recognized by this host.", exception);
        }

        TimeZoneId = timeZone.Id;
        PostgreSqlTimeZoneId = TimeZoneInfo.TryConvertWindowsIdToIanaId(timeZone.Id, out var ianaId)
            ? ianaId
            : timeZone.Id;
    }

    public string TimeZoneId { get; }
    public string PostgreSqlTimeZoneId { get; }

    public DateOnly GetBusinessDate(DateTimeOffset instant)
        => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(instant, timeZone).DateTime);

    public DateTimeOffset GetStartOfBusinessDateUtc(DateOnly date)
    {
        var local = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        var skippedMinutes = 0;
        while (timeZone.IsInvalidTime(local) && skippedMinutes++ < 24 * 60)
            local = local.AddMinutes(1);
        if (timeZone.IsInvalidTime(local))
            throw new InvalidOperationException($"The start of business date {date:yyyy-MM-dd} is invalid in '{TimeZoneId}'.");

        var offset = timeZone.IsAmbiguousTime(local)
            ? timeZone.GetAmbiguousTimeOffsets(local).Max()
            : timeZone.GetUtcOffset(local);
        return new DateTimeOffset(local, offset).ToUniversalTime();
    }
}
