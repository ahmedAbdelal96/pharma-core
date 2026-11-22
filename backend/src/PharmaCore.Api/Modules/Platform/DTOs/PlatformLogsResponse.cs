namespace PharmaCore.Api.Modules.Platform.DTOs;

public sealed record PlatformLogsResponse(
    IReadOnlyList<PlatformLogResponse> Items,
    int Page,
    int PageSize,
    int TotalCount,
    int TotalPages,
    PlatformLogSummaryResponse Summary,
    string Date);

public sealed record PlatformLogSummaryResponse(
    int Total,
    int Information,
    int Warning,
    int Error,
    int Critical,
    int Other);

public sealed record PlatformLogDayResponse(string Date, int EntryCount);
