using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Authorization;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Modules.Identity.Services;
using PharmaCore.Api.Modules.Reports.Controllers;
using PharmaCore.Api.Modules.Reports.Services;

namespace PharmaCore.IntegrationTests;

/// <summary>R17 acceptance parity: registry = controller endpoints = export
/// formats = role grants for every report. Sensitive exports (cost, profit,
/// party, owner, employee, audit) require reports.export.sensitive on top of
/// the standard export permission; only four non-sensitive reports export
/// with the standard permission alone.</summary>
public sealed class ReportsR17ParityTests
{
    private static readonly Dictionary<string, string> ApiBase = new(StringComparer.Ordinal)
    {
        ["owner.dashboard"] = "owner-dashboard",
        ["sales.analysis"] = "sales-analysis",
        ["inventory.availability"] = "stock-availability",
        ["inventory.expiry"] = "inventory/expiry",
        ["inventory.slow-moving"] = "inventory/slow-moving",
        ["inventory.stock-movements"] = "inventory/stock-movements",
        ["inventory.stocktake-variances"] = "inventory/stocktake-variances",
        ["inventory.shortages"] = "inventory/shortages",
        ["sales.legacy-activity"] = "historical-sales",
        ["inventory.losses"] = "inventory-losses",
        ["inventory.valuation"] = "inventory-valuation",
        ["sales.cogs"] = "cost-of-sales/groups",
        ["sales.profitability"] = "profitability",
        ["financial.operating-result"] = "operating-period",
        ["financial.profit-cash-bridge"] = "profit-cash-bridge",
        ["financial.cash-position"] = "financial/cash-position",
        ["financial.cashflow"] = "financial/cashflow",
        ["financial.account-statement"] = "financial/account-statement",
        ["financial.expenses-income"] = "financial/expenses-income",
        ["financial.salaries"] = "financial/salaries",
        ["financial.activity"] = "financial-activity",
        // Owner capital is the financial-activity report preset to owner
        // movements; the service additionally gates the owner filter.
        ["financial.owner-capital"] = "financial-activity",
        ["financial.categories"] = "financial-categories",
        ["financial.cashier-shifts"] = "financial/shifts",
        ["financial.payment-fees"] = "payment-fees",
        ["sales.discounts-overrides"] = "sales-discounts",
        ["sales.detail"] = "sales-detail",
        ["sales.returns"] = "sales-returns",
        ["sales.payment-mix"] = "payment-mix",
        ["customers.balances"] = "customers",
        ["customers.statement"] = "customer-statement",
        ["customers.aging"] = "customer-aging",
        ["customers.collections"] = "customer-collections",
        ["sales.held"] = "held-sales",
        ["suppliers.balances"] = "suppliers",
        ["suppliers.statement"] = "supplier-statement",
        ["suppliers.aging"] = "supplier-aging",
        ["purchases.analysis"] = "purchases-analysis",
        ["purchases.orders"] = "purchase-orders",
        ["purchases.returns"] = "purchase-returns",
        ["purchases.price-comparison"] = "price-comparison",
        ["products.360"] = "product-360",
        ["products.catalog-quality"] = "catalog-quality",
        ["employees.activity"] = "employee-activity",
        ["audit.exceptions"] = "audit-exceptions",
        ["quality.data"] = "data-quality",
        ["products.price-changes"] = "price-changes",
    };

    private static readonly HashSet<string> StandardOnlyExport = new(StringComparer.Ordinal)
    {
        "sales.analysis", "inventory.availability", "products.catalog-quality", "products.price-changes",
    };

