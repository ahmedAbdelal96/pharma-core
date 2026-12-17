using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Modules.Inventory.Services;

namespace PharmaCore.UnitTests;

public sealed class InventoryCostMathTests
{
    [Fact]
    public void Partial_package_cost_uses_exact_rational_quantity_and_accounting_rounding()
    {
        var third = ExactRational.ParseDecimal("1").Divide(ExactRational.ParseDecimal("3"));

        Assert.Equal(0.3333m, InventoryCostMath.RoundCostProduct(1m, third));
    }

    [Fact]
    public void Final_layer_depletion_absorbs_rounding_residual_and_conserves_value()
    {
        var available = ExactRational.ParseDecimal("3");
        var one = ExactRational.ParseDecimal("1");
        const decimal value = 1m;
        var unitCost = InventoryCostMath.DivideToUnitCostScale12(value, available);

        var first = InventoryCostMath.AllocateLayerValue(value, unitCost, one, available);
        var second = InventoryCostMath.AllocateLayerValue(value - first, unitCost, one, available.Subtract(one));
        var final = InventoryCostMath.AllocateLayerValue(value - first - second, unitCost, one, one);

        Assert.Equal(0.3333m, first);
        Assert.Equal(0.3333m, second);
        Assert.Equal(0.3334m, final);
        Assert.Equal(value, first + second + final);
    }

    [Fact]
    public void Verified_zero_cost_remains_zero_and_partial_allocation_requires_known_cost()
    {
        var one = ExactRational.ParseDecimal("1");
        var half = ExactRational.ParseDecimal("0.5");

        Assert.Equal(0m, InventoryCostMath.AllocateLayerValue(0m, 0m, half, one));
        Assert.Throws<InvalidOperationException>(() => InventoryCostMath.AllocateLayerValue(1m, null, half, one));
        Assert.Throws<ArgumentOutOfRangeException>(() => InventoryCostMath.AllocateLayerValue(1m, 1m, one, half));
    }
}
