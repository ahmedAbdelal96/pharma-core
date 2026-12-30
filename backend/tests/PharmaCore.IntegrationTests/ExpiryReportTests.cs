using System.Text;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Inventory.Services;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Modules.Reports.Services;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Services;

namespace PharmaCore.IntegrationTests;

public sealed class ExpiryReportTests
{
    private sealed class FixedClock(DateTimeOffset now) : IClock { public DateTimeOffset UtcNow => now; }

    [Fact]
    public void Registry_advertises_expiry_report_and_gates_supplier_and_cost_columns()
    {
        var basePermissions = new HashSet<string>(["reports.operational.view", "inventory.stock.view", "inventory.stores.view"], StringComparer.Ordinal);
        var definition = Assert.Single(ReportRegistry.GetAuthorized(basePermissions), item => item.Id == "inventory.expiry");
        Assert.Contains("PDF", definition.SupportedExports);
        Assert.Contains("XLSX", definition.SupportedExports);
        Assert.True(ReportRegistry.IsValidFilter("inventory.expiry", "horizonDays"));
        Assert.False(ReportRegistry.CanUseColumn("inventory.expiry", "supplier", basePermissions));
        Assert.False(ReportRegistry.CanUseColumn("inventory.expiry", "cost", basePermissions));
        var privileged = new HashSet<string>(basePermissions.Concat(["suppliers.view", "reports.cost.view"]), StringComparer.Ordinal);
        Assert.True(ReportRegistry.CanUseColumn("inventory.expiry", "supplier", privileged));
        Assert.True(ReportRegistry.CanUseColumn("inventory.expiry", "cost", privileged));
    }

    [Fact]
    public void Pdf_builder_produces_real_multipage_pdf()
    {
        var headers = new[] { "الصنف", "المخزن", "الكمية", "الوحدة", "تاريخ الصلاحية", "حالة الصلاحية", "رقم التشغيلة" };
        var rows = Enumerable.Range(1, 140)
            .Select(i => new[] { $"صنف اختبار {i}", "المخزن الرئيسي", "3", "علبة", "2027-05-01", "قربت تنتهي", $"B-{i}" })
            .ToArray();
        var bytes = ExpiryReportPdfBuilder.Build("تقرير الصلاحية والتشغيلات", "الحالة: قربت تنتهي", "قربت تنتهي: 140", headers, rows);
        Assert.True(bytes.Length > 5_000);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
        var text = Encoding.Latin1.GetString(bytes);
        var pages = Regex.Matches(text, @"/Type\s*/Page(?![a-zA-Z])").Count;
        Assert.True(pages >= 2, $"Expected a multi-page PDF, found {pages} page objects.");
    }

