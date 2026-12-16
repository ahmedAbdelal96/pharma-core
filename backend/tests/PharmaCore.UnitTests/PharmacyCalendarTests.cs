using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Time;

namespace PharmaCore.UnitTests;

public sealed class PharmacyCalendarTests
{
    [Fact]
    public void Africa_Cairo_business_date_changes_at_local_midnight_and_uses_local_day_boundaries()
    {
        var calendar = new PharmacyCalendar(Options.Create(new PharmacyTimeOptions { TimeZoneId = "Africa/Cairo" }));

        Assert.Equal(new DateOnly(2026, 12, 16), calendar.GetBusinessDate(new DateTimeOffset(2026, 12, 16, 21, 59, 59, TimeSpan.Zero)));
        Assert.Equal(new DateOnly(2026, 12, 17), calendar.GetBusinessDate(new DateTimeOffset(2026, 12, 16, 22, 0, 0, TimeSpan.Zero)));
        Assert.Equal(new DateTimeOffset(2026, 12, 16, 22, 0, 0, TimeSpan.Zero), calendar.GetStartOfBusinessDateUtc(new DateOnly(2026, 12, 17)));
        Assert.Equal("Africa/Cairo", calendar.PostgreSqlTimeZoneId);
    }

    [Fact]
    public void Windows_timezone_alias_is_usable_by_PostgreSql_as_Iana()
    {
        var calendar = new PharmacyCalendar(Options.Create(new PharmacyTimeOptions { TimeZoneId = "Egypt Standard Time" }));

        Assert.Equal("Africa/Cairo", calendar.PostgreSqlTimeZoneId);
        Assert.Equal(new DateOnly(2026, 12, 17), calendar.GetBusinessDate(new DateTimeOffset(2026, 12, 16, 22, 0, 0, TimeSpan.Zero)));
    }
}
