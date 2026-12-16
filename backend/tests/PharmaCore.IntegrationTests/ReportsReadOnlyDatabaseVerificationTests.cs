using Microsoft.EntityFrameworkCore;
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

        var clock = new SystemClock();
        var calendar = new PharmacyCalendar(Options.Create(new PharmacyTimeOptions { TimeZoneId = "Africa/Cairo" }));
        var service = new ReportsService(db, clock, calendar);
        var end = calendar.GetBusinessDate(clock.UtcNow);
        var start = end.AddDays(-29);
        var dashboard = await service.DashboardAsync(start, end, "day", CancellationToken.None);
        var finance = await service.FinancialSummaryAsync(CancellationToken.None);
        var migration = await service.MigrationSummaryAsync(CancellationToken.None);
        var inventory = await service.StockAsync(null, null, 250, CancellationToken.None);
        Assert.Equal(start, dashboard.From);
        Assert.InRange(inventory.Count, 0, 250);
        output.WriteLine($"READ ONLY database=pharmacore_dev period={start:yyyy-MM-dd}..{end:yyyy-MM-dd} sales={dashboard.PostedSalesCount} saleTotal={dashboard.PostedSalesValueText} returns={dashboard.PostedReturnsCount} receipts={dashboard.PostedPurchaseReceiptsCount} stockPositionsAvailable={dashboard.AvailableStockPositions} zeroPositions={dashboard.ZeroStockPositions} expiring={dashboard.ExpiredPositions}/{dashboard.NearExpiryPositions} activeAccounts={finance.ActiveCashAccounts} cashLedger={finance.ConfirmedCashBalanceText} receivable={finance.CustomerReceivableText} supplierPayable={finance.SupplierPayableText} legacyFinancialEvidence={migration.LegacyFinancialEvidenceRows} legacyFinancialNeedsReview={migration.LegacyFinancialReviewRows} legacySalesRows={migration.SourceSalesRows} legacyPurchaseRows={migration.SourcePurchaseRows} inventoryPage={inventory.Count}");
        await transaction.RollbackAsync();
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
