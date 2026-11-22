using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Logging.Console;

namespace PharmaCore.Api.Common.Logging;

public sealed class PharmaCoreConsoleFormatter : ConsoleFormatter
{
    private const string Reset = "\u001b[0m";
    private const string Gray = "\u001b[90m";
    private const string White = "\u001b[37m";
    private const string Blue = "\u001b[94m";
    private const string Cyan = "\u001b[36m";
    private const string Yellow = "\u001b[33m";
    private const string Red = "\u001b[31m";
    private const string BrightRed = "\u001b[91m";
    private const string Green = "\u001b[32m";

    private static readonly HashSet<string> RequestProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        "Method", "Path", "StatusCode", "DurationMs", "CorrelationId", "UserId", "{OriginalFormat}"
    };

    public const string FormatterName = "pharmacore";

    public PharmaCoreConsoleFormatter() : base(FormatterName)
    {
    }

    public override void Write<TState>(in LogEntry<TState> logEntry, IExternalScopeProvider? scopeProvider, TextWriter textWriter)
    {
        if (logEntry.Formatter is null) return;

        var record = StructuredLogRecordFactory.Create(
            logEntry.Category,
            logEntry.LogLevel,
            logEntry.EventId,
            logEntry.State,
            logEntry.Formatter,
            logEntry.Exception);

        var useColor = !Console.IsOutputRedirected;
        WritePart(textWriter, record.TimestampUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture), Gray, useColor);
        textWriter.Write(" ");
        WritePart(textWriter, LevelCode(logEntry.LogLevel), LevelColor(logEntry.LogLevel), useColor);
        textWriter.Write(" ");
        WritePart(textWriter, $"[{Clean(record.Category)}]", Blue, useColor);
        textWriter.Write(" ");

        if (record.EventId == 1001 && TryWriteRequestCompletion(textWriter, record, useColor))
        {
            textWriter.WriteLine();
            return;
        }

        WritePart(textWriter, Clean(record.Message), White, useColor);

        foreach (var property in record.Properties)
        {
            if (RequestProperties.Contains(property.Key)) continue;

            textWriter.Write(" ");
            WritePart(textWriter, "|", Gray, useColor);
            textWriter.Write(" ");
            WritePart(textWriter, $"{Clean(property.Key)}={Clean(property.Value)}", Gray, useColor);
        }

        if (!string.IsNullOrWhiteSpace(record.ExceptionMessage))
        {
            textWriter.Write(" ");
            WritePart(textWriter, "| exception=", Red, useColor);
            WritePart(textWriter, Clean(record.ExceptionType), Red, useColor);
            textWriter.Write(": ");
            WritePart(textWriter, Clean(record.ExceptionMessage), Red, useColor);
        }

        textWriter.WriteLine();
    }

    private static bool TryWriteRequestCompletion(TextWriter textWriter, StructuredLogRecord record, bool useColor)
    {
        if (!TryGetProperty(record, "Method", out var method)
            || !TryGetProperty(record, "Path", out var path)
            || !TryGetProperty(record, "StatusCode", out var statusCodeText))
        {
            return false;
        }

        WritePart(textWriter, Clean(method), Cyan, useColor);
        textWriter.Write(" ");
        WritePart(textWriter, Clean(path), Blue, useColor);
        textWriter.Write(" -> ");

        if (int.TryParse(statusCodeText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var statusCode))
        {
            WritePart(textWriter, statusCode.ToString(CultureInfo.InvariantCulture), StatusColor(statusCode), useColor);
        }
        else
        {
            WritePart(textWriter, Clean(statusCodeText), Yellow, useColor);
        }

        if (TryGetProperty(record, "DurationMs", out var durationMs))
        {
            textWriter.Write(" in ");
            WritePart(textWriter, Clean(durationMs), Gray, useColor);
            textWriter.Write(" ms");
        }

        if (TryGetProperty(record, "CorrelationId", out var correlationId))
        {
            textWriter.Write(" ");
            WritePart(textWriter, "| trace=", Gray, useColor);
            WritePart(textWriter, Clean(correlationId), Gray, useColor);
        }

        if (TryGetProperty(record, "UserId", out var userId))
        {
            textWriter.Write(" ");
            WritePart(textWriter, "| user=", Gray, useColor);
            WritePart(textWriter, Clean(userId), Gray, useColor);
        }

        return true;
    }

    private static bool TryGetProperty(StructuredLogRecord record, string key, out string value)
    {
        if (record.Properties.TryGetValue(key, out value!)) return true;

        var property = record.Properties.FirstOrDefault(pair => string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrEmpty(property.Key))
        {
            value = property.Value;
            return true;
        }

        value = string.Empty;
        return false;
    }

    private static void WritePart(TextWriter textWriter, string? value, string color, bool useColor)
    {
        if (useColor) textWriter.Write(color);
        textWriter.Write(value ?? string.Empty);
        if (useColor) textWriter.Write(Reset);
    }

    private static string Clean(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;

        var buffer = new System.Text.StringBuilder(Math.Min(value.Length, 1_200));
        foreach (var character in value)
        {
            if (character is '\r' or '\n')
            {
                buffer.Append(' ');
            }
            else if (!char.IsControl(character))
            {
                buffer.Append(character);
            }

            if (buffer.Length == 1_200) break;
        }

        return buffer.ToString().Trim();
    }

    private static string LevelCode(LogLevel level)
        => level switch
        {
            LogLevel.Critical => "CRT",
            LogLevel.Error => "ERR",
            LogLevel.Warning => "WRN",
            LogLevel.Debug => "DBG",
            LogLevel.Trace => "TRC",
            _ => "INF"
        };

    private static string LevelColor(LogLevel level)
        => level switch
        {
            LogLevel.Critical => BrightRed,
            LogLevel.Error => Red,
            LogLevel.Warning => Yellow,
            LogLevel.Debug or LogLevel.Trace => Gray,
            _ => White
        };

    private static string StatusColor(int statusCode)
        => statusCode switch
        {
            >= 500 => Red,
            >= 400 => Yellow,
            >= 300 => Cyan,
            >= 200 => Green,
            _ => Gray
        };
}
