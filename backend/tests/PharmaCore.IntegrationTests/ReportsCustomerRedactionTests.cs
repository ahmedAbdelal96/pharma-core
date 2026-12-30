using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Xunit.Abstractions;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Modules.Reports.Services;
using PharmaCore.Api.Modules.Employees.Services;

namespace PharmaCore.IntegrationTests;

public sealed class ReportsCustomerRedactionTests(ITestOutputHelper output)
{
    [ReportsCustomerRedactionFact]
    public async Task Sales_report_redacts_customer_identity_when_caller_lacks_customer_permission()
    {
        var connectionString = Environment.GetEnvironmentVariable("PHARMACORE_REPORTS_FIXTURE_CONNECTION_STRING");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));
        var connection = new NpgsqlConnectionStringBuilder(connectionString);
        Assert.StartsWith("pharmacore_test_reports_", connection.Database, StringComparison.OrdinalIgnoreCase);
        await new ReportsBrowserFixtureSeedTests(output).Seed_representative_report_rows_only_in_a_named_disposable_database();

        await using var db = new PharmaCoreDbContext(new DbContextOptionsBuilder<PharmaCoreDbContext>().UseNpgsql(connectionString).Options);
        await db.Database.OpenConnectionAsync();
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY;");
        var calendar = new PharmacyCalendar(Options.Create(new PharmacyTimeOptions { TimeZoneId = "Africa/Cairo" }));
        var service = new ReportsService(db, new SystemClock(), calendar, new PharmaCore.Api.Modules.Sales.Services.SalesReportingReader(db, calendar), new PharmaCore.Api.Modules.Inventory.Services.InventoryReportingReader(db, calendar, new SystemClock()), new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportReportingReader(db, Microsoft.Extensions.Options.Options.Create(new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportOptions())), new PharmaCore.Api.Modules.CashFinancial.Services.CashFinancialReportingReader(db, calendar), new EmployeeReportingReader(db));
        var today = calendar.GetBusinessDate(DateTimeOffset.UtcNow);
        var request = new SalesAnalysisRequest(today.AddDays(-90), today, null, null, null, "postedAtUtc", "desc", 1, 100);

        var redacted = await service.SalesAnalysisAsync(request, CancellationToken.None, includeCustomerDetails: false);
        var authorized = await service.SalesAnalysisAsync(request, CancellationToken.None, includeCustomerDetails: true);

        Assert.True(redacted.TotalCount > 0);
        Assert.All(redacted.Items.Where(item => item.CustomerNameAr == "عميل مسجل"), item => Assert.Null(item.CustomerId));
        Assert.DoesNotContain(redacted.Items, item => item.CustomerNameAr.Contains("اختبار تقارير", StringComparison.Ordinal));
        Assert.Contains(authorized.Items, item => item.CustomerId.HasValue && item.CustomerNameAr.Contains("اختبار تقارير", StringComparison.Ordinal));
        await tx.RollbackAsync();
    }
}

public sealed class ReportsCustomerRedactionFactAttribute : FactAttribute
{
    public ReportsCustomerRedactionFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PHARMACORE_REPORTS_FIXTURE_CONNECTION_STRING")))
            Skip = "Set PHARMACORE_REPORTS_FIXTURE_CONNECTION_STRING to run customer redaction against the populated disposable reporting fixture.";
    }
}
