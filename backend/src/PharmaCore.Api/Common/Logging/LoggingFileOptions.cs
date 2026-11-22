namespace PharmaCore.Api.Common.Logging;

public sealed class LoggingFileOptions
{
    public const string SectionName = "Logging:File";

    public bool Enabled { get; set; } = true;

    public string Directory { get; set; } = "logs";

    public int RetentionDays { get; set; } = 30;

    public int MaxEntriesPerDay { get; set; } = 100_000;

    public string TimeZoneId { get; set; } = "Egypt Standard Time";
}
