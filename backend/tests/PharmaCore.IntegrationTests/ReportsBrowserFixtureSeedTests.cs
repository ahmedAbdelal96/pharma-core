using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Customers.Entities;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Identity.Services;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Services;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.Platform.Entities;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.Sales.Interfaces;
using PharmaCore.Api.Modules.Sales.Services;
using Xunit.Abstractions;

namespace PharmaCore.IntegrationTests;

public sealed class ReportsBrowserFixtureSeedTests(ITestOutputHelper output)
{
    [ReportsBrowserFixtureFact]
    public async Task Customer_grouping_reconciles_for_populated_operational_sales()
    {
        var connectionString = Environment.GetEnvironmentVariable("PHARMACORE_REPORTS_FIXTURE_CONNECTION_STRING");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));
        await Seed_representative_report_rows_only_in_a_named_disposable_database();
        var options = new DbContextOptionsBuilder<PharmaCoreDbContext>().UseNpgsql(connectionString).Options;
        await using var db = new PharmaCoreDbContext(options);
        var calendar = new PharmacyCalendar(Options.Create(new PharmacyTimeOptions { TimeZoneId = "Africa/Cairo" }));
        var to = calendar.GetBusinessDate(DateTimeOffset.UtcNow);
        var from = to.AddDays(-69);
        var fixtureSales = await db.SaleDocuments.Where(item => item.IdempotencyKey.StartsWith("browser-report-fixture:v1:"))
            .OrderBy(item => item.DocumentNumber).ToListAsync();
        Assert.Equal(70, fixtureSales.Count);
        var firstFixtureInstant = calendar.GetStartOfBusinessDateUtc(from).AddHours(12);
        for (var index = 0; index < fixtureSales.Count; index++)
        {
            fixtureSales[index].CreatedAtUtc = firstFixtureInstant.AddDays(index);
            fixtureSales[index].PostedAtUtc = firstFixtureInstant.AddDays(index);
        }
        await db.SaveChangesAsync();
        var scope = new SalesReportReadQuery(from, to, null, null, null, null, null, 1, 25, "day", true);

        var result = await new SalesReportingReader(db, calendar).ReadGroupsAsync(
            new SalesGroupedReadQuery(scope, SalesReportGroupDimension.Customer, 1, 25, true));

        var expectedPopulation = await db.SaleDocuments.CountAsync(item =>
            item.Status == SaleDocumentStatus.Posted &&
            item.PostedAtUtc >= calendar.GetStartOfBusinessDateUtc(from) &&
            item.PostedAtUtc < calendar.GetStartOfBusinessDateUtc(to.AddDays(1)));
        Assert.True(result.TotalGroupCount > 1);
        Assert.Equal(expectedPopulation, result.FilteredInvoiceCount);
        Assert.Equal(expectedPopulation, result.Items.Sum(item => item.InvoiceCount));
    }

    [ReportsBrowserFixtureFact]
    public async Task Seed_representative_report_rows_only_in_a_named_disposable_database()
    {
        var connectionString = Environment.GetEnvironmentVariable("PHARMACORE_REPORTS_FIXTURE_CONNECTION_STRING");
        Assert.False(string.IsNullOrWhiteSpace(connectionString));
        var connection = new NpgsqlConnectionStringBuilder(connectionString);
        Assert.StartsWith("pharmacore_test_reports_", connection.Database, StringComparison.OrdinalIgnoreCase);

        await using var db = new PharmaCoreDbContext(new DbContextOptionsBuilder<PharmaCoreDbContext>().UseNpgsql(connectionString).Options);
        await db.Database.MigrateAsync();
        // This fixture is disposable and intentionally rebuilt for each scenario.
        // Keeping only migration history makes repeated runs independent of leftovers.
        await db.Database.ExecuteSqlRawAsync("""
            DO $$
            DECLARE table_names text;
            BEGIN
                SELECT string_agg(format('%I.%I', schemaname, tablename), ', ')
                INTO table_names
                FROM pg_tables
                WHERE schemaname = 'public' AND tablename <> '__EFMigrationsHistory';
                IF table_names IS NOT NULL THEN
                    EXECUTE 'TRUNCATE TABLE ' || table_names || ' RESTART IDENTITY CASCADE';
                END IF;
            END $$;
            """);
        await new IdentityCatalogSeeder(db).SeedAsync();
        db.PlatformInstallations.Add(new PlatformInstallation
        {
            Id = Guid.Parse("7bc503d5-85c7-4f3f-b7a4-2d8159b37e4d"),
            ProductName = "PharmaCore",
            EnvironmentName = "Development",
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync();
        var calendar = new PharmacyCalendar(Options.Create(new PharmacyTimeOptions { TimeZoneId = "Africa/Cairo" }));
        var browserOwner = await db.UserAccounts.SingleOrDefaultAsync(item => item.Username == "reports-browser-owner");
        if (browserOwner is not null)
        {
            var browserCredential = await db.UserCredentials.SingleAsync(item => item.UserAccountId == browserOwner.Id);
            browserCredential.MustChangeOnNextLogin = false;
            await db.SaveChangesAsync();
        }
        if (await db.SaleDocuments.AnyAsync(item => item.IdempotencyKey.StartsWith("browser-report-fixture:v1:")))
        {
            var existingFixtureBusinessDate = calendar.GetBusinessDate(DateTimeOffset.UtcNow);
            var firstFixtureInstant = calendar.GetStartOfBusinessDateUtc(existingFixtureBusinessDate.AddDays(-69)).AddHours(12);
            var existingSales = await db.SaleDocuments.Where(item => item.IdempotencyKey.StartsWith("browser-report-fixture:v1:"))
                .OrderBy(item => item.DocumentNumber).ToListAsync();
            Assert.Equal(70, existingSales.Count);
            for (var index = 0; index < existingSales.Count; index++)
            {
                existingSales[index].CreatedAtUtc = firstFixtureInstant.AddDays(index);
                existingSales[index].PostedAtUtc = firstFixtureInstant.AddDays(index);
            }
            var existingFixtureSaleIds = existingSales.Select(item => item.Id).ToArray();
            var existingFixtureLines = await db.SaleLines.Where(item => existingFixtureSaleIds.Contains(item.SaleDocumentId)).ToListAsync();
            foreach (var line in existingFixtureLines)
            {
                line.GrossAmount = line.LineTotal;
                line.GrossAmountText = line.LineTotalText;
            }
            await db.StockIdentities.Where(item => item.StockIdentityKey.StartsWith("reports-browser-fixture:"))
                .ExecuteUpdateAsync(update => update.SetProperty(item => item.BatchIdentityStatus, BatchIdentityStatus.ExpiryOnly));
            // Keep the browser fixture repeatable if another scenario changed
            // the primary store in this disposable database.
            await db.StoreLocations.Where(item => item.IsPrimary)
                .ExecuteUpdateAsync(update => update.SetProperty(item => item.IsPrimary, false));
            await db.StoreLocations.Where(item => item.Code == "RPT-DEMO-MAIN")
                .ExecuteUpdateAsync(update => update.SetProperty(item => item.IsPrimary, true));
            var saleCount = await db.SaleDocuments.CountAsync(item => item.IdempotencyKey.StartsWith("browser-report-fixture:v1:"));
            var historicalCount = await db.LegacySalesEvidence.CountAsync(item => item.SourceLineageId == "reports-browser-fixture-v1");
            var historicalLineCount = await db.LegacySalesLineEvidence.CountAsync(item => item.Document.SourceLineageId == "reports-browser-fixture-v1");
            Assert.Equal(70, saleCount);
            Assert.Equal(3, historicalCount);
            Assert.Equal(3, historicalLineCount);
            await db.SaveChangesAsync();
            await AssertInventorySellabilityAsync(db);
            output.WriteLine($"Validated and aligned disposable browser report fixture dates to the configured pharmacy calendar. sales={saleCount}, history={historicalCount}, historyLines={historicalLineCount}.");
            return;
        }

        var owner = await db.UserAccounts.OrderBy(item => item.CreatedAtUtc).FirstOrDefaultAsync();
        if (owner is null)
        {
            var previousTestConnection = Environment.GetEnvironmentVariable("PHARMACORE_TEST_CONNECTION_STRING");
            try
            {
                Environment.SetEnvironmentVariable("PHARMACORE_TEST_CONNECTION_STRING", connectionString);
                await using var factory = new PharmaCoreWebApplicationFactory();
                await using var bootstrapScope = factory.Services.CreateAsyncScope();
                await bootstrapScope.ServiceProvider.GetRequiredService<IBootstrapService>().BootstrapAsync(new BootstrapRequest("reports-browser-owner", "مالك اختبار تقارير المتصفح", "ReportsBrowser123!"));
            }
            finally
            {
                Environment.SetEnvironmentVariable("PHARMACORE_TEST_CONNECTION_STRING", previousTestConnection);
            }
            owner = await db.UserAccounts.OrderBy(item => item.CreatedAtUtc).FirstOrDefaultAsync();
        }
        Assert.NotNull(owner);
        if (owner.Username == "reports-browser-owner")
        {
            var credential = await db.UserCredentials.SingleAsync(item => item.UserAccountId == owner.Id);
            credential.MustChangeOnNextLogin = false;
            await db.SaveChangesAsync();
        }
        var now = DateTimeOffset.UtcNow;
        var primaryStore = new StoreLocation { Id = Guid.NewGuid(), Code = "RPT-DEMO-MAIN", NameAr = "مخزن اختبار التقارير الرئيسي", Lifecycle = StoreLocationLifecycle.Active, IsPrimary = true, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var secondStore = new StoreLocation { Id = Guid.NewGuid(), Code = "RPT-DEMO-BRANCH", NameAr = "مخزن اختبار التقارير الفرعي", Lifecycle = StoreLocationLifecycle.Active, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var unit = new UnitDefinition { Id = Guid.NewGuid(), NameAr = "علبة اختبار", NameEn = "Test box", Code = "RPT-BOX", CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
        var customer = new Customer { Id = Guid.NewGuid(), Code = "RPT-CUST-001", NameAr = "عميل اختبار تقارير", NameEn = "Reports test customer", IsActive = true, CreditEligible = false, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };

        var productNames = new[]
        {
            "باراسيتامول 500 مجم أقراص عبوة 20 قرص",
            "مضاد حيوي اختبار التقارير شراب للأطفال",
            "فيتامين د3 تركيز 1000 وحدة دولية كبسولات",
            "محلول ملحي معقم للاستنشاق عبوات طويلة الاسم للاختبار البصري"
        };
        var products = productNames.Select((name, index) => new CatalogProduct { Id = Guid.NewGuid(), NameAr = name, NameEn = $"Reports browser product {index + 1}", Lifecycle = ProductLifecycle.Active, IsExpiryTracked = false, UnitEvidenceStatus = UnitEvidenceStatus.Approved, CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now }).ToArray();
        var packagings = products.Select(product =>
        {
            var packaging = new ProductPackagingDefinition { Id = Guid.NewGuid(), CatalogProductId = product.Id, VersionNumber = 1, Status = PackagingDefinitionStatus.Approved, ValidationStatus = PackagingValidationStatus.Valid, Provenance = "TEST_FIXTURE", EffectiveFromUtc = now, CreatedByUserId = owner.Id, ApprovedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
            packaging.Levels.Add(new ProductPackagingLevel { Id = Guid.NewGuid(), ProductPackagingDefinitionId = packaging.Id, UnitDefinitionId = unit.Id, LevelOrder = 1, UnitsPerReferenceUnit = 1m, Sellable = true, Purchasable = true });
            return packaging;
        }).ToArray();
        var prices = products.Select((product, index) => new ProductSalePrice { Id = Guid.NewGuid(), CatalogProductId = product.Id, UnitDefinitionId = unit.Id, Price = 12.5m + index, Currency = "EGP", Status = SalePriceStatus.Active, EffectiveFromUtc = now.AddDays(-90), CreatedByUserId = owner.Id, CreatedAtUtc = now }).ToArray();
        var stockIdentities = new List<StockIdentity>();
        var stockBalances = new List<StockBalance>();
        for (var index = 0; index < products.Length * 2; index++)
        {
            var store = index < products.Length ? primaryStore : secondStore;
            var productIndex = index % products.Length;
            var identity = new StockIdentity { Id = Guid.NewGuid(), CatalogProductId = products[productIndex].Id, StoreLocationId = store.Id, UnitDefinitionId = unit.Id, ExpiryDate = (index % 5) switch { 0 => DateOnly.FromDateTime(now.UtcDateTime).AddDays(-4), 1 => DateOnly.FromDateTime(now.UtcDateTime).AddDays(18), 2 => DateOnly.FromDateTime(now.UtcDateTime).AddDays(74), _ => DateOnly.FromDateTime(now.UtcDateTime).AddDays(240) }, BatchIdentityStatus = BatchIdentityStatus.ExpiryOnly, StockIdentityKey = $"reports-browser-fixture:{index:D2}", Provenance = "MODERN", CreatedByUserId = owner.Id, UpdatedByUserId = owner.Id, CreatedAtUtc = now, UpdatedAtUtc = now };
            stockIdentities.Add(identity);
            var isZero = index == 7;
            stockBalances.Add(new StockBalance { Id = Guid.NewGuid(), StockIdentityId = identity.Id, Quantity = isZero ? 0m : (99m + index) / 8m, ExactQuantityNumerator = isZero ? "0" : (99 + index).ToString(), ExactQuantityDenominator = isZero ? "1" : "8", Status = isZero ? InventoryStockStatus.EstablishedZero : InventoryStockStatus.Available, EvidenceSource = "REPORT_BROWSER_TEST_FIXTURE", AsOfUtc = now.AddDays(-1), UpdatedAtUtc = now });
        }

        var sales = new List<SaleDocument>();
        var saleLines = new List<SaleLine>();
        var payments = new List<SalePaymentAllocation>();
        var fixtureBusinessDate = calendar.GetBusinessDate(now);
        var firstOperationalDate = calendar.GetStartOfBusinessDateUtc(fixtureBusinessDate.AddDays(-69)).AddHours(12);
        for (var index = 0; index < 70; index++)
        {
            var productIndex = index % products.Length;
            var saleId = Guid.NewGuid();
            var lineId = Guid.NewGuid();
            var price = prices[productIndex].Price;
            var posted = firstOperationalDate.AddDays(index);
            var totalText = price.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            sales.Add(new SaleDocument { Id = saleId, DocumentNumber = 800000 + index, StoreLocationId = index % 4 == 0 ? secondStore.Id : primaryStore.Id, CustomerId = index % 3 == 0 ? customer.Id : null, Status = SaleDocumentStatus.Posted, Currency = "EGP", Total = price, TotalText = totalText, IdempotencyKey = $"browser-report-fixture:v1:{index:D3}", RequestFingerprint = $"reports-browser:{index:D3}", ActorUserId = owner.Id, CreatedAtUtc = posted, PostedAtUtc = posted, CashReceivedText = index % 2 == 0 ? totalText : null, CashChangeText = "0", ReceiptSnapshotJson = "{}" });
            saleLines.Add(new SaleLine { Id = lineId, SaleDocumentId = saleId, LineNumber = 1, CatalogProductId = products[productIndex].Id, UnitDefinitionId = unit.Id, StockIdentityId = stockIdentities[index % products.Length].Id, PriceId = prices[productIndex].Id, ProductNameArSnapshot = products[productIndex].NameAr, UnitNameArSnapshot = unit.NameAr, QuantityText = index % 9 == 0 ? "0.5" : "1", ExactQuantityNumerator = index % 9 == 0 ? "1" : "1", ExactQuantityDenominator = index % 9 == 0 ? "2" : "1", UnitPrice = price, UnitPriceText = totalText, GrossAmount = price, GrossAmountText = totalText, LineTotal = price, LineTotalText = totalText, PackagingDefinitionId = packagings[productIndex].Id, PackagingVersionNumber = 1 });
            if (index % 2 == 0) payments.Add(new SalePaymentAllocation { Id = Guid.NewGuid(), SaleDocumentId = saleId, Method = "CashDrawer", Amount = price, AmountText = totalText });
        }
        var originalSale = sales[3];
        var originalLine = saleLines[3];
        var returnDoc = new SaleReturn { Id = Guid.NewGuid(), DocumentNumber = 810001, OriginalSaleId = originalSale.Id, Status = SaleReturnStatus.Posted, IdempotencyKey = "browser-report-fixture:return:001", RequestFingerprint = "reports-browser-return:001", ActorUserId = owner.Id, Reason = "مرتجع اختبار تقارير", CreatedAtUtc = now.AddDays(-2) };
        returnDoc.Lines.Add(new SaleReturnLine { Id = Guid.NewGuid(), SaleReturnId = returnDoc.Id, OriginalSaleLineId = originalLine.Id, QuantityText = "1", ExactQuantityNumerator = "1", ExactQuantityDenominator = "1", Disposition = ReturnDisposition.Quarantine, RefundAmountText = null, NoRefund = true });

        var historical = new List<LegacySalesEvidence>();
        var historyDates = new[] { new DateTimeOffset(2026, 11, 12, 10, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 11, 13, 12, 30, 0, TimeSpan.Zero), new DateTimeOffset(2026, 11, 14, 9, 15, 0, TimeSpan.Zero) };
        for (var index = 0; index < historyDates.Length; index++)
        {
            var product = products[index];
            var row = new LegacySalesEvidence { Id = Guid.NewGuid(), SourceLineageId = "reports-browser-fixture-v1", SourceTable = index == 2 ? "Back_sales_header" : "Sales_header", SourceRecordId = $"fixture-{index + 1}", SourceFingerprint = $"fixture-fingerprint-{index + 1}", DocumentKind = index == 2 ? "Return" : "Sale", HistoricalStatus = "HistoricalUnposted", SourceDocumentNumber = null, SourceDocumentDate = null, SourceInsertedAt = historyDates[index], CustomerAttribution = index == 0 ? "WalkInCashSale" : "RegisteredCustomer", CustomerId = index == 0 ? null : customer.Id, StoreLocationId = primaryStore.Id, CashierSourceId = index % 2 == 0 ? "EMP-01" : "EMP-02", InsertActorSourceId = "EMP-03", RawHeaderJson = "{}", MappingReviewJson = "[]", ImportedAtUtc = now };
            row.Lines.Add(new LegacySalesLineEvidence { Id = Guid.NewGuid(), DocumentId = row.Id, SourceTable = index == 2 ? "Back_Sales_details" : "Sales_details", SourceRecordId = $"fixture-line-{index + 1}", SourceFingerprint = $"fixture-line-fingerprint-{index + 1}", CatalogProductId = product.Id, UnitStatus = "Unverified", MappingReviewJson = "[]", RawLineJson = "{}" });
            historical.Add(row);
        }

        db.AddRange(primaryStore, secondStore, unit, customer);
        db.AddRange(products);
        db.AddRange(packagings);
        db.AddRange(prices);
        db.AddRange(stockIdentities);
        db.AddRange(stockBalances);
        db.AddRange(sales);
        db.AddRange(saleLines);
        db.AddRange(payments);
        db.SaleReturns.Add(returnDoc);
        db.LegacySalesEvidence.AddRange(historical);
        await db.SaveChangesAsync();
        await AssertInventorySellabilityAsync(db);
        output.WriteLine($"Seeded isolated browser fixture database={connection.Database}: products={products.Length}, stores=2, stockPositions={stockIdentities.Count}, sales={sales.Count}, returns=1, historicalDocuments={historical.Count}.");
    }

    private static async Task AssertInventorySellabilityAsync(PharmaCoreDbContext db)
    {
        var clock = new PharmaCore.Api.Common.Time.SystemClock();
        var calendar = new PharmaCore.Api.Common.Time.PharmacyCalendar(Options.Create(new PharmaCore.Api.Common.Time.PharmacyTimeOptions { TimeZoneId = "Africa/Cairo" }));
        var page = await new InventoryReportingReader(db, calendar, clock).ReadAvailabilityAsync(
            new(null, null, null, null, null, "product", "asc", 1, 25));
        Assert.Contains(page.Items, item => item.StockStatus == "Available" && item.NonSellableReason == "Expired" && !item.Sellable);
        Assert.True(page.SellableCount < page.AvailableCount);
        Assert.All(page.Items.Where(item => item.NonSellableReason == "Expired"), item => Assert.False(item.Sellable));
    }
}

public sealed class ReportsBrowserFixtureFactAttribute : FactAttribute
{
    public ReportsBrowserFixtureFactAttribute()
    {
        var connectionString = Environment.GetEnvironmentVariable("PHARMACORE_REPORTS_FIXTURE_CONNECTION_STRING");
        if (string.IsNullOrWhiteSpace(connectionString)) { Skip = "Set PHARMACORE_REPORTS_FIXTURE_CONNECTION_STRING to a named disposable report-browser database."; return; }
        if (!(new NpgsqlConnectionStringBuilder(connectionString).Database ?? string.Empty).StartsWith("pharmacore_test_reports_", StringComparison.OrdinalIgnoreCase))
            Skip = "Browser fixture seeding is restricted to pharmacore_test_reports_* databases.";
    }
}
