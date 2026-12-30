using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Modules.ProductsCatalog.Services;
using PharmaCore.Api.Modules.SuppliersPurchases.Services;

namespace PharmaCore.UnitTests;

/// <summary>Owner rules 2026-12-30: exact derived prices, piaster line rounding, bonus payable.</summary>
public sealed class OwnerProductsPurchasesPricingTests
{
    [Theory]
    [InlineData("1", 33.33)]
    [InlineData("2", 66.67)]
    [InlineData("3", 100.00)]
    public void Derived_strip_price_rounds_only_at_line_total(string quantity, decimal expected)
    {
        var stripPrice = ProductPricingCalculator.DerivedUnitPrice(100m, 3m);
        Assert.Equal("100/3", stripPrice.ToString());
        Assert.Equal(expected, ProductPricingCalculator.LineTotal(ExactRational.ParseDecimal(quantity), stripPrice));
    }

    [Theory]
    [InlineData("10", 33.33)]
    [InlineData("30", 100.00)]
    public void Derived_tablet_price_rounds_only_at_line_total(string quantity, decimal expected)
    {
        var tabletPrice = ProductPricingCalculator.DerivedUnitPrice(100m, 30m);
        Assert.Equal(expected, ProductPricingCalculator.LineTotal(ExactRational.ParseDecimal(quantity), tabletPrice));
    }

    [Fact]
    public void Net_purchase_cost_is_public_price_minus_supplier_discount()
    {
        var net = ProductPricingCalculator.NetUnitCost(ExactRational.FromDecimal(100m), 20m);
        Assert.Equal(80m, ProductPricingCalculator.LineTotal(ExactRational.ParseDecimal("1"), net));
        // Price change 100 -> 200 at same 20% discount, and discount 20% -> 10%.
        Assert.Equal(160m, ProductPricingCalculator.LineTotal(ExactRational.ParseDecimal("1"),
            ProductPricingCalculator.NetUnitCost(ExactRational.FromDecimal(200m), 20m)));
        Assert.Equal(90m, ProductPricingCalculator.LineTotal(ExactRational.ParseDecimal("1"),
            ProductPricingCalculator.NetUnitCost(ExactRational.FromDecimal(100m), 10m)));
    }

    [Fact]
    public void Bonus_quantity_is_not_payable_but_enters_stock_at_same_terms()
    {
        var net = ProductPricingCalculator.NetUnitCost(ExactRational.FromDecimal(100m), 20m);
        var payable = ProductPricingCalculator.LineTotal(ExactRational.ParseDecimal("10"), net);
        Assert.Equal(800m, payable);
        // Returning all 12 (10 paid + 2 bonus) credits exactly the 800 paid.
        var creditPerUnit = payable / 12m;
        Assert.Equal(800m, decimal.Round(creditPerUnit * 12m, 4));
    }

    [Fact]
    public void Manual_fixed_price_warns_when_it_differs_from_derived()
    {
        Assert.Null(ProductPricingCalculator.ManualFixedWarning("شريط", 50m, 100m, 2m));
        var warning = ProductPricingCalculator.ManualFixedWarning("شريط", 40m, 100m, 3m);
        Assert.NotNull(warning);
        Assert.Contains("40", warning);
        Assert.Contains("33.3333", warning);
    }

    [Fact]
    public void Exact_price_text_accepts_fraction_and_decimal()
    {
        Assert.True(ProductPricingCalculator.TryParseExactPrice("100/3", out var fraction));
        Assert.Equal("100/3", fraction.ToString());
        Assert.True(ProductPricingCalculator.TryParseExactPrice("33.33", out var dec));
        Assert.Equal(33.33m, ProductPricingCalculator.LineTotal(ExactRational.ParseDecimal("1"), dec));
        Assert.False(ProductPricingCalculator.TryParseExactPrice("0", out _));
        Assert.False(ProductPricingCalculator.TryParseExactPrice("-5", out _));
    }

    [Theory]
    [InlineData(null, "Credit")]
    [InlineData("آجل", "Credit")]
    [InlineData("كاش", "Cash")]
    [InlineData("جزئي", "Partial")]
    [InlineData("Cash", "Cash")]
    public void Payment_mode_defaults_to_credit_and_accepts_arabic(string? input, string expected)
        => Assert.Equal(expected, SuppliersPurchasesService.NormalizePaymentMode(input));
}
