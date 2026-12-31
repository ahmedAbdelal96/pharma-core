using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using Npgsql;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Reports.Services;
using PharmaCore.Api.Modules.Employees.Services;
using Xunit.Abstractions;

namespace PharmaCore.IntegrationTests;

public sealed class ReportsReadOnlyDatabaseVerificationTests(ITestOutputHelper output)
{
    [ReportsReadOnlyDatabaseFact]
    public async Task Operating_result_reconciles_real_development_data_in_a_read_only_transaction()
    {
        var connectionString = Environment.GetEnvironmentVariable("PHARMACORE_REPORTS_READONLY_CONNECTION_STRING");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));
        var connection = new NpgsqlConnectionStringBuilder(connectionString);
        Assert.Equal("pharmacore_dev", connection.Database);
        await using var db = new PharmaCoreDbContext(new DbContextOptionsBuilder<PharmaCoreDbContext>().UseNpgsql(connectionString).Options);
        await db.Database.OpenConnectionAsync();
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SET TRANSACTION READ ONLY;");
        var calendar = new PharmacyCalendar(Options.Create(new PharmacyTimeOptions { TimeZoneId = "Africa/Cairo" }));
        var clock = new SystemClock();
        var service = new ReportsService(db, clock, calendar, new PharmaCore.Api.Modules.Sales.Services.SalesReportingReader(db, calendar),
            new PharmaCore.Api.Modules.Inventory.Services.InventoryReportingReader(db, calendar, clock), new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportReportingReader(db, Microsoft.Extensions.Options.Options.Create(new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportOptions())),
            new PharmaCore.Api.Modules.CashFinancial.Services.CashFinancialReportingReader(db, calendar), new EmployeeReportingReader(db));
        var businessDate = calendar.GetBusinessDate(clock.UtcNow);
        var result = await service.OperatingResultAsync(new(businessDate.Year, businessDate.Month, 1, 100), CancellationToken.None);
        static decimal Money(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(Money(result.Current.GrossSalesText) - Money(result.Current.SalesDiscountsText) - Money(result.Current.CommercialReturnsText), Money(result.Current.NetSalesText));
        Assert.Equal(result.Current.OperatingResultComplete, result.Current.OperatingResultText is not null);
        Assert.Equal(result.Current.GrossProfitComplete, result.Current.GrossProfitText is not null);
        await transaction.CommitAsync();
    }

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
        Assert.Contains("20261217220150_InventoryCostLayerFoundation", appliedMigrations);
        Assert.Contains("20261217221637_InventoryCostAllocationOrder", appliedMigrations);
        Assert.Contains("20261218080553_InventoryOpeningCostReview", appliedMigrations);
        Assert.Contains("20261218090739_InventoryLossClassification", appliedMigrations);
        Assert.Contains("20261218164758_InventoryCostLayerHistorySnapshots", appliedMigrations);
        Assert.Contains("20261218170837_InventoryCostLayerSnapshotSequence", appliedMigrations);
        Assert.Contains("20261218171340_ImportedOpeningCostLayerSources", appliedMigrations);
        await using (var command = db.Database.GetDbConnection().CreateCommand())
        {
            command.CommandText = "SELECT count(*) FROM pg_indexes WHERE schemaname = 'public' AND indexname = ANY(@names)";
            var parameter = command.CreateParameter(); parameter.ParameterName = "names"; parameter.Value = new[] { "ix_catalog_products_name_ar_trgm", "ix_catalog_products_name_en_trgm", "ix_catalog_products_scientific_name_trgm", "ix_product_identifiers_raw_value_trgm", "ix_catalog_products_legacy_source_id" }; command.Parameters.Add(parameter);
            Assert.Equal(5L, Convert.ToInt64(await command.ExecuteScalarAsync()));
        }

        var clock = new SystemClock();
        var calendar = new PharmacyCalendar(Options.Create(new PharmacyTimeOptions { TimeZoneId = "Africa/Cairo" }));
        var service = new ReportsService(db, clock, calendar, new PharmaCore.Api.Modules.Sales.Services.SalesReportingReader(db, calendar), new PharmaCore.Api.Modules.Inventory.Services.InventoryReportingReader(db, calendar, clock), new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportReportingReader(db, Microsoft.Extensions.Options.Options.Create(new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportOptions())), new PharmaCore.Api.Modules.CashFinancial.Services.CashFinancialReportingReader(db, calendar), new EmployeeReportingReader(db));
        var end = calendar.GetBusinessDate(clock.UtcNow);
        var start = end.AddDays(-29);
        var dashboard = await service.DashboardAsync(start, end, "day", CancellationToken.None);
        var currentValuation = await service.InventoryValuationAsync(new PharmaCore.Api.Modules.Reports.DTOs.InventoryValuationRequest(), CancellationToken.None);
        var historicalValuation = await service.InventoryValuationAsync(new PharmaCore.Api.Modules.Reports.DTOs.InventoryValuationRequest { AsOfBusinessDate = new DateOnly(2025, 1, 15) }, CancellationToken.None);
        var finance = await service.FinancialSummaryAsync(CancellationToken.None);
        var migration = await service.MigrationSummaryAsync(CancellationToken.None);
        var inventory = await service.StockAsync(null, null, 250, CancellationToken.None);
        var catalog = await service.CatalogAsync(new HashSet<string>(["reports.operational.view", "reports.migration.view", "reports.cost.view", "sales.receipt.reprint", "employees.list.view", "customers.view", "inventory.stock.view", "inventory.stores.view"]), CancellationToken.None);
        var salesAnalysis = await service.SalesAnalysisAsync(new PharmaCore.Api.Modules.Reports.DTOs.SalesAnalysisRequest(start, end, null, null, null, "postedAtUtc", "desc", 1, 25), CancellationToken.None);
        var operatingResult = await service.OperatingResultAsync(new PharmaCore.Api.Modules.Reports.DTOs.OperatingResultRequest(end.Year, end.Month, 1, 25), CancellationToken.None);
        var costing = await service.CostingSummaryAsync(start, end, null, CancellationToken.None);
        var inventoryLosses = await service.InventoryLossesAsync(new PharmaCore.Api.Modules.Reports.DTOs.InventoryLossesRequest(start, end, null, null, 1, 25), new HashSet<string>(["reports.cost.view", "employees.list.view"]), CancellationToken.None);
        var inventoryLossCsv = await service.ExportInventoryLossesCsvAsync(new PharmaCore.Api.Modules.Reports.DTOs.InventoryLossesRequest(start, end, null, null, 1, 25), new HashSet<string>(["reports.cost.view", "employees.list.view"]), CancellationToken.None);
        var stockReport = await service.StockAvailabilityAsync(new PharmaCore.Api.Modules.Reports.DTOs.StockAvailabilityRequest(null, null, null, null, "product", "asc", 1, 25), CancellationToken.None);
        var stockExpiryReport = await service.StockAvailabilityAsync(new PharmaCore.Api.Modules.Reports.DTOs.StockAvailabilityRequest(null, null, null, end.AddDays(30), "expiry", "asc", 1, 25, end), CancellationToken.None);
        var salesReader = new PharmaCore.Api.Modules.Sales.Services.SalesReportingReader(db, calendar);
        var inventoryReader = new PharmaCore.Api.Modules.Inventory.Services.InventoryReportingReader(db, calendar, clock);
        var salesScope = new PharmaCore.Api.Modules.Sales.Interfaces.SalesReportReadQuery(start, end, null, null, null, null, null, 1, 25, "day", true);
        var groupedSales = new Dictionary<PharmaCore.Api.Modules.Sales.Interfaces.SalesReportGroupDimension, PharmaCore.Api.Modules.Sales.Interfaces.SalesGroupedReadResult>();
        foreach (var dimension in Enum.GetValues<PharmaCore.Api.Modules.Sales.Interfaces.SalesReportGroupDimension>())
            groupedSales[dimension] = await salesReader.ReadGroupsAsync(new(salesScope, dimension, 1, 1000, true), CancellationToken.None);
        var stockScope = new PharmaCore.Api.Modules.Inventory.Interfaces.InventoryReportingQuery(null, null, null, null, null, null, null, 1, 25);
        var groupedStock = new Dictionary<PharmaCore.Api.Modules.Inventory.Interfaces.InventoryReportGroupDimension, PharmaCore.Api.Modules.Inventory.Interfaces.InventoryGroupedResult>();
        foreach (var dimension in Enum.GetValues<PharmaCore.Api.Modules.Inventory.Interfaces.InventoryReportGroupDimension>())
            groupedStock[dimension] = await inventoryReader.ReadGroupsAsync(new(stockScope, dimension, 1, 1000), CancellationToken.None);
        var historicalScope = new PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesReadQuery(null, new DateOnly(2025, 1, 15), new DateOnly(2025, 1, 15), null, null, null, null, null, null, 1, 25, true, true, true);
        var historicalGroups = new Dictionary<PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupDimension, PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupedResult>();
        foreach (var dimension in Enum.GetValues<PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupDimension>())
            historicalGroups[dimension] = await salesReader.ReadHistoricalGroupsAsync(new(historicalScope, dimension, dimension == PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupDimension.Actor ? "Cashier" : null, 1, 1000), CancellationToken.None);
        var history = await service.HistoricalSalesAsync(new PharmaCore.Api.Modules.Reports.DTOs.HistoricalSalesRequest(null, null, null, null, null, null, null, "insertedAt", "desc", 1, 25), CancellationToken.None);
        var salesCsv = await service.ExportSalesAnalysisCsvAsync(new PharmaCore.Api.Modules.Reports.DTOs.SalesAnalysisRequest(start, end, null, null, null, "postedAtUtc", "desc", 1, 25), CancellationToken.None);
        var stockCsv = await service.ExportStockCsvAsync(new PharmaCore.Api.Modules.Reports.DTOs.StockAvailabilityRequest(null, null, null, null, "product", "asc", 1, 25), CancellationToken.None);
        await Assert.ThrowsAsync<PharmaCore.Api.Common.Exceptions.ApplicationBlockedException>(() => service.ExportHistoricalSalesCsvAsync(new PharmaCore.Api.Modules.Reports.DTOs.HistoricalSalesRequest(null, null, null, null, null, null, null, "insertedAt", "desc", 1, 25), CancellationToken.None));
        var historyCsv = await service.ExportHistoricalSalesCsvAsync(new PharmaCore.Api.Modules.Reports.DTOs.HistoricalSalesRequest(null, new DateOnly(2025, 1, 15), new DateOnly(2025, 1, 15), null, null, null, null, "insertedAt", "desc", 1, 25), CancellationToken.None);
        var stockTimings = await MeasureAsync(() => service.StockAvailabilityAsync(new PharmaCore.Api.Modules.Reports.DTOs.StockAvailabilityRequest(null, null, null, null, "product", "asc", 1, 25), CancellationToken.None));
        var historyTimings = await MeasureAsync(() => service.HistoricalSalesAsync(new PharmaCore.Api.Modules.Reports.DTOs.HistoricalSalesRequest(null, null, null, null, null, null, null, "insertedAt", "desc", 1, 25), CancellationToken.None));
        var salesTimings = await MeasureAsync(() => service.SalesAnalysisAsync(new PharmaCore.Api.Modules.Reports.DTOs.SalesAnalysisRequest(start, end, null, null, null, "postedAtUtc", "desc", 1, 25), CancellationToken.None));
        var groupedSalesTimings = await MeasureAsync(async () => await salesReader.ReadGroupsAsync(new(salesScope, PharmaCore.Api.Modules.Sales.Interfaces.SalesReportGroupDimension.BusinessDate, 1, 25, true), CancellationToken.None));
        var groupedStockTimings = await MeasureAsync(async () => await inventoryReader.ReadGroupsAsync(new(stockScope, PharmaCore.Api.Modules.Inventory.Interfaces.InventoryReportGroupDimension.Unit, 1, 25), CancellationToken.None));
        Assert.Equal(start, dashboard.From);
        Assert.Equal(3385, currentValuation.TotalCount);
        Assert.Equal(3385, currentValuation.UnknownLayerCount);
        Assert.True(historicalValuation.IsHistorical);
        Assert.False(historicalValuation.HistoricalValuationAvailable);
        Assert.Equal(0, historicalValuation.TotalCount);
        Assert.Contains("غير متاح", historicalValuation.HistoricalValuationStatus);
        Assert.InRange(inventory.Count, 0, 250);
        Assert.Contains(catalog, item => item.Id == "sales.analysis");
        Assert.Contains(catalog, item => item.Id == "sales.legacy-activity");
        Assert.Contains(catalog, item => item.Id == "inventory.losses");
        Assert.InRange(salesAnalysis.Items.Count, 0, 25);
        Assert.Equal(end.Year, operatingResult.Current.Year);
        Assert.Equal(end.Month, operatingResult.Current.Month);
        Assert.InRange(operatingResult.TotalCategoryCount, 0, 100);
        Assert.True(operatingResult.Current.GrossProfitComplete || operatingResult.Current.GrossProfitText is null);
        Assert.True(operatingResult.Current.OperatingResultComplete || operatingResult.Current.OperatingResultText is null);
        Assert.False(operatingResult.ComparisonAvailable);
        Assert.InRange(stockReport.Items.Count, 0, 25);
        Assert.All(stockExpiryReport.Items, item => Assert.InRange(item.ExpiryDate!.Value, end, end.AddDays(30)));
        Assert.InRange(history.Items.Count, 0, 25);
        Assert.Equal(history.TotalLineCount, history.MappedProductLineCount + history.UnmappedProductLineCount);
        Assert.Equal(salesAnalysis.TotalCount, groupedSales[PharmaCore.Api.Modules.Sales.Interfaces.SalesReportGroupDimension.BusinessDate].FilteredInvoiceCount);
        Assert.Equal(salesAnalysis.TotalValueText, groupedSales[PharmaCore.Api.Modules.Sales.Interfaces.SalesReportGroupDimension.BusinessDate].FilteredInvoiceValueText);
        Assert.Equal(groupedSales[PharmaCore.Api.Modules.Sales.Interfaces.SalesReportGroupDimension.BusinessDate].FilteredLineCount,
            groupedSales[PharmaCore.Api.Modules.Sales.Interfaces.SalesReportGroupDimension.BusinessDate].Items.Sum(item => item.SaleLineCount));
        Assert.Equal(groupedSales[PharmaCore.Api.Modules.Sales.Interfaces.SalesReportGroupDimension.BusinessDate].FilteredLineValueText,
            groupedSales[PharmaCore.Api.Modules.Sales.Interfaces.SalesReportGroupDimension.BusinessDate].Items.Sum(item => decimal.Parse(item.LineValueText ?? "0", System.Globalization.CultureInfo.InvariantCulture)).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture));
        Assert.Equal(stockReport.TotalCount, groupedStock[PharmaCore.Api.Modules.Inventory.Interfaces.InventoryReportGroupDimension.Product].FilteredPositionCount);
        Assert.Equal(groupedStock[PharmaCore.Api.Modules.Inventory.Interfaces.InventoryReportGroupDimension.Product].FilteredPositionCount,
            groupedStock[PharmaCore.Api.Modules.Inventory.Interfaces.InventoryReportGroupDimension.Store].FilteredPositionCount);
        Assert.Equal(historicalGroups[PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupDimension.Product].FilteredHeaderCount,
            historicalGroups[PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupDimension.Customer].FilteredHeaderCount);
        Assert.Equal(historicalGroups[PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupDimension.Product].FilteredLineCount,
            historicalGroups[PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupDimension.Product].MappedLineCount + historicalGroups[PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupDimension.Product].UnmappedLineCount);
        if (groupedSales[PharmaCore.Api.Modules.Sales.Interfaces.SalesReportGroupDimension.Product].Items.FirstOrDefault() is { } productGroup)
        {
            var detail = await salesReader.ReadGroupDetailsAsync(new(new(salesScope, PharmaCore.Api.Modules.Sales.Interfaces.SalesReportGroupDimension.Product, 1, 1, true), productGroup.Key, 1, 100), CancellationToken.None);
            Assert.Equal(productGroup.SaleLineCount, detail.TotalCount);
            Assert.Equal(productGroup.LineValueText, detail.GrainValueText);
        }
        if (groupedStock[PharmaCore.Api.Modules.Inventory.Interfaces.InventoryReportGroupDimension.Product].Items.FirstOrDefault() is { } stockGroup)
        {
            var detail = await inventoryReader.ReadGroupDetailsAsync(new(new(stockScope, PharmaCore.Api.Modules.Inventory.Interfaces.InventoryReportGroupDimension.Product, 1, 1), stockGroup.Key, 1, 100), CancellationToken.None);
            Assert.Equal(stockGroup.PositionCount, detail.TotalCount);
        }
        if (historicalGroups[PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupDimension.Customer].Items.FirstOrDefault() is { } historyGroup)
        {
            var detailQuery = historicalScope with { GroupDimension = PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupDimension.Customer, GroupKey = historyGroup.Key };
            var detail = await salesReader.ReadHistoricalAsync(detailQuery, CancellationToken.None);
            Assert.Equal(historyGroup.HeaderCount, detail.TotalCount);
            Assert.Equal(historyGroup.LineCount, detail.TotalLineCount);
        }
        if (historicalGroups[PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupDimension.Product].Items.FirstOrDefault() is { } historyProductGroup)
        {
            var detailQuery = historicalScope with { GroupDimension = PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupDimension.Product, GroupKey = historyProductGroup.Key };
            var detail = await salesReader.ReadHistoricalAsync(detailQuery, CancellationToken.None);
            Assert.Equal(historyProductGroup.HeaderCount, detail.TotalCount);
            Assert.Equal(historyProductGroup.LineCount, detail.TotalLineCount);
            Assert.Equal(historyProductGroup.MappedLineCount, detail.MappedProductLineCount);
        }
        var historicalGroupPage = await salesReader.ReadHistoricalGroupsAsync(new(historicalScope, PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupDimension.Customer, null, 999, 1), CancellationToken.None);
        Assert.Equal(historicalGroups[PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupDimension.Customer].TotalGroupCount, historicalGroupPage.TotalGroupCount);
        Assert.Equal(historicalGroups[PharmaCore.Api.Modules.Sales.Interfaces.HistoricalSalesGroupDimension.Customer].FilteredHeaderCount, historicalGroupPage.FilteredHeaderCount);
        Assert.StartsWith("\uFEFF", salesCsv);
        Assert.True(costing.InventoryPositionCount >= 0);
        Assert.True(costing.UnknownCostPositionCount >= 0);
        Assert.False(costing.SaleCostCoverageComplete);
        Assert.InRange(inventoryLosses.Items.Count, 0, 25);
        Assert.Equal(inventoryLosses.TotalCount, inventoryLosses.KnownCostCount + inventoryLosses.UnknownCostCount);
        Assert.StartsWith("التاريخ,الصنف", inventoryLossCsv);
        Assert.StartsWith("\uFEFF", stockCsv);
        Assert.StartsWith("\uFEFF", historyCsv);
        Assert.Contains("معرف الكاشير بالمصدر", historyCsv);
        output.WriteLine($"READ ONLY database=pharmacore_dev period={start:yyyy-MM-dd}..{end:yyyy-MM-dd} sales={dashboard.PostedSalesCount} saleTotal={dashboard.PostedSalesValueText} returns={dashboard.PostedReturnsCount} receipts={dashboard.PostedPurchaseReceiptsCount} stockPositionsAvailable={dashboard.AvailableStockPositions} zeroPositions={dashboard.ZeroStockPositions} expiring={dashboard.ExpiredPositions}/{dashboard.NearExpiryPositions} activeAccounts={finance.ActiveCashAccounts} cashLedger={finance.ConfirmedCashBalanceText} receivable={finance.CustomerReceivableText} supplierPayable={finance.SupplierPayableText} legacyFinancialEvidence={migration.LegacyFinancialEvidenceRows} legacyFinancialNeedsReview={migration.LegacyFinancialReviewRows} legacySalesRows={migration.SourceSalesRows} legacyPurchaseRows={migration.SourcePurchaseRows} salesReportTotal={salesAnalysis.TotalCount} stockReportTotal={stockReport.TotalCount} historyReportTotal={history.TotalCount} historyLines={history.TotalLineCount} historyMappedLines={history.MappedProductLineCount}");
        WriteTiming("sales-analysis-service", salesTimings);
        WriteTiming("stock-availability-service", stockTimings);
        WriteTiming("historical-sales-service", historyTimings);
        WriteTiming("sales-groups-business-date", groupedSalesTimings);
        WriteTiming("inventory-groups-unit", groupedStockTimings);
        output.WriteLine($"GROUPED reconciliation=matched sales={groupedSales.Count} stock={groupedStock.Count} salesInvoices={groupedSales[PharmaCore.Api.Modules.Sales.Interfaces.SalesReportGroupDimension.BusinessDate].FilteredInvoiceCount} stockPositions={groupedStock[PharmaCore.Api.Modules.Inventory.Interfaces.InventoryReportGroupDimension.Unit].FilteredPositionCount}");
        await WritePlanAsync(db, output, "sales-store-groups", "EXPLAIN (ANALYZE, BUFFERS, FORMAT TEXT) SELECT store_location_id, count(*), sum(total) FROM sale_documents WHERE status='Posted' AND posted_at_utc >= now() - interval '30 days' GROUP BY store_location_id");
        await WritePlanAsync(db, output, "inventory-position-groups", "EXPLAIN (ANALYZE, BUFFERS, FORMAT TEXT) SELECT i.catalog_product_id, i.store_location_id, i.unit_definition_id, count(*), sum(b.quantity) FROM stock_identities i JOIN stock_balances b ON b.stock_identity_id=i.id GROUP BY i.catalog_product_id, i.store_location_id, i.unit_definition_id");
        await WritePlanAsync(db, output, "historical-sales-customer-groups", "EXPLAIN (ANALYZE, BUFFERS, FORMAT TEXT) SELECT e.\"SourceTable\", e.\"CustomerId\", count(*), sum((SELECT count(*) FROM legacy_sales_line_evidence l WHERE l.\"DocumentId\"=e.\"Id\")), sum((SELECT count(*) FROM legacy_sales_line_evidence l WHERE l.\"DocumentId\"=e.\"Id\" AND l.\"CatalogProductId\" IS NOT NULL)) FROM legacy_sales_evidence e WHERE e.\"SourceTable\" IN ('Sales_header','Back_sales_header') AND e.\"SourceInsertedAt\" >= timestamptz '2025-01-15 00:00:00+00' AND e.\"SourceInsertedAt\" < timestamptz '2025-01-16 00:00:00+00' GROUP BY e.\"SourceTable\",e.\"CustomerId\"");
        await transaction.RollbackAsync();
    }

    private static async Task WritePlanAsync(PharmaCoreDbContext db, ITestOutputHelper output, string name, string sql)
    {
        await using var command = db.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        await using var reader = await command.ExecuteReaderAsync();
        var lines = new List<string>();
        while (await reader.ReadAsync()) lines.Add(reader.GetString(0));
        output.WriteLine($"PLAN name={name} {string.Join(" | ", lines)}");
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
        var ordered = samples.Skip(1).Order().ToArray();
        double Percentile(double percentile) => ordered[(int)Math.Ceiling(percentile * ordered.Length) - 1];
        output.WriteLine($"TIMING layer=application-service report={name} samples={samples.Length} coldFirstMs={samples[0]:F1} warmSamples={ordered.Length} warmP50Ms={Percentile(0.50):F1} warmP95Ms={Percentile(0.95):F1} warmMaxMs={ordered[^1]:F1} mode=sequential-read-only");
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
