using System.Text;
using System.Text.Json;
using __RootNamespace__.Common.Errors;

namespace __RootNamespace__.Common.Pagination;

public sealed record SortSpec(string Column, SortOrder Direction);

/// <summary>
/// Maps the public sortBy value to a real column through a WHITELIST. Never pass user input to ORDER BY:
/// it is an injection vector and lets callers sort by unindexed columns. Repositories must add a unique
/// tie-breaker (e.g. id) after this, otherwise pages can repeat or skip rows.
/// </summary>
public static class SortResolver
{
    public static SortSpec Resolve(string? requested, SortOrder direction, IReadOnlyDictionary<string, string> allowed, string fallbackKey)
    {
        var key = requested ?? fallbackKey;
        if (!allowed.TryGetValue(key, out var column))
        {
            throw new InvalidInputException(
            [
                new FieldError("sortBy", "invalid_sort", $"sortBy must be one of: {string.Join(", ", allowed.Keys)}"),
            ]);
        }

        return new SortSpec(column, direction);
    }
}

/// <summary>Opaque cursor for keyset pagination: base64url(JSON). Clients treat it as a black box.</summary>
public static class CursorCodec
{
    public static string Encode(IReadOnlyDictionary<string, object?> payload) =>
        Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload))).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static JsonElement Decode(string cursor)
    {
        try
        {
            var padded = cursor.Replace('-', '+').Replace('_', '/');
            padded = padded.PadRight(padded.Length + (4 - padded.Length % 4) % 4, '=');
            using var doc = JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(padded)));
            if (doc.RootElement.ValueKind != JsonValueKind.Object) throw new FormatException();
            return doc.RootElement.Clone();
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            throw new InvalidInputException([new FieldError("cursor", "invalid_cursor", "cursor is malformed")]);
        }
    }
}
