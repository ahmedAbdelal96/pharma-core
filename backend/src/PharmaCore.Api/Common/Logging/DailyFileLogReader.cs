using System.Text.Json;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Pagination;

namespace PharmaCore.Api.Common.Logging;

public sealed class DailyFileLogReader(
    IOptions<LoggingFileOptions> options,
    IHostEnvironment environment) : IDailyLogReader
{
    private readonly LoggingFileOptions settings = options.Value;
    private readonly string directory = Path.IsPathRooted(options.Value.Directory)
        ? options.Value.Directory
        : Path.Combine(environment.ContentRootPath, options.Value.Directory);
    private readonly TimeZoneInfo timeZone = ResolveTimeZone(options.Value.TimeZoneId);

    public DateOnly CurrentDate => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, timeZone).DateTime);

    public async Task<DailyLogQueryResult> QueryAsync(
        DateOnly date,
        string? level,
        string? search,
        PageRequest pageRequest,
        CancellationToken cancellationToken = default)
    {
        var records = await ReadAsync(date, cancellationToken);
        var summary = CreateSummary(records);
        var normalizedLevel = string.IsNullOrWhiteSpace(level) ? null : level.Trim();
        if (normalizedLevel is not null)
        {
            records = records.Where(item => string.Equals(item.Level, normalizedLevel, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        var normalizedSearch = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if (normalizedSearch is not null)
        {
            records = records.Where(item =>
                item.Message.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase)
                || item.Category.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase)
                || item.Properties.Values.Any(value => value.Contains(normalizedSearch, StringComparison.OrdinalIgnoreCase))).ToList();
        }

        var ordered = records.OrderByDescending(item => item.TimestampUtc).ThenByDescending(item => item.Id, StringComparer.Ordinal).ToList();
        var page = new PagedResult<DailyLogItem>(ordered.Skip(pageRequest.Skip).Take(pageRequest.PageSize).ToList(), pageRequest.Page, pageRequest.PageSize, ordered.Count);
        return new DailyLogQueryResult(page, summary, date);
    }

    public async Task<IReadOnlyList<DailyLogDay>> GetDaysAsync(CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(directory)) return [];
        var days = new List<DailyLogDay>();
        foreach (var file in Directory.EnumerateFiles(directory, "pharmacore-*.jsonl"))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!TryParseDate(file, out var date)) continue;
            var count = await CountLinesAsync(file, cancellationToken);
            days.Add(new DailyLogDay(date, count));
        }

        return days.OrderByDescending(item => item.Date).ToList();
    }

    private async Task<List<DailyLogItem>> ReadAsync(DateOnly date, CancellationToken cancellationToken)
    {
        var file = Path.Combine(directory, $"pharmacore-{date:yyyy-MM-dd}.jsonl");
        if (!File.Exists(file)) return [];

        var records = new List<DailyLogItem>();
        var lineNumber = 0;
        await using var stream = OpenSharedReadStream(file);
        using var reader = new StreamReader(stream);
        string? line;
        while ((line = await reader.ReadLineAsync(cancellationToken)) is not null)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            try
            {
                var stored = JsonSerializer.Deserialize<StoredLogRecord>(line, JsonOptions);
                if (stored is null) continue;
                records.Add(new DailyLogItem(
                    $"{date:yyyy-MM-dd}:{lineNumber}",
                    stored.TimestampUtc,
                    stored.Level,
                    stored.Category,
                    stored.EventId,
                    stored.Message,
                    stored.ExceptionType,
                    stored.ExceptionMessage,
                    stored.Properties ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)));
            }
            catch (JsonException)
            {
                // A partially written line must not hide the rest of the daily file.
            }
        }

        var maxEntries = Math.Clamp(settings.MaxEntriesPerDay, 1_000, 1_000_000);
        return records.Count <= maxEntries ? records : records.Skip(records.Count - maxEntries).ToList();
    }

    private static async Task<int> CountLinesAsync(string file, CancellationToken cancellationToken)
    {
        await using var stream = OpenSharedReadStream(file);
        using var reader = new StreamReader(stream);
        var count = 0;
        while (await reader.ReadLineAsync(cancellationToken) is not null) count++;
        return count;
    }

    private static FileStream OpenSharedReadStream(string file)
        => new(file, new FileStreamOptions
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.ReadWrite,
            Options = FileOptions.Asynchronous | FileOptions.SequentialScan
        });

    private static DailyLogSummary CreateSummary(IEnumerable<DailyLogItem> records)
    {
        var list = records.ToList();
        return new DailyLogSummary(
            list.Count,
            list.Count(item => string.Equals(item.Level, "Information", StringComparison.OrdinalIgnoreCase)),
            list.Count(item => string.Equals(item.Level, "Warning", StringComparison.OrdinalIgnoreCase)),
            list.Count(item => string.Equals(item.Level, "Error", StringComparison.OrdinalIgnoreCase)),
            list.Count(item => string.Equals(item.Level, "Critical", StringComparison.OrdinalIgnoreCase)),
            list.Count(item => item.Level is not ("Information" or "Warning" or "Error" or "Critical")));
    }

    private static bool TryParseDate(string file, out DateOnly date)
    {
        var name = Path.GetFileNameWithoutExtension(file).Replace("pharmacore-", string.Empty, StringComparison.Ordinal);
        return DateOnly.TryParseExact(name, "yyyy-MM-dd", out date);
    }

    private static TimeZoneInfo ResolveTimeZone(string configured)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(configured); }
        catch { return TimeZoneInfo.Utc; }
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private sealed record StoredLogRecord(
        DateTimeOffset TimestampUtc,
        string Level,
        string Category,
        int EventId,
        string Message,
        string? ExceptionType,
        string? ExceptionMessage,
        Dictionary<string, string>? Properties);
}
