using System.Globalization;
using System.Text;

namespace PharmaCore.Api.Modules.ProductsCatalog.Services;

public static class AlternativeMatching
{
    public static readonly IReadOnlyDictionary<string, string> DosageForms = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Tablet"] = "أقراص",
        ["Capsule"] = "كبسولات",
        ["Syrup"] = "شراب",
        ["Suspension"] = "معلق",
        ["Cream"] = "كريم",
        ["Ointment"] = "مرهم",
        ["Gel"] = "جل",
        ["Drops"] = "نقط",
        ["Injection"] = "حقن",
        ["Suppository"] = "لبوس",
        ["Inhaler"] = "بخاخ",
        ["Sachet"] = "أكياس فوارة/بودرة",
        ["Other"] = "شكل آخر موثق",
    };

    public static string NormalizeIngredient(string value)
    {
        var builder = new StringBuilder();
        var lastWasSpace = true;
        foreach (var ch in value.Trim().Normalize(NormalizationForm.FormC).ToLowerInvariant())
        {
            if (char.IsLetterOrDigit(ch))
            {
                builder.Append(ch);
                lastWasSpace = false;
            }
            else if (!lastWasSpace)
            {
                builder.Append(' ');
                lastWasSpace = true;
            }
        }
        return builder.ToString().Trim();
    }

    public static bool TryCanonicalStrength(decimal? value, string? unitCode, out string keyPart, out string? normalizedUnit)
    {
        keyPart = string.Empty;
        normalizedUnit = string.IsNullOrWhiteSpace(unitCode) ? null : unitCode.Trim().ToLowerInvariant();
        if (!value.HasValue || value.Value <= 0 || normalizedUnit is null) return false;
        var canonicalValue = value.Value;
        var canonicalUnit = normalizedUnit;
        switch (normalizedUnit)
        {
            case "g":
                canonicalValue *= 1000m;
                canonicalUnit = "mg";
                break;
            case "mcg":
            case "µg":
            case "ug":
                canonicalValue /= 1000m;
                canonicalUnit = "mg";
                break;
            case "mg":
                break;
            case "ml":
            case "iu":
            case "%":
                break;
            default:
                return false;
        }
        keyPart = $"{canonicalValue.ToString("0.######", CultureInfo.InvariantCulture)}|{canonicalUnit}";
        return true;
    }

    public static string MatchKey(string ingredientName, decimal? strengthValue, string? strengthUnitCode)
    {
        var ingredient = NormalizeIngredient(ingredientName);
        return TryCanonicalStrength(strengthValue, strengthUnitCode, out var strength, out _)
            ? $"{ingredient}|{strength}"
            : $"{ingredient}|unknown-strength";
    }
}
