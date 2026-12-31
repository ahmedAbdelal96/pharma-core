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

    /// <summary>
    /// The ONE estimated-total definition for a held sale, shared by the held-sale
    /// screens and the owner dashboard. Null means a line price/quantity or a
    /// service charge is not recorded well enough to value it — unknown, never zero.
    /// </summary>
    public static decimal? EstimatedHeldTotal(HeldSale held)
    {
        decimal total = 0m;
        foreach (var line in held.Lines)
        {
            if (line.UnitPriceText is null
                || !decimal.TryParse(line.UnitPriceText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var price)
                || !decimal.TryParse(line.QuantityText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var quantity))
                return null;
            var gross = RoundToPiaster(price * quantity);
            var discount = 0m;
            if (Enum.TryParse<SalesDiscountKind>(line.DiscountKind, true, out var kind)
                && decimal.TryParse(line.DiscountValueText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value))
                discount = kind == SalesDiscountKind.Fixed ? value : RoundToPiaster(gross * value / 100m);
            total += gross - discount;
        }
        if (Enum.TryParse<SalesDiscountKind>(held.InvoiceDiscountKind, true, out var invoiceKind)
            && decimal.TryParse(held.InvoiceDiscountValueText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var invoiceValue))
            total -= invoiceKind == SalesDiscountKind.Fixed ? invoiceValue : RoundToPiaster(total * invoiceValue / 100m);
        try
        {
            using var charges = System.Text.Json.JsonDocument.Parse(
                string.IsNullOrWhiteSpace(held.AdditionalChargesJson) ? "[]" : held.AdditionalChargesJson);
            if (charges.RootElement.ValueKind != System.Text.Json.JsonValueKind.Array) return null;
            foreach (var charge in charges.RootElement.EnumerateArray())
            {
                if (!charge.TryGetProperty("amountText", out var amount)
                    || !decimal.TryParse(amount.GetString(), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var chargeAmount))
                    return null;
                total += chargeAmount;
            }
        }
        catch (System.Text.Json.JsonException) { return null; }
        return total;
    }

    public static string Format(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);
}
