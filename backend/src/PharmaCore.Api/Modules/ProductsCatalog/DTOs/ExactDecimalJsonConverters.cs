using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;

namespace PharmaCore.Api.Modules.ProductsCatalog.DTOs;

/// <summary>
/// Frontend sends money/percent/factors as exact decimal text ("100", "20").
/// These converters accept JSON string or number on input without float loss.
/// </summary>
public sealed class ExactDecimalJsonConverter : JsonConverter<decimal>
{
    public override decimal Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Number) return reader.GetDecimal();
        if (reader.TokenType == JsonTokenType.String
            && decimal.TryParse(reader.GetString()?.Trim(), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value))
            return value;
        throw new JsonException("القيمة لازم تكون رقمًا عشريًا دقيقًا كنص أو رقم.");
    }

    public override void Write(Utf8JsonWriter writer, decimal value, JsonSerializerOptions options)
        => writer.WriteNumberValue(value);
}

public sealed class NullableExactDecimalJsonConverter : JsonConverter<decimal?>
{
    public override decimal? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return null;
        if (reader.TokenType == JsonTokenType.Number) return reader.GetDecimal();
        if (reader.TokenType == JsonTokenType.String)
        {
            var text = reader.GetString()?.Trim();
            if (string.IsNullOrEmpty(text)) return null;
            if (decimal.TryParse(text, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var value))
                return value;
        }
        throw new JsonException("القيمة لازم تكون رقمًا عشريًا دقيقًا كنص أو رقم أو فارغة.");
    }

    public override void Write(Utf8JsonWriter writer, decimal? value, JsonSerializerOptions options)
    {
        if (value.HasValue) writer.WriteNumberValue(value.Value);
        else writer.WriteNullValue();
    }
}

/// <summary>
/// Frontend price-kind contract is Manual|Derived. Manual means Base on the
/// full unit and ManualFixed on a smaller unit; the service resolves by level.
/// Backend names Base|ManualFixed are also accepted.
/// </summary>
public sealed class SalePriceKindAliasJsonConverter : JsonConverter<SalePriceKind?>
{
    public override SalePriceKind? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.Null) return null;
        var text = reader.GetString()?.Trim();
        return text?.ToLowerInvariant() switch
        {
            null or "" => null,
            "manual" or "manualfixed" => SalePriceKind.ManualFixed,
            "base" => SalePriceKind.Base,
            "derived" => SalePriceKind.Derived,
            _ => throw new JsonException("نوع السعر لازم يكون Manual أو Derived.")
        };
    }

    public override void Write(Utf8JsonWriter writer, SalePriceKind? value, JsonSerializerOptions options)
    {
        if (value.HasValue) writer.WriteStringValue(PriceKindText(value.Value));
        else writer.WriteNullValue();
    }

    public static string PriceKindText(SalePriceKind kind)
        => kind == SalePriceKind.Derived ? "Derived" : "Manual";
}
