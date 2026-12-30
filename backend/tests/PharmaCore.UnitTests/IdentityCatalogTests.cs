using PharmaCore.Api.Modules.Identity.Services;

namespace PharmaCore.UnitTests;

public sealed class IdentityCatalogTests
{
    [Fact]
    public void Permission_catalog_codes_and_stable_ids_are_unique()
    {
        var permissions = IdentityCatalog.Permissions;

        Assert.Equal(permissions.Count, permissions.Select(item => item.Code).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(permissions.Count, permissions.Select(item => IdentityCatalog.StableId($"permission:{item.Code}")).Distinct().Count());
    }

    [Fact]
    public void Pharmacist_and_cashier_defaults_cover_daily_cash_work()
    {
        var pharmacist = IdentityCatalog.Roles["PHARMACIST"];
        var cashier = IdentityCatalog.Roles["CASHIER"];
        string[] daily =
        [
            "customers.financial.view", // customer balance عليه/له
            "cash.shift.open", "cash.shift.close",
            "cash.expense.record", "cash.expense.post",
            "cash.payment.record",
            "sales.return",
            "cash.refund", // refund is integral to returning own sale
        ];
        Assert.All(daily, code =>
        {
            Assert.Contains(code, pharmacist);
            Assert.Contains(code, cashier);
        });
        // Returning another employee's sale is a separate grant the owner gives
        // per user when needed; no default role except OWNER carries it.
        Assert.DoesNotContain("sales.return.others", pharmacist);
        Assert.DoesNotContain("sales.return.others", cashier);
        Assert.DoesNotContain("sales.return.others", IdentityCatalog.Roles["MANAGER"]);
        Assert.Contains("sales.return.others", IdentityCatalog.Roles["OWNER"]);
        Assert.Contains("cash.refund", pharmacist);
        Assert.Contains(IdentityCatalog.Permissions, item => item.Code == "sales.return.others");
    }
}
