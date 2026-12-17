using System.Numerics;
using PharmaCore.Api.Common.Quantities;

namespace PharmaCore.Api.Modules.Inventory.Services;

internal static class InventoryCostMath
{
    private static readonly BigInteger Scale12 = BigInteger.Pow(10, 12);
    private static readonly BigInteger Scale4 = BigInteger.Pow(10, 4);

    public static decimal RoundCostProduct(decimal unitCost, ExactRational quantity)
    {
        var unitCost12 = decimal.Round(unitCost, 12, MidpointRounding.AwayFromZero);
        var costScaled = new BigInteger(unitCost12 * 1_000_000_000_000m);
        var numerator = costScaled * quantity.Numerator * Scale4;
        var denominator = Scale12 * quantity.Denominator;
        var rounded = DivideAwayFromZero(numerator, denominator);
        return (decimal)rounded / 10_000m;
    }

    public static decimal AllocateLayerValue(decimal remainingValue, decimal? unitCostScale12, ExactRational quantityTaken, ExactRational quantityAvailable)
    {
        if (remainingValue < 0m || quantityTaken.Numerator < 0 || quantityAvailable.Numerator <= 0
            || quantityTaken.Numerator * quantityAvailable.Denominator > quantityAvailable.Numerator * quantityTaken.Denominator)
            throw new ArgumentOutOfRangeException(nameof(quantityTaken), "The allocated quantity must be within the positive remaining layer quantity.");
        if (quantityTaken.Equals(quantityAvailable)) return remainingValue;
        if (!unitCostScale12.HasValue) throw new InvalidOperationException("A partial allocation needs a verified unit cost.");
        return Math.Min(RoundCostProduct(unitCostScale12.Value, quantityTaken), remainingValue);
    }

    public static decimal DivideToUnitCostScale12(decimal amount, ExactRational quantity)
    {
        if (quantity.Numerator <= 0) throw new ArgumentOutOfRangeException(nameof(quantity));
        var amountScaled = new BigInteger(decimal.Round(amount, 4, MidpointRounding.AwayFromZero) * 10_000m);
        var numerator = amountScaled * Scale12 * quantity.Denominator;
        var denominator = Scale4 * quantity.Numerator;
        var rounded = DivideAwayFromZero(numerator, denominator);
        return (decimal)rounded / 1_000_000_000_000m;
    }

    private static BigInteger DivideAwayFromZero(BigInteger numerator, BigInteger denominator)
    {
        if (denominator.IsZero) throw new DivideByZeroException();
        var quotient = BigInteger.DivRem(numerator, denominator, out var remainder);
        if (BigInteger.Abs(remainder) * 2 >= BigInteger.Abs(denominator))
            quotient += numerator.Sign * denominator.Sign;
        return quotient;
    }
}
