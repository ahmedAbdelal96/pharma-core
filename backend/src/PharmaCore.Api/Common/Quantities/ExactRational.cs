using System.Globalization;
using System.Numerics;

namespace PharmaCore.Api.Common.Quantities;

/// <summary>
/// Exact, canonical rational arithmetic for product quantities and packaging factors.
/// Decimal is only an input/display representation; numerator and denominator remain authoritative.
/// </summary>
public readonly record struct ExactRational(BigInteger Numerator, BigInteger Denominator)
{
    public static ExactRational Zero => new(BigInteger.Zero, BigInteger.One);

    public static ExactRational FromDecimal(decimal value)
    {
        var bits = decimal.GetBits(value);
        var unscaled = new BigInteger((uint)bits[0]) | (new BigInteger((uint)bits[1]) << 32) | (new BigInteger((uint)bits[2]) << 64);
        if ((bits[3] & int.MinValue) != 0) unscaled = -unscaled;
        var scale = (bits[3] >> 16) & 0x7F;
        return Reduce(new ExactRational(unscaled, BigInteger.Pow(10, scale)));
    }

    public static bool TryParseDecimal(string? text, out ExactRational value)
    {
        value = Zero;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var normalized = text.Trim();
        if (normalized.Contains('e', StringComparison.OrdinalIgnoreCase)) return false;
        var sign = 1;
        if (normalized[0] is '+' or '-')
        {
            if (normalized[0] == '-') sign = -1;
            normalized = normalized[1..];
        }
        if (normalized.Length == 0) return false;
        var separator = normalized.IndexOf('.');
        if (separator >= 0 && normalized.IndexOf('.', separator + 1) >= 0) return false;
        var whole = separator < 0 ? normalized : normalized[..separator];
        var fraction = separator < 0 ? string.Empty : normalized[(separator + 1)..];
        if (whole.Length == 0) whole = "0";
        if (whole.Any(character => character is < '0' or > '9') || fraction.Any(character => character is < '0' or > '9')) return false;
        if (whole.Length == 0 && fraction.Length == 0) return false;
        if (!BigInteger.TryParse(whole, NumberStyles.None, CultureInfo.InvariantCulture, out var wholeValue)) return false;
        if (!BigInteger.TryParse(string.IsNullOrEmpty(fraction) ? "0" : fraction, NumberStyles.None, CultureInfo.InvariantCulture, out var fractionValue)) return false;
        var denominator = BigInteger.Pow(10, fraction.Length);
        value = Reduce(new ExactRational(sign * (wholeValue * denominator + fractionValue), denominator));
        return true;
    }

    public static ExactRational ParseDecimal(string text)
        => TryParseDecimal(text, out var value) ? value : throw new FormatException("The quantity must be an invariant decimal.");

    public static bool TryCreate(BigInteger numerator, BigInteger denominator, out ExactRational value)
    {
        if (denominator == 0)
        {
            value = Zero;
            return false;
        }

        value = Reduce(new ExactRational(numerator, denominator));
        return true;
    }

    public ExactRational Multiply(ExactRational other) => Reduce(new ExactRational(Numerator * other.Numerator, Denominator * other.Denominator));

    public ExactRational Divide(ExactRational other)
        => other.Numerator == 0 ? throw new DivideByZeroException() : Reduce(new ExactRational(Numerator * other.Denominator, Denominator * other.Numerator));

    public ExactRational Add(ExactRational other) => Reduce(new ExactRational(Numerator * other.Denominator + other.Numerator * Denominator, Denominator * other.Denominator));

    public ExactRational Subtract(ExactRational other) => Reduce(new ExactRational(Numerator * other.Denominator - other.Numerator * Denominator, Denominator * other.Denominator));

    public bool IsNegative => Numerator < 0;
    public bool IsZero => Numerator == 0;

    public bool TryToDecimal(out decimal value)
    {
        var denominator = Denominator;
        var twos = 0;
        var fives = 0;
        while (denominator % 2 == 0) { denominator /= 2; twos++; }
        while (denominator % 5 == 0) { denominator /= 5; fives++; }
        if (denominator != 1 || Math.Max(twos, fives) > 28)
        {
            value = default;
            return false;
        }

        try
        {
            value = decimal.Divide((decimal)Numerator, (decimal)Denominator);
            return true;
        }
        catch (OverflowException)
        {
            value = default;
            return false;
        }
    }

    public bool TryToPostgresDecimal(out decimal value)
    {
        if (!TryToDecimal(out value)) return false;
        var denominator = Denominator;
        var twos = 0;
        var fives = 0;
        while (denominator % 2 == 0) { denominator /= 2; twos++; }
        while (denominator % 5 == 0) { denominator /= 5; fives++; }
        return denominator == 1 && Math.Max(twos, fives) <= 18;
    }

    public override string ToString() => $"{Numerator.ToString(CultureInfo.InvariantCulture)}/{Denominator.ToString(CultureInfo.InvariantCulture)}";

    public static string FormatDecimal(decimal value) => value.ToString("G29", CultureInfo.InvariantCulture);

    public static string? FormatAuthoritative(string? numerator, string? denominator, decimal? operational)
    {
        if (operational.HasValue) return FormatDecimal(operational.Value);

        if (BigInteger.TryParse(numerator, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var parsedNumerator)
            && BigInteger.TryParse(denominator, NumberStyles.None, CultureInfo.InvariantCulture, out var parsedDenominator)
            && TryCreate(parsedNumerator, parsedDenominator, out var exact))
        {
            return exact.IsZero ? "0" : exact.Denominator == BigInteger.One ? exact.Numerator.ToString(CultureInfo.InvariantCulture) : exact.ToString();
        }

        return null;
    }

    private static ExactRational Reduce(ExactRational value)
    {
        if (value.Denominator == 0) throw new DivideByZeroException();
        var gcd = BigInteger.GreatestCommonDivisor(BigInteger.Abs(value.Numerator), BigInteger.Abs(value.Denominator));
        var numerator = value.Numerator / gcd;
        var denominator = value.Denominator / gcd;
        return denominator < 0 ? new ExactRational(-numerator, -denominator) : new ExactRational(numerator, denominator);
    }
}

public static class PackagingQuantityConverter
{
    /// <summary>Factors are the number of level units per one level-1 reference unit.</summary>
    public static ExactRational Convert(ExactRational quantity, ExactRational fromFactor, ExactRational toFactor)
        => quantity.Multiply(toFactor).Divide(fromFactor);
}
