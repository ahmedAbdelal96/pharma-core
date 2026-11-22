namespace PharmaCore.Api.Common.Logging;

public sealed record StructuredLogRecord(
    DateTimeOffset TimestampUtc,
    string Level,
    string Category,
    int EventId,
    string Message,
    string? ExceptionType,
    string? ExceptionMessage,
    IReadOnlyDictionary<string, string> Properties);

internal static class StructuredLogRecordFactory
{
    private static readonly HashSet<string> SensitiveKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "password", "pwd", "token", "secret", "authorization", "cookie", "connectionstring", "connection_string", "apikey", "api_key", "body"
    };

    public static StructuredLogRecord Create<TState>(
        string category,
        LogLevel level,
        EventId eventId,
        TState state,
        Func<TState, Exception?, string> formatter,
        Exception? exception)
    {
        var properties = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (state is IEnumerable<KeyValuePair<string, object?>> values)
        {
            foreach (var pair in values)
            {
                if (string.Equals(pair.Key, "{OriginalFormat}", StringComparison.Ordinal)) continue;
                properties[pair.Key] = IsExceptionPayload(pair.Key)
                    ? CompactExceptionMessage(pair.Value?.ToString())
                    : Sanitize(pair.Key, pair.Value?.ToString());
            }
        }

        var message = CompactExceptionMessage(formatter(state, exception));
        return new StructuredLogRecord(
            DateTimeOffset.UtcNow,
            level.ToString(),
            category,
            eventId.Id,
            message,
            exception?.GetType().FullName,
            exception is null ? null : SanitizeMessage(exception.Message),
            properties);
    }

    public static string Sanitize(string key, string? value)
    {
        if (SensitiveKeys.Contains(key)) return "[REDACTED]";
        return SanitizeMessage(value ?? string.Empty);
    }

    public static string SanitizeMessage(string value)
    {
        var result = value;
        foreach (var key in new[] { "password", "pwd", "token", "secret", "connectionstring", "connection_string" })
        {
            result = System.Text.RegularExpressions.Regex.Replace(
                result,
                $"(?i)({System.Text.RegularExpressions.Regex.Escape(key)}\\s*[=:]\\s*)[^;\\s,]+",
                "$1[REDACTED]");
        }

        return result;
    }

    private static bool IsExceptionPayload(string key)
        => key.Equals("error", StringComparison.OrdinalIgnoreCase)
            || key.Equals("exception", StringComparison.OrdinalIgnoreCase)
            || key.Equals("stackTrace", StringComparison.OrdinalIgnoreCase)
            || key.Equals("stack_trace", StringComparison.OrdinalIgnoreCase);

    private static string CompactExceptionMessage(string? value)
    {
        var result = SanitizeMessage(value ?? string.Empty);
        var stackStart = result.IndexOf("\r\n   at", StringComparison.Ordinal);
        if (stackStart < 0) stackStart = result.IndexOf("\n   at", StringComparison.Ordinal);
        if (stackStart >= 0) result = result[..stackStart];
        var dataStart = result.IndexOf("\r\n  Exception data:", StringComparison.Ordinal);
        if (dataStart < 0) dataStart = result.IndexOf("\n  Exception data:", StringComparison.Ordinal);
        if (dataStart >= 0) result = result[..dataStart];
        return result.Length <= 1_000 ? result : result[..1_000];
    }
}