    [ExpiryReportFact]
    public async Task Expiry_report_buckets_cost_supplier_redaction_and_exports()
    {
        var connectionString = Environment.GetEnvironmentVariable("PHARMACORE_TEST_CONNECTION_STRING")!;
        await using var db = new PharmaCoreDbContext(new DbContextOptionsBuilder<PharmaCoreDbContext>().UseNpgsql(connectionString).Options);
        await TestDatabaseIsolationGuard.AssertDisposableAsync(db);
        await db.Database.MigrateAsync();
        await using var tx = await db.Database.BeginTransactionAsync();

        // 2026-12-30 23:30 UTC is already 2026-12-31 in Africa/Cairo: business date must follow the pharmacy zone.
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 30, 23, 30, 0, TimeSpan.Zero));
        var calendar = new PharmacyCalendar(Options.Create(new PharmacyTimeOptions { TimeZoneId = "Africa/Cairo" }));
        var businessDate = calendar.GetBusinessDate(clock.UtcNow);
        Assert.Equal(new DateOnly(2026, 12, 31), businessDate);
        var now = clock.UtcNow;
        var marker = Guid.NewGuid().ToString("N")[..8];

        var store = new StoreLocation { Id = Guid.NewGuid(), NameAr = $"مخزن اختبار {marker}", Lifecycle = StoreLocationLifecycle.Active, IsPrimary = false, CreatedAtUtc = now, UpdatedAtUtc = now };
        var unit = new UnitDefinition { Id = Guid.NewGuid(), NameAr = "علبة", CreatedAtUtc = now, UpdatedAtUtc = now };
        db.AddRange(store, unit);

        (CatalogProduct Product, StockIdentity Identity) Seed(string name, bool tracked, DateOnly? expiry, string? batch, decimal qty, InventoryStockStatus status = InventoryStockStatus.Available)
        {
            var product = new CatalogProduct { Id = Guid.NewGuid(), NameAr = $"{name} {marker}", IsExpiryTracked = tracked, CreatedAtUtc = now, UpdatedAtUtc = now };
            var identity = new StockIdentity
            {
                Id = Guid.NewGuid(), CatalogProductId = product.Id, StoreLocationId = store.Id, UnitDefinitionId = unit.Id,
                ExpiryDate = expiry, BatchReference = batch,
                BatchIdentityStatus = expiry.HasValue ? (batch is null ? BatchIdentityStatus.ExpiryOnly : BatchIdentityStatus.Verified) : BatchIdentityStatus.NotSupplied,
                StockIdentityKey = Guid.NewGuid().ToString("N"), Provenance = "MODERN", CreatedAtUtc = now, UpdatedAtUtc = now
            };
            db.AddRange(product, identity, new StockBalance
            {
                Id = Guid.NewGuid(), StockIdentityId = identity.Id, Quantity = qty,
                ExactQuantityNumerator = ((long)qty).ToString(), ExactQuantityDenominator = "1",
                Status = status, EvidenceSource = "MODERN", UpdatedAtUtc = now
            });
            return (product, identity);
        }

        var expired = Seed("منتهي", true, businessDate.AddDays(-10), "EXP-1", 5);
        var near = Seed("قرب ينتهي", true, businessDate.AddDays(90), "NEAR-1", 12);
        var unknown = Seed("بدون تاريخ", true, null, null, 3);
        Seed("ساري", true, businessDate.AddDays(400), "OK-1", 7);
        Seed("مش بيتبع صلاحية", false, null, null, 9);
        Seed("صفر مثبت", true, businessDate.AddDays(30), "ZERO-1", 0, InventoryStockStatus.EstablishedZero);

        // Cost: near = known 960, expired = unknown layer only (must never read as zero).
        StockMovement Movement((CatalogProduct Product, StockIdentity Identity) seed, decimal qty) => new()
        {
            Id = Guid.NewGuid(), StockIdentityId = seed.Identity.Id, CatalogProductId = seed.Product.Id,
            StoreLocationId = store.Id, UnitDefinitionId = unit.Id, Quantity = qty,
            ExactQuantityNumerator = ((long)qty).ToString(), ExactQuantityDenominator = "1",
            MovementType = StockMovementType.Receipt, State = StockMovementState.Posted,
            SourceModule = "test", SourceDocumentId = marker, IdempotencyKey = Guid.NewGuid().ToString("N"),
            EffectiveAtUtc = now, CreatedAtUtc = now, PostedAtUtc = now
        };
        var nearMovement = Movement(near, 12);
        var expiredMovement = Movement(expired, 5);
        db.AddRange(nearMovement, expiredMovement,
            new InventoryCostLayer { Id = Guid.NewGuid(), StockIdentityId = near.Identity.Id, SourceStockMovementId = nearMovement.Id, SourceDocumentId = "test", Status = InventoryCostStatus.Verified, SourceAmount = 960m, OriginalValue = 960m, RemainingValue = 960m, RemainingQuantityNumerator = "12", RemainingQuantityDenominator = "1", EffectiveAtUtc = now, CreatedAtUtc = now },
            new InventoryCostLayer { Id = Guid.NewGuid(), StockIdentityId = expired.Identity.Id, SourceStockMovementId = expiredMovement.Id, SourceDocumentId = "test", Status = InventoryCostStatus.Unavailable, RemainingValue = null, RemainingQuantityNumerator = "5", RemainingQuantityDenominator = "1", EffectiveAtUtc = now, CreatedAtUtc = now });

        // Supplier attribution only from a posted receipt.
        var supplier = new Supplier { Id = Guid.NewGuid(), Code = $"SUP-{marker}", NameAr = $"مورد اختبار {marker}", CreatedAtUtc = now, UpdatedAtUtc = now };
        var document = new PurchaseDocument { Id = Guid.NewGuid(), SupplierId = supplier.Id, StoreLocationId = store.Id, InvoiceNumber = $"INV-{marker}", InvoiceDate = businessDate.AddDays(-60), Status = PurchaseDocumentStatus.Posted, IdempotencyKey = marker, CreatedAtUtc = now, UpdatedAtUtc = now };
        var line = new PurchaseLine { Id = Guid.NewGuid(), PurchaseDocumentId = document.Id, LineNumber = 1, CatalogProductId = near.Product.Id, UnitDefinitionId = unit.Id, QuantityText = "12", ExpiryDate = businessDate.AddDays(90), BatchReference = "NEAR-1" };
        var receipt = new GoodsReceipt { Id = Guid.NewGuid(), PurchaseDocumentId = document.Id, IdempotencyKey = marker, Status = GoodsReceiptStatus.Posted, PostedAtUtc = now.AddDays(-60), CreatedAtUtc = now, UpdatedAtUtc = now };
        db.AddRange(supplier, document, line, receipt, new GoodsReceiptLine
        {
            Id = Guid.NewGuid(), GoodsReceiptId = receipt.Id, PurchaseLineId = line.Id,
            StockIdentityId = near.Identity.Id, UnitDefinitionId = unit.Id, QuantityText = "12"
        });
        try { await db.SaveChangesAsync(); } catch (Exception ex) { throw new InvalidOperationException(ex.InnerException?.Message ?? ex.Message, ex); }

        var service = new ReportsService(db, clock, calendar,
            new PharmaCore.Api.Modules.Sales.Services.SalesReportingReader(db, calendar),
            new InventoryReportingReader(db, calendar, clock),
            new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportReportingReader(db, Microsoft.Extensions.Options.Options.Create(new PharmaCore.Api.Modules.LegacyImport.Services.LegacyImportOptions())),
            new PharmaCore.Api.Modules.CashFinancial.Services.CashFinancialReportingReader(db, calendar),
            new PharmaCore.Api.Modules.Employees.Services.EmployeeReportingReader(db),
            new PurchasesReportingReader(db));
        ExpiryReportRequest Request(string bucket, int? horizon = 180) =>
            new(marker, store.Id, bucket, horizon, null, null, false, "expiry", "asc", 1, 25);

        var all = await service.ExpiryReportAsync(Request("All"), includeCost: true, includeSupplier: true, CancellationToken.None);
        Assert.Equal(businessDate, all.BusinessDate);
        Assert.Equal(businessDate.AddDays(180), all.HorizonEndDate);
        Assert.Equal(1, all.Summary.ExpiredCount);
        Assert.Equal(1, all.Summary.NearExpiryCount); // zero-balance row excluded by default
        Assert.Equal(1, all.Summary.UnknownExpiryCount);
        Assert.Equal(1, all.Summary.ValidCount);
        Assert.Equal(4, all.Summary.TotalCount); // non-tracked product never appears
        Assert.Equal("960", all.Summary.KnownCostValueText);
        Assert.Equal(1, all.Summary.KnownCostCount);
        Assert.Equal(3, all.Summary.UnknownCostCount);

        var nearRow = Assert.Single(all.Items, item => item.Bucket == "NearExpiry");
        Assert.Equal("NEAR-1", nearRow.BatchReference);
        Assert.Equal(90, nearRow.DaysRemaining);
        Assert.Equal(supplier.NameAr, nearRow.SupplierNameAr);
        Assert.Equal("960", nearRow.KnownCostValueText);
        var expiredRow = Assert.Single(all.Items, item => item.Bucket == "Expired");
        Assert.Equal(-10, expiredRow.DaysRemaining);
        Assert.False(expiredRow.Sellable);
        Assert.Equal("Unknown", expiredRow.CostStatus);
        Assert.Null(expiredRow.KnownCostValueText); // unknown is not zero
        Assert.Null(expiredRow.SupplierNameAr);

        // Redaction: without cost/supplier permission the fields are absent, not zeroed.
        var redacted = await service.ExpiryReportAsync(Request("All"), includeCost: false, includeSupplier: false, CancellationToken.None);
        Assert.All(redacted.Items, item => { Assert.Null(item.CostStatus); Assert.Null(item.KnownCostValueText); Assert.Null(item.SupplierNameAr); });
        Assert.Null(redacted.Summary.KnownCostValueText);

        // Horizon + explicit period + includeZero + search by batch.
        var sixMonths = await service.ExpiryReportAsync(Request("NearExpiry", 180), false, false, CancellationToken.None);
        Assert.Equal(1, sixMonths.Summary.TotalCount);
        var withZero = await service.ExpiryReportAsync(Request("NearExpiry") with { IncludeZero = true }, false, false, CancellationToken.None);
        Assert.Equal(2, withZero.Summary.TotalCount);
        var period = await service.ExpiryReportAsync(
            new ExpiryReportRequest(marker, store.Id, "All", null, businessDate, businessDate.AddDays(120), false, "expiry", "asc", 1, 25),
            false, false, CancellationToken.None);
        Assert.Contains(period.Items, item => item.Bucket == "NearExpiry");
        Assert.Contains(period.Items, item => item.Bucket == "UnknownExpiry"); // unknown stays visible under a date period
        Assert.DoesNotContain(period.Items, item => item.Bucket == "Expired");
        var byBatch = await service.ExpiryReportAsync(Request("All") with { Search = "NEAR-1" }, false, false, CancellationToken.None);
        Assert.Equal(1, byBatch.Summary.TotalCount);

        // Exports share filters/permissions; unknown cost/supplier are explicit text.
        var csv = await service.ExportExpiryCsvAsync(Request("All"), includeCost: true, includeSupplier: true, CancellationToken.None);
        Assert.Contains("رقم التشغيلة", csv);
        Assert.Contains("NEAR-1", csv);
        Assert.Contains(supplier.NameAr, csv);
        Assert.Contains("غير محسومة", csv);
        var redactedCsv = await service.ExportExpiryCsvAsync(Request("All"), includeCost: false, includeSupplier: false, CancellationToken.None);
        Assert.DoesNotContain(supplier.NameAr, redactedCsv);
        Assert.DoesNotContain("قيمة التكلفة", redactedCsv);

        var workbookBytes = ReportWorkbookBuilder.Build("تقرير الصلاحية والتشغيلات", "بحث: اختبار", csv);
        using (var workbook = new XLWorkbook(new MemoryStream(workbookBytes)))
        {
            var sheet = workbook.Worksheet("التقرير");
            Assert.True(sheet.RightToLeft);
            Assert.Equal("تقرير الصلاحية والتشغيلات", sheet.Cell(2, 1).GetString());
            var values = sheet.RowsUsed().SelectMany(row => row.CellsUsed().Select(cell => cell.GetString())).ToArray();
            Assert.Contains(values, value => value.Contains("NEAR-1"));
        }

        var pdf = await service.ExportExpiryPdfAsync(Request("All"), includeCost: true, includeSupplier: true, CancellationToken.None);
        var dumpDir = Environment.GetEnvironmentVariable("PHARMACORE_EXPIRY_EXPORT_DUMP_DIR");
        if (!string.IsNullOrWhiteSpace(dumpDir))
        {
            Directory.CreateDirectory(dumpDir);
            await File.WriteAllBytesAsync(Path.Combine(dumpDir, "expiry-report-sample.pdf"), pdf);
            await File.WriteAllBytesAsync(Path.Combine(dumpDir, "expiry-report-sample.xlsx"), workbookBytes);
            await File.WriteAllTextAsync(Path.Combine(dumpDir, "expiry-report-sample.csv"), csv);
        }
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdf, 0, 5));
        Assert.True(pdf.Length > 3_000);

        await tx.RollbackAsync();
    }
}

public sealed class ExpiryReportFactAttribute : FactAttribute
{
    public ExpiryReportFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PHARMACORE_TEST_CONNECTION_STRING")))
            Skip = "Set PHARMACORE_TEST_CONNECTION_STRING to a verified pharmacore_test_* database to run the expiry report integration test.";
    }
}
