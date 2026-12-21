using PharmaCore.Api.Modules.Reports.Services;

namespace PharmaCore.IntegrationTests;

public sealed class ReportRegistryTests
{
    [Fact]
    public void Catalog_exposes_only_definitions_for_which_the_user_has_every_required_permission()
    {
        var reports = ReportRegistry.GetAuthorized(new HashSet<string>([
            "reports.operational.view", "sales.receipt.reprint", "inventory.stock.view", "inventory.stores.view"
        ], StringComparer.Ordinal));

        Assert.Contains(reports, item => item.Id == "sales.analysis");
        Assert.Contains(reports, item => item.Id == "inventory.availability");
        Assert.DoesNotContain(reports, item => item.Id == "sales.legacy-activity");
        Assert.Equal(reports.Count, reports.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count());

        var employeeAndMigrationPermissions = new HashSet<string>([
            "reports.migration.view", "sales.receipt.reprint", "employees.list.view", "customers.view", "inventory.stores.view"
        ], StringComparer.Ordinal);
        Assert.Contains(ReportRegistry.GetAuthorized(employeeAndMigrationPermissions), item => item.Id == "sales.legacy-activity");
        Assert.Single(ReportRegistry.GetAuthorized(employeeAndMigrationPermissions));
        Assert.DoesNotContain(ReportRegistry.GetAuthorized(new HashSet<string>([
            "reports.migration.view", "sales.receipt.reprint", "employees.list.view", "inventory.stores.view"
        ], StringComparer.Ordinal)), item => item.Id == "sales.legacy-activity");
    }

    [Fact]
    public void Saved_view_definition_version_permissions_filters_and_columns_are_allowlisted()
    {
        var permissions = new HashSet<string>(["reports.migration.view", "sales.receipt.reprint", "employees.list.view", "customers.view", "inventory.stores.view"], StringComparer.Ordinal);
        Assert.True(ReportRegistry.CanAccess("sales.legacy-activity", 1, permissions));
        Assert.False(ReportRegistry.CanAccess("sales.legacy-activity", 2, permissions));
        Assert.False(ReportRegistry.CanAccess("sales.analysis", permissions));
        Assert.True(ReportRegistry.IsValidFilter("sales.legacy-activity", "insertedFrom"));
        Assert.False(ReportRegistry.IsValidFilter("sales.legacy-activity", "sql"));
        Assert.True(ReportRegistry.IsValidColumn("sales.legacy-activity", "cashier"));
        Assert.False(ReportRegistry.IsValidColumn("sales.legacy-activity", "financialBalance"));
        Assert.True(ReportRegistry.CanUseFilter("sales.legacy-activity", "customerId", permissions));
        Assert.False(ReportRegistry.CanUseFilter("sales.legacy-activity", "customerId", new HashSet<string>(["reports.migration.view", "sales.receipt.reprint", "employees.list.view", "inventory.stores.view"], StringComparer.Ordinal)));
        Assert.False(ReportRegistry.CanUseColumn("sales.legacy-activity", "customer", new HashSet<string>(["reports.migration.view", "sales.receipt.reprint", "employees.list.view", "inventory.stores.view"], StringComparer.Ordinal)));

        var discountPermissions = new HashSet<string>(["reports.financial.view", "reports.operational.view", "reports.employee.view", "sales.receipt.reprint", "inventory.stores.view"], StringComparer.Ordinal);
        Assert.True(ReportRegistry.CanAccess("sales.discounts-overrides", 1, discountPermissions));
        Assert.False(ReportRegistry.CanAccess("sales.discounts-overrides", 1, new HashSet<string>(discountPermissions.Where(x => x != "reports.employee.view"), StringComparer.Ordinal)));
        Assert.True(ReportRegistry.IsValidFilter("sales.discounts-overrides", "storeId"));
        Assert.False(ReportRegistry.IsValidFilter("sales.discounts-overrides", "actorUserId"));
        Assert.True(ReportRegistry.IsValidColumn("sales.discounts-overrides", "overrideDelta"));
        Assert.False(ReportRegistry.IsValidColumn("sales.discounts-overrides", "customerBalance"));
    }
}
