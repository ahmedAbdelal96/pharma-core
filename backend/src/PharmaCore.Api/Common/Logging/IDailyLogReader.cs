using PharmaCore.Api.Common.Pagination;

namespace PharmaCore.Api.Common.Logging;

public interface IDailyLogReader
{
    DateOnly CurrentDate { get; }

    Task<DailyLogQueryResult> QueryAsync(DateOnly date, string? level, string? search, PageRequest pageRequest, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DailyLogDay>> GetDaysAsync(CancellationToken cancellationToken = default);
}

public sealed record DailyLogQueryResult(
    PagedResult<DailyLogItem> Page,
    DailyLogSummary Summary,
    DateOnly Date);

public sealed record DailyLogItem(
    string Id,
    DateTimeOffset TimestampUtc,
    string Level,
    string Category,
    int EventId,
    string Message,
    string? ExceptionType,
    string? ExceptionMessage,
    IReadOnlyDictionary<string, string> Properties);

public sealed record DailyLogSummary(
    int Total,
    int Information,
    int Warning,
    int Error,
    int Critical,
    int Other);

public sealed record DailyLogDay(DateOnly Date, int EntryCount);
