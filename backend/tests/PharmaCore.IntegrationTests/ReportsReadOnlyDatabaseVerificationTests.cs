using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using Npgsql;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Reports.Services;
using Xunit.Abstractions;

namespace PharmaCore.IntegrationTests;

public sealed class ReportsReadOnlyDatabaseVerificationTests(ITestOutputHelper output)
{
    [ReportsReadOnlyDatabaseFact]
    public async Task Reports_projection_runs_read_only_against_the_authoritative_local_database()
    {
        var connectionString = Environment.GetEnvironmentVariable("PHARMACORE_REPORTS_READONLY_CONNECTION_STRING");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));
        var connection = new NpgsqlConnectionStringBuilder(connectionString);
        Assert.Equal("pharmacore_dev", connection.Database);
        await using var db = new PharmaCoreDbContext(new DbContextOptionsBuilder<PharmaCoreDbContext>().UseNpgsql(connectionString).Options);
        await db.Database.OpenConnectionAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY;");
        await using (var command = db.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText = "SELECT current_database(), current_setting('transaction_read_only')";
            await using var reader = await command.ExecuteReaderAsync();
            Assert.True(await reader.ReadAsync());
            Assert.Equal("pharmacore_dev", reader.GetString(0));
            Assert.Equal("on", reader.GetString(1));
        }
        var appliedMigrations = (await db.Database.GetAppliedMigrationsAsync()).ToHashSet(StringComparer.Ordinal);
        Assert.Contains("20261216115639_CatalogSearchIndexes", appliedMigrations);
        Assert.Contains("20261216215914_ReportsUserPreferences", appliedMigrations);
        await using (var command = db.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText = "SELECT count(*) FROM pg_indexes WHERE schemaname = 'public' AND indexname = ANY(@names)";
            var parameter = command.CreateParameter(); parameter.ParameterName = "names"; parameter.Value = new[] { "ix_catalog_products_name_ar_trgm", "ix_catalog_products_name_en_trgm", "ix_catalog_products_scientific_name_trgm", "ix_product_identifiers_raw_value_trgm", "ix_catalog_products_legacy_source_id" }; command.Parameters.Add(parameter);
            Assert.Equal(5L, Convert.ToInt64(await command.ExecuteScalarAsync()));
        }

        var clock = new SystemClock();
        var calendar = new PharmacyCalendar(Options.Create(new PharmacyTimeOptions { TimeZoneId = "Africa/Cairo" }));
        var service = new ReportsService(db, clock, calendar);
        var end = calendar.GetBusinessDate(clock.UtcNow);
        var start = end.AddDays(-29);
        var dashboard = await service.DashboardAsync(start, end, "day", CancellationToken.None);
        var finance = await service.FinancialSummaryAsync(CancellationToken.None);
        var migration = await service.MigrationSummaryAsync(CancellationToken.None);
        var inventory = await service.StockAsync(null, null, 250, CancellationToken.None);
        var catalog = await service.CatalogAsync(new HashSet<string>(["reports.operational.view", "reports.migration.view", "sales.receipt.reprint", "employees.list.view", "customers.view", "inventory.stock.view", "inventory.stores.view"]), CancellationToken.None);
        var salesAnalysis = await service.SalesAnalysisAsync(new PharmaCore.Api.Modules.Reports.DTOs.SalesAnalysisRequest(start, end, null, null, null, "postedAtUtc", "desc", 1, 25), CancellationToken.None);
        var stockReport = await service.StockAvailabilityAsync(new PharmaCore.Api.Modules.Reports.DTOs.StockAvailabilityRequest(null, null, null, null, "product", "asc", 1, 25), CancellationToken.None);
        var stockExpiryReport = await service.StockAvailabilityAsync(new PharmaCore.Api.Modules.Reports.DTOs.StockAvailabilityRequest(null, null, null, end.AddDays(30), "expiry", "asc", 1, 25, end), CancellationToken.None);
        var history = await service.HistoricalSalesAsync(new PharmaCore.Api.Modules.Reports.DTOs.HistoricalSalesRequest(null, null, null, null, null, null, null, "insertedAt", "desc", 1, 25), CancellationToken.None);
        var salesCsv = await service.ExportSalesAnalysisCsvAsync(new PharmaCore.Api.Modules.Reports.DTOs.SalesAnalysisRequest(start, end, null, null, null, "postedAtUtc", "desc", 1, 25), CancellationToken.None);
        var stockCsv = await service.ExportStockCsvAsync(new PharmaCore.Api.Modules.Reports.DTOs.StockAvailabilityRequest(null, null, null, null, "product", "asc", 1, 25), CancellationToken.None);
        await Assert.ThrowsAsync<PharmaCore.Api.Common.Exceptions.ApplicationBlockedException>(() => service.ExportHistoricalSalesCsvAsync(new PharmaCore.Api.Modules.Reports.DTOs.HistoricalSalesRequest(null, null, null, null, null, null, null, "insertedAt", "desc", 1, 25), CancellationToken.None));
        var historyCsv = await service.ExportHistoricalSalesCsvAsync(new PharmaCore.Api.Modules.Reports.DTOs.HistoricalSalesRequest(null, new DateOnly(2025, 1, 15), new DateOnly(2025, 1, 15), null, null, null, null, "insertedAt", "desc", 1, 25), CancellationToken.None);
        var stockTimings = await MeasureAsync(() => service.StockAvailabilityAsync(new PharmaCore.Api.Modules.Reports.DTOs.StockAvailabilityRequest(null, null, null, null, "product", "asc", 1, 25), CancellationToken.None));
        var historyTimings = await MeasureAsync(() => service.HistoricalSalesAsync(new PharmaCore.Api.Modules.Reports.DTOs.HistoricalSalesRequest(null, null, null, null, null, null, null, "insertedAt", "desc", 1, 25), CancellationToken.None));
        var salesTimings = await MeasureAsync(() => service.SalesAnalysisAsync(new PharmaCore.Api.Modules.Reports.DTOs.SalesAnalysisRequest(start, end, null, null, null, "postedAtUtc", "desc", 1, 25), CancellationToken.None));
        Assert.Equal(start, dashboard.From);
        Assert.InRange(inventory.Count, 0, 250);
        Assert.Contains(catalog, item => item.Id == "sales.analysis");
        Assert.Contains(catalog, item => item.Id == "sales.legacy-activity");
        Assert.InRange(salesAnalysis.Items.Count, 0, 25);
        Assert.InRange(stockReport.Items.Count, 0, 25);
        Assert.All(stockExpiryReport.Items, item => Assert.InRange(item.ExpiryDate!.Value, end, end.AddDays(30)));
        Assert.InRange(history.Items.Count, 0, 25);
        Assert.Equal(history.TotalLineCount, history.MappedProductLineCount + history.UnmappedProductLineCount);
        Assert.StartsWith("\uFEFF", salesCsv);
        Assert.StartsWith("\uFEFF", stockCsv);
        Assert.StartsWith("\uFEFF", historyCsv);
        Assert.Contains("معرف الكاشير بالمصدر", historyCsv);
        output.WriteLine($"READ ONLY database=pharmacore_dev period={start:yyyy-MM-dd}..{end:yyyy-MM-dd} sales={dashboard.PostedSalesCount} saleTotal={dashboard.PostedSalesValueText} returns={dashboard.PostedReturnsCount} receipts={dashboard.PostedPurchaseReceiptsCount} stockPositionsAvailable={dashboard.AvailableStockPositions} zeroPositions={dashboard.ZeroStockPositions} expiring={dashboard.ExpiredPositions}/{dashboard.NearExpiryPositions} activeAccounts={finance.ActiveCashAccounts} cashLedger={finance.ConfirmedCashBalanceText} receivable={finance.CustomerReceivableText} supplierPayable={finance.SupplierPayableText} legacyFinancialEvidence={migration.LegacyFinancialEvidenceRows} legacyFinancialNeedsReview={migration.LegacyFinancialReviewRows} legacySalesRows={migration.SourceSalesRows} legacyPurchaseRows={migration.SourcePurchaseRows} salesReportTotal={salesAnalysis.TotalCount} stockReportTotal={stockReport.TotalCount} historyReportTotal={history.TotalCount} historyLines={history.TotalLineCount} historyMappedLines={history.MappedProductLineCount}");
        WriteTiming("sales-analysis-service", salesTimings);
        WriteTiming("stock-availability-service", stockTimings);
        WriteTiming("historical-sales-service", historyTimings);
        await transaction.RollbackAsync();
    }

    private static async Task<double[]> MeasureAsync(Func<Task> operation)
    {
        var elapsed = new double[30];
        for (var i = 0; i < elapsed.Length; i++)
        {
            var timer = Stopwatch.StartNew();
            await operation();
            elapsed[i] = timer.Elapsed.TotalMilliseconds;
        }
        return elapsed;
    }

    private void WriteTiming(string name, double[] samples)
    {
        var ordered = samples.Order().ToArray();
        double Percentile(double percentile) => ordered[(int)Math.Ceiling(percentile * ordered.Length) - 1];
        output.WriteLine($"TIMING layer=application-service report={name} samples={samples.Length} firstMs={samples[0]:F1} warmP50Ms={Percentile(0.50):F1} warmP95Ms={Percentile(0.95):F1} warmMaxMs={ordered[^1]:F1} mode=sequential-read-only");
    }
}

public sealed class ReportsReadOnlyDatabaseFactAttribute : FactAttribute
{
    public ReportsReadOnlyDatabaseFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PHARMACORE_REPORTS_READONLY_CONNECTION_STRING")))
            Skip = "Set PHARMACORE_REPORTS_READONLY_CONNECTION_STRING to run the read-only pharmacore_dev verification.";
    }
}
