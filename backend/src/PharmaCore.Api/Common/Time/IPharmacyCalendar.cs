namespace PharmaCore.Api.Common.Time;

public interface IPharmacyCalendar
{
    string TimeZoneId { get; }
    string PostgreSqlTimeZoneId { get; }
    DateOnly GetBusinessDate(DateTimeOffset instant);
    DateTimeOffset GetStartOfBusinessDateUtc(DateOnly date);
}
