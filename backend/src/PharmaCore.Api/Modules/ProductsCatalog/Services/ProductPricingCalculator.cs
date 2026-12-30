using System.Globalization;
using System.Numerics;
using PharmaCore.Api.Common.Quantities;

namespace PharmaCore.Api.Modules.ProductsCatalog.Services;

/// <summary>
/// Exact owner pricing rules (2026-12-30): the full-unit public price is the
/// base; smaller-unit prices stay exact rationals (100/3) and only the payable
/// line total is rounded to the nearest piaster (33.33 / 66.67 / 100).
/// A manually fixed smaller-unit price is never overwritten by a base change;
/// callers surface <see cref="ManualFixedWarning"/> instead.
/// </summary>
public static class ProductPricingCalculator
{
    public static ExactRational DerivedUnitPrice(decimal basePublicPrice, decimal unitsPerReferenceUnit)
    {
        if (basePublicPrice <= 0) throw new ArgumentOutOfRangeException(nameof(basePublicPrice));
        if (unitsPerReferenceUnit <= 0) throw new ArgumentOutOfRangeException(nameof(unitsPerReferenceUnit));
        return ExactRational.FromDecimal(basePublicPrice).Divide(ExactRational.FromDecimal(unitsPerReferenceUnit));
    }

    /// <summary>Net purchase unit cost = public price x (1 - discountPercent/100), exact.</summary>
    public static ExactRational NetUnitCost(ExactRational publicPrice, decimal discountPercent)
    {
        if (discountPercent < 0 || discountPercent > 100) throw new ArgumentOutOfRangeException(nameof(discountPercent));
        var factor = ExactRational.FromDecimal(100m - discountPercent).Divide(ExactRational.FromDecimal(100m));
        return publicPrice.Multiply(factor);
    }

    /// <summary>Round an exact amount to the nearest piaster, half away from zero.</summary>
    public static decimal RoundToPiaster(ExactRational amount)
    {
        var scaled = amount.Multiply(ExactRational.FromDecimal(100m));
        var numerator = scaled.Numerator;
        var denominator = scaled.Denominator;
        var sign = numerator.Sign < 0 ? -1 : 1;
        var absolute = BigInteger.Abs(numerator);
        var quotient = BigInteger.DivRem(absolute, denominator, out var remainder);
        if (remainder * 2 >= denominator) quotient += BigInteger.One;
        return sign * (decimal)quotient / 100m;
    }

    /// <summary>Payable line total: quantity x exact unit price, rounded once at the line.</summary>
    public static decimal LineTotal(ExactRational quantity, ExactRational exactUnitPrice)
        => RoundToPiaster(quantity.Multiply(exactUnitPrice));

    /// <summary>Stored/display decimal for an exact price (4 places, never used for line math).</summary>
    public static decimal ToStoredDecimal(ExactRational exact)
        => exact.TryToDecimal(out var value) && decimal.GetBits(value)[3] >> 16 <= 4
            ? value
            : decimal.Round((decimal)exact.Numerator / (decimal)exact.Denominator, 4, MidpointRounding.AwayFromZero);

    public static string ExactText(ExactRational exact)
        => exact.TryToDecimal(out var value) && decimal.GetBits(value)[3] >> 16 <= 4
            ? value.ToString("0.####", CultureInfo.InvariantCulture)
            : exact.ToString();

    public static string DisplayText(ExactRational exact)
        => ToStoredDecimal(exact).ToString("0.####", CultureInfo.InvariantCulture);

    public static bool IsDifferentFromDerived(decimal manualFixedPrice, decimal basePublicPrice, decimal unitsPerReferenceUnit)
        => ExactRational.FromDecimal(manualFixedPrice) != DerivedUnitPrice(basePublicPrice, unitsPerReferenceUnit);

    public static string? ManualFixedWarning(string unitNameAr, decimal manualFixedPrice, decimal basePublicPrice, decimal unitsPerReferenceUnit)
    {
        if (!IsDifferentFromDerived(manualFixedPrice, basePublicPrice, unitsPerReferenceUnit)) return null;
        var derived = DerivedUnitPrice(basePublicPrice, unitsPerReferenceUnit);
        return $"سعر {unitNameAr} ثابت يدويًا بـ {manualFixedPrice.ToString("0.####", CultureInfo.InvariantCulture)} جنيه، وهو مختلف عن السعر المحسوب تلقائيًا من سعر الوحدة الكاملة ({DisplayText(derived)} جنيه). السعر اليدوي محفوظ كما هو ولن يتغير تلقائيًا.";
    }

    /// <summary>Parses a decimal ("33.33") or exact fraction ("100/3") price text.</summary>
    public static bool TryParseExactPrice(string? text, out ExactRational value)
    {
        value = ExactRational.Zero;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var trimmed = text.Trim();
        var slash = trimmed.IndexOf('/');
        if (slash < 0) return ExactRational.TryParseDecimal(trimmed, out value) && !value.IsNegative && !value.IsZero;
        if (!ExactRational.TryParseDecimal(trimmed[..slash], out var numerator)
            || !ExactRational.TryParseDecimal(trimmed[(slash + 1)..], out var denominator)
            || denominator.IsZero || denominator.IsNegative)
            return false;
        value = numerator.Divide(denominator);
        return !value.IsNegative && !value.IsZero;
    }
}