    private static Dictionary<string, HashSet<string>> Endpoints()
    {
        var map = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var method in typeof(ReportsController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
        {
            var http = method.GetCustomAttributes<HttpGetAttribute>().FirstOrDefault();
            if (http?.Template is null) continue;
            Assert.False(map.ContainsKey("GET " + http.Template),
                $"Duplicate ambiguous route GET {http.Template}");
            map["GET " + http.Template] = method.GetCustomAttributes<RequirePermissionAttribute>()
                .Select(item => item.PermissionCode).ToHashSet(StringComparer.Ordinal);
        }
        return map;
    }

    [Fact]
    public void Every_registered_report_has_endpoint_all_formats_and_matching_permissions()
    {
        var all = IdentityCatalog.Permissions.Select(item => item.Code).ToHashSet(StringComparer.Ordinal);
        var reports = ReportRegistry.GetAuthorized(all);
        Assert.Equal(47, reports.Count);
        Assert.Equal(ApiBase.Keys.OrderBy(x => x), reports.Select(x => x.Id).OrderBy(x => x));
        var endpoints = Endpoints();
        foreach (var report in reports)
        {
            Assert.Equal(["CSV", "XLSX", "PDF", "PRINT"], report.SupportedExports);
            var basePath = ApiBase[report.Id];
            Assert.True(endpoints.TryGetValue("GET " + basePath, out var basePerms), $"{report.Id}: missing GET {basePath}");
            // Registry permissions are enforced by the controller. Owner
            // capital's extra manage permission is enforced in the service
            // filter gate on the shared financial-activity endpoint.
            var expected = report.Id == "financial.owner-capital"
                ? report.RequiredPermissions.Where(x => x != "cash.owner-capital.manage")
                : report.RequiredPermissions;
            Assert.True(expected.All(basePerms!.Contains),
                $"{report.Id}: controller {basePath} lacks registry permissions [{string.Join(",", expected.Except(basePerms))}]");
            foreach (var format in new[] { "csv", "xlsx", "pdf" })
            {
                Assert.True(endpoints.TryGetValue($"GET {basePath}/export.{format}", out var exportPerms),
                    $"{report.Id}: missing export.{format}");
                Assert.Contains("reports.export.standard", exportPerms!);
                Assert.True(basePerms.All(exportPerms.Contains), $"{report.Id} export.{format} weaker than view");
                if (StandardOnlyExport.Contains(report.Id))
                    Assert.DoesNotContain("reports.export.sensitive", exportPerms);
                else
                    Assert.Contains("reports.export.sensitive", exportPerms);
            }
        }
    }

    [Fact]
    public void Finance_and_auditor_can_use_their_reports_and_manager_cannot_export_sensitive()
    {
        var finance = IdentityCatalog.Roles["FINANCE"].ToHashSet(StringComparer.Ordinal);
        foreach (var id in new[]
        {
            "owner.dashboard", "sales.profitability", "financial.operating-result",
            "financial.profit-cash-bridge", "sales.cogs", "financial.cash-position",
            "financial.cashflow", "financial.salaries", "financial.owner-capital",
            "customers.balances", "suppliers.balances", "purchases.analysis",
            "inventory.valuation", "sales.payment-mix", "financial.payment-fees",
        })
            Assert.True(ReportRegistry.CanAccess(id, finance), $"FINANCE cannot open {id}");
        Assert.Contains("reports.export.sensitive", finance);

        var auditor = IdentityCatalog.Roles["AUDITOR"].ToHashSet(StringComparer.Ordinal);
        foreach (var id in new[]
        {
            "owner.dashboard", "sales.profitability", "audit.exceptions", "quality.data",
            "customers.balances", "suppliers.balances", "purchases.analysis",
            "inventory.expiry", "employees.activity", "sales.legacy-activity",
        })
            Assert.True(ReportRegistry.CanAccess(id, auditor), $"AUDITOR cannot open {id}");
        Assert.Contains("reports.export.sensitive", auditor);
        // Least privilege: auditor does not manage owner capital or see salaries.
        Assert.False(ReportRegistry.CanAccess("financial.owner-capital", auditor));
        Assert.False(ReportRegistry.CanAccess("financial.salaries", auditor));

        Assert.DoesNotContain("reports.export.sensitive", IdentityCatalog.Roles["MANAGER"]);
        Assert.Contains("reports.export.sensitive", IdentityCatalog.Roles["OWNER"]);
        // Operational roles can actually open the operational reports they hold.
        foreach (var role in new[] { "PHARMACIST", "PURCHASING", "INVENTORY_CTRL" })
            Assert.Contains("inventory.stores.view", IdentityCatalog.Roles[role]);
    }

    [Fact]
    public async Task Generic_pdf_rejects_over_cap_and_sample_is_arabic_pdf()
    {
        var calendar = new PharmacyCalendar(Options.Create(new PharmacyTimeOptions { TimeZoneId = "Africa/Cairo" }));
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 31, 0, 30, 0, TimeSpan.Zero));
        var service = new ReportsService(null!, clock, calendar, null!, null!, null!, null!, null!);

        var sample = await service.ExportGenericPdfAsync("تقرير تجريبي", "الفترة: 2026-12-31",
            "\uFEFF\"الصنف\",\"القيمة\"\r\n\"دواء ألفا\",\"١٢٣\"\r\n\"الإجمالي\",\"123\"", CancellationToken.None);
        Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(sample[..4]));

        var big = "\uFEFF\"الصنف\"\r\n" + string.Join("\r\n", Enumerable.Range(0, 10_001).Select(i => $"\"صنف {i}\""));
        await Assert.ThrowsAnyAsync<Exception>(() =>
            service.ExportGenericPdfAsync("كبير", "", big, CancellationToken.None));

        // XLSX sample: RTL sheet, Cairo metadata, record count.
        var xlsx = ReportWorkbookBuilder.Build("تقرير تجريبي", "الفترة: 2026-12-31",
            "\uFEFF\"الصنف\",\"القيمة\"\r\n\"دواء ألفا\",\"123\"");
        Assert.Equal("PK", System.Text.Encoding.ASCII.GetString(xlsx[..2]));
        using var workbook = new ClosedXML.Excel.XLWorkbook(new MemoryStream(xlsx));
        var sheet = workbook.Worksheet("التقرير");
        Assert.True(sheet.RightToLeft);
        Assert.Contains("Africa/Cairo", sheet.Cell(4, 1).GetString());
        Assert.Contains("عدد السجلات: 1", sheet.Cell(4, 1).GetString());
        Assert.Equal("دواء ألفا", sheet.Cell(7, 1).GetString());
    }

    private sealed class FixedClock(DateTimeOffset now) : IClock { public DateTimeOffset UtcNow => now; }
}
