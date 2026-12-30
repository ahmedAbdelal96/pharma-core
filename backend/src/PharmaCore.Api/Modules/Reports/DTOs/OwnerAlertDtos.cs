namespace PharmaCore.Api.Modules.Reports.DTOs;

public sealed record OwnerAlertItemResponse(
    string Id,
    string TitleAr,
    string DetailAr,
    string Severity,
    DateTimeOffset? OccurredAtUtc,
    string? Href);

public sealed record OwnerAlertSectionResponse(
    string Code,
    string TitleAr,
    int Count,
    string Severity,
    string SummaryAr,
    string Href,
    IReadOnlyList<OwnerAlertItemResponse> Items);

public sealed record OwnerAlertsResponse(
    DateOnly BusinessDate,
    string TimeZoneId,
    int TotalCount,
    int CriticalCount,
    int WarningCount,
    IReadOnlyList<OwnerAlertSectionResponse> Sections);
