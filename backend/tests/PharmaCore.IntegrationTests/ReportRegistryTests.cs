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
            "reports.migration.view", "sales.receipt.reprint", "employees.list.view"
        ], StringComparer.Ordinal);
        Assert.Contains(ReportRegistry.GetAuthorized(employeeAndMigrationPermissions), item => item.Id == "sales.legacy-activity");
        Assert.Single(ReportRegistry.GetAuthorized(employeeAndMigrationPermissions));
    }
}
