using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;

namespace PharmaCore.Api.Common.Logging;

public sealed class PharmaCoreConsoleFormatter : ConsoleFormatter
{
    public const string FormatterName = "pharmacore";

    public PharmaCoreConsoleFormatter() : base(FormatterName)
    {
    }

    public override void Write<TState>(in LogEntry<TState> logEntry, IExternalScopeProvider? scopeProvider, TextWriter textWriter)
    {
        if (logEntry.Formatter is null) return;
        var record = StructuredLogRecordFactory.Create(logEntry.Category, logEntry.LogLevel, logEntry.EventId, logEntry.State, logEntry.Formatter, logEntry.Exception);
        var json = JsonSerializer.Serialize(record, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        var color = logEntry.LogLevel switch
        {
            LogLevel.Critical or LogLevel.Error => "\u001b[31m",
            LogLevel.Warning => "\u001b[33m",
            LogLevel.Information => "\u001b[36m",
            LogLevel.Debug or LogLevel.Trace => "\u001b[90m",
            _ => string.Empty
        };
        textWriter.Write(color);
        textWriter.Write(json);
        if (color.Length > 0) textWriter.Write("\u001b[0m");
        textWriter.WriteLine();
    }
}
