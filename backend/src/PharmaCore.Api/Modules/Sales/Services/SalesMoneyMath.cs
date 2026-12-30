using System.Globalization;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Modules.Sales.Entities;

namespace PharmaCore.Api.Modules.Sales.Services;

/// <summary>
/// Owner money rules for sales (Ahmed, 2026-12-30): a derived smaller-unit
/// price stays exact internally and only the payable line total is rounded to
/// the nearest piaster (100 EGP box / 3 strips: 1 strip = 33.33, 2 = 66.67,
/// 3 = 100 exactly). Discount limits are per user and apply to the combined
/// line + invoice discount so splitting cannot bypass them.
/// </summary>
public static class SalesMoneyMath
{
    public static decimal RoundToPiaster(ExactRational value)
    {
        // Round half away from zero at 2 decimal places, exactly.
        var scaled = value.Multiply(ExactRational.FromDecimal(100m));
        var numerator = scaled.Numerator;
        var denominator = scaled.Denominator;
        var quotient = System.Numerics.BigInteger.DivRem(numerator, denominator, out var remainder);
        if (System.Numerics.BigInteger.Abs(remainder) * 2 >= denominator)
            quotient += numerator.Sign >= 0 ? 1 : -1;
        return (decimal)quotient / 100m;
    }

    public static decimal RoundToPiaster(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    /// <summary>Exact line total for a derived unit price: quantity × reference price ÷ units-per-reference.</summary>
    public static decimal DerivedLineTotal(decimal quantity, decimal referenceUnitPrice, ExactRational unitsPerReferenceUnit)
        => RoundToPiaster(ExactRational.FromDecimal(quantity).Multiply(ExactRational.FromDecimal(referenceUnitPrice)).Divide(unitsPerReferenceUnit));

    /// <summary>Display unit price (4 places) for a derived smaller unit; the line total stays authoritative.</summary>
    public static decimal DerivedUnitPriceDisplay(decimal referenceUnitPrice, ExactRational unitsPerReferenceUnit)
    {
        var exact = ExactRational.FromDecimal(referenceUnitPrice).Divide(unitsPerReferenceUnit);
        return exact.TryToDecimal(out var value)
            ? decimal.Round(value, 4, MidpointRounding.AwayFromZero)
            : RoundToPiaster(exact.Multiply(ExactRational.FromDecimal(100m))) / 100m;
    }

    /// <summary>
    /// Refund for returning <paramref name="returnQuantityInSoldUnit"/> of a line
    /// whose net paid total (after every discount) is <paramref name="netLineTotal"/>.
    /// Returning everything that remains refunds exactly the remaining net.
    /// </summary>
    public static decimal RefundForQuantity(decimal netLineTotal, ExactRational soldQuantity, ExactRational returnQuantityInSoldUnit, decimal previousRefunded, ExactRational previouslyReturnedInSoldUnit)
    {
        var remainingNet = Math.Max(0m, netLineTotal - previousRefunded);
        var remainingQuantity = soldQuantity.Subtract(previouslyReturnedInSoldUnit);
        if (remainingQuantity.IsZero || remainingQuantity.IsNegative) return 0m;
        if (!returnQuantityInSoldUnit.Subtract(remainingQuantity).IsNegative)
            return remainingNet;
        var exact = returnQuantityInSoldUnit.Divide(soldQuantity).Multiply(ExactRational.FromDecimal(netLineTotal));
        return Math.Min(RoundToPiaster(exact), remainingNet);
    }

    /// <summary>
    /// Returns an Arabic message naming the numbers when the combined discount
    /// breaks the user's limits, or null when it is allowed. A null limit means
    /// that dimension is unlimited for this user.
    /// </summary>
    public static string? DiscountLimitViolation(decimal subtotal, decimal totalDiscount, decimal? maxPercent, decimal? maxAmount)
    {
        if (totalDiscount <= 0m) return null;
        var effectivePercent = subtotal > 0m ? decimal.Round(totalDiscount / subtotal * 100m, 4, MidpointRounding.AwayFromZero) : 0m;
        var percentBroken = maxPercent.HasValue && effectivePercent > maxPercent.Value;
        var amountBroken = maxAmount.HasValue && totalDiscount > maxAmount.Value;
        if (!percentBroken && !amountBroken) return null;
        var limits = new List<string>();
        if (maxPercent.HasValue) limits.Add($"أقصى نسبة خصم مسموحة لك {Format(maxPercent.Value)}٪");
        if (maxAmount.HasValue) limits.Add($"أقصى مبلغ خصم مسموح لك {Format(maxAmount.Value)} جنيه");
        return $"الخصم المطلوب {Format(totalDiscount)} جنيه ({Format(effectivePercent)}٪ من قيمة الأصناف {Format(subtotal)} جنيه) يتجاوز حدك المسموح: {string.Join(" و", limits)}. قلّل الخصم أو اطلب من صاحب الصيدلية رفع حدك.";
    }

    /// <summary>Single-discount check (one line or the invoice) against the same per-user limits.</summary>
    public static string? SingleDiscountLimitViolation(SalesDiscountKind kind, decimal enteredValue, decimal discountAmount, decimal baseAmount, decimal? maxPercent, decimal? maxAmount)
    {
        if (kind == SalesDiscountKind.Percentage && maxPercent.HasValue && enteredValue > maxPercent.Value)
            return $"نسبة الخصم المطلوبة {Format(enteredValue)}٪ تتجاوز أقصى نسبة خصم مسموحة لك وهي {Format(maxPercent.Value)}٪ (قيمة الخصم {Format(discountAmount)} جنيه من {Format(baseAmount)} جنيه).";
        if (maxAmount.HasValue && discountAmount > maxAmount.Value)
            return $"قيمة الخصم المطلوبة {Format(discountAmount)} جنيه تتجاوز أقصى مبلغ خصم مسموح لك وهو {Format(maxAmount.Value)} جنيه.";
        return null;
    }

    public static string Format(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);
}
