using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.Sales.Services;

namespace PharmaCore.UnitTests;

/// <summary>Ahmed's sales money rules (2026-12-30): piaster line rounding,
/// derived smaller-unit prices, per-user discount limits, net-paid refunds.</summary>
public sealed class SalesOwnerRulesTests
{
    [Theory]
    [InlineData("1", "33.33")]
    [InlineData("2", "66.67")]
    [InlineData("3", "100")]
    public void Derived_strip_line_total_rounds_to_nearest_piaster(string quantity, string expected)
    {
        // Box 100 EGP with 3 strips: exact strip price 33.333..., line total rounded only.
        var total = SalesMoneyMath.DerivedLineTotal(decimal.Parse(quantity), 100m, ExactRational.FromDecimal(3m));
        Assert.Equal(decimal.Parse(expected), total);
    }

    [Fact]
    public void Derived_tablet_line_total_matches_owner_examples()
    {
        Assert.Equal(33.33m, SalesMoneyMath.DerivedLineTotal(10m, 100m, ExactRational.FromDecimal(30m)));
        Assert.Equal(100m, SalesMoneyMath.DerivedLineTotal(30m, 100m, ExactRational.FromDecimal(30m)));
        Assert.Equal(33.3333m, SalesMoneyMath.DerivedUnitPriceDisplay(100m, ExactRational.FromDecimal(3m)));
    }

    [Fact]
    public void Discount_limit_message_names_the_numbers()
    {
        var violation = SalesMoneyMath.DiscountLimitViolation(subtotal: 1000m, totalDiscount: 150m, maxPercent: 10m, maxAmount: 100m);
        Assert.NotNull(violation);
        Assert.Contains("150", violation);
        Assert.Contains("15", violation);
        Assert.Contains("10٪", violation);
        Assert.Contains("100 جنيه", violation);
    }

    [Fact]
    public void Split_line_and_invoice_discounts_cannot_bypass_combined_limit()
    {
        // Each piece is under 100 EGP, together they break the amount limit.
        Assert.Null(SalesMoneyMath.SingleDiscountLimitViolation(SalesDiscountKind.Fixed, 60m, 60m, 1000m, null, 100m));
        Assert.NotNull(SalesMoneyMath.DiscountLimitViolation(1000m, 60m + 60m, null, 100m));
        // Percent limit applies to the combined effective percent too.
        Assert.NotNull(SalesMoneyMath.DiscountLimitViolation(1000m, 60m + 60m, 10m, null));
        Assert.Null(SalesMoneyMath.DiscountLimitViolation(1000m, 90m, 10m, 100m));
        Assert.Null(SalesMoneyMath.DiscountLimitViolation(1000m, 500m, null, null));
    }

    [Fact]
    public void Single_percentage_discount_over_user_percent_limit_is_rejected_with_numbers()
    {
        var violation = SalesMoneyMath.SingleDiscountLimitViolation(SalesDiscountKind.Percentage, 20m, 20m, 100m, maxPercent: 10m, maxAmount: null);
        Assert.NotNull(violation);
        Assert.Contains("20٪", violation);
        Assert.Contains("10٪", violation);
    }

    [Fact]
    public void Refund_uses_net_paid_after_discount_and_smaller_unit()
    {
        // Box sold for 100 with 10% discount => net 90. One strip of a 2-strip
        // box refunds 45; without discount it would refund 50.
        var sold = ExactRational.FromDecimal(1m);
        var halfBox = ExactRational.TryParseDecimal("0.5", out var parsed) ? parsed : throw new InvalidOperationException();
        Assert.Equal(45m, SalesMoneyMath.RefundForQuantity(90m, sold, halfBox, 0m, ExactRational.Zero));
        Assert.Equal(50m, SalesMoneyMath.RefundForQuantity(100m, sold, halfBox, 0m, ExactRational.Zero));
    }

    [Fact]
    public void Returning_everything_remaining_refunds_exactly_the_remaining_net()
    {
        var sold = ExactRational.FromDecimal(3m);
        // 100 EGP net for 3 strips; first strip refunds 33.33, last two refund 66.67 exactly.
        var first = SalesMoneyMath.RefundForQuantity(100m, sold, ExactRational.FromDecimal(1m), 0m, ExactRational.Zero);
        Assert.Equal(33.33m, first);
        var rest = SalesMoneyMath.RefundForQuantity(100m, sold, ExactRational.FromDecimal(2m), first, ExactRational.FromDecimal(1m));
        Assert.Equal(66.67m, rest);
    }
}
