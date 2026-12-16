namespace PharmaCore.Api.Modules.Reports.Entities;

public sealed class UserReportPreferences
{
    public Guid UserId { get; set; }
    public required string PreferencesJson { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
