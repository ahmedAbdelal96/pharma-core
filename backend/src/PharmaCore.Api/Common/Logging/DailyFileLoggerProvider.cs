using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.Options;

namespace PharmaCore.Api.Common.Logging;

public sealed class DailyFileLoggerProvider : ILoggerProvider
{
    private readonly LoggingFileOptions options;
    private readonly Channel<StructuredLogRecord> channel = Channel.CreateBounded<StructuredLogRecord>(new BoundedChannelOptions(5_000)
    {
        FullMode = BoundedChannelFullMode.DropOldest,
        SingleReader = true,
        SingleWriter = false
    });
    private readonly CancellationTokenSource shutdown = new();
    private readonly Task writerTask;
    private readonly string directory;
    private readonly TimeZoneInfo timeZone;

    public DailyFileLoggerProvider(IOptions<LoggingFileOptions> options, IHostEnvironment environment)
    {
        this.options = options.Value;
        directory = Path.IsPathRooted(this.options.Directory)
            ? this.options.Directory
            : Path.Combine(environment.ContentRootPath, this.options.Directory);
        timeZone = ResolveTimeZone(this.options.TimeZoneId);
        writerTask = this.options.Enabled ? Task.Run(WriteLoopAsync) : Task.CompletedTask;
    }

    public ILogger CreateLogger(string categoryName) => new DailyFileLogger(categoryName, this);

    internal void Enqueue(StructuredLogRecord record)
    {
        if (options.Enabled) channel.Writer.TryWrite(record);
    }

    internal string GetFilePath(DateOnly date) => Path.Combine(directory, $"pharmacore-{date:yyyy-MM-dd}.jsonl");

    public void Dispose()
    {
        channel.Writer.TryComplete();
        if (!writerTask.IsCompleted && !writerTask.Wait(TimeSpan.FromSeconds(3))) shutdown.Cancel();
        shutdown.Dispose();
    }

    private async Task WriteLoopAsync()
    {
        StreamWriter? writer = null;
        DateOnly? openDate = null;
        try
        {
            await foreach (var record in channel.Reader.ReadAllAsync(shutdown.Token))
            {
                try
                {
                    var localDate = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(record.TimestampUtc, timeZone).DateTime);
                    if (openDate != localDate)
                    {
                        if (writer is not null) await writer.DisposeAsync();
                        Directory.CreateDirectory(directory);
                        writer = new StreamWriter(new FileStream(GetFilePath(localDate), FileMode.Append, FileAccess.Write, FileShare.ReadWrite), new System.Text.UTF8Encoding(false)) { AutoFlush = true };
                        openDate = localDate;
                        DeleteExpiredFiles(localDate);
                    }

                    await writer!.WriteLineAsync(JsonSerializer.Serialize(record, JsonOptions));
                }
                catch
                {
                    // Logging failures must never take the API down or recursively log themselves.
                }
            }
        }
        catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
        {
        }
        finally
        {
            if (writer is not null) await writer.DisposeAsync();
        }
    }

    private void DeleteExpiredFiles(DateOnly currentDate)
    {
        var retentionDays = Math.Clamp(options.RetentionDays, 1, 3650);
        foreach (var file in Directory.EnumerateFiles(directory, "pharmacore-*.jsonl"))
        {
            var name = Path.GetFileNameWithoutExtension(file).Replace("pharmacore-", string.Empty, StringComparison.Ordinal);
            if (DateOnly.TryParseExact(name, "yyyy-MM-dd", out var fileDate) && currentDate.DayNumber - fileDate.DayNumber > retentionDays)
            {
                try { File.Delete(file); } catch { }
            }
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static TimeZoneInfo ResolveTimeZone(string configured)
    {
        try { return TimeZoneInfo.FindSystemTimeZoneById(configured); }
        catch { return TimeZoneInfo.Utc; }
    }
}

internal sealed class DailyFileLogger(string categoryName, DailyFileLoggerProvider provider) : ILogger
{
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => NullScope.Instance;

    public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (IsEnabled(logLevel)) provider.Enqueue(StructuredLogRecordFactory.Create(categoryName, logLevel, eventId, state, formatter, exception));
    }

    private sealed class NullScope : IDisposable
    {
        public static NullScope Instance { get; } = new();
        public void Dispose() { }
    }
}
