using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Modules.Reports.Interfaces;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>Read-only PostgreSQL projection over owning-module facts. Never posts or mutates business records.</summary>
public sealed class ReportsService(PharmaCoreDbContext db, IClock clock, IPharmacyCalendar pharmacyCalendar) : IReportsService
{
    public async Task<ReportDashboardResponse> DashboardAsync(DateOnly? from, DateOnly? to, string? bucket, CancellationToken ct)
    {
        var today = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var end = to ?? today;
        var start = from ?? end.AddDays(-29);
        if (end < start || end.DayNumber - start.DayNumber > 366) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["period"] = ["الفترة لازم تكون صحيحة وبحد أقصى سنة."] });
        var grouping = (bucket ?? "day").Trim().ToLowerInvariant();
        if (grouping is not ("day" or "week" or "month")) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["bucket"] = ["التجميع اليومي أو الأسبوعي أو الشهري فقط."] });
        var fromUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(start);
        var untilUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(end.AddDays(1));

        var sales = db.SaleDocuments.AsNoTracking().Where(x => x.Status == SaleDocumentStatus.Posted && x.PostedAtUtc >= fromUtc && x.PostedAtUtc < untilUtc);
        var salesSummary = await sales.GroupBy(_ => 1).Select(g => new { Count = g.Count(), Value = g.Sum(x => x.Total) }).SingleOrDefaultAsync(ct);
        var previousStart = start.AddDays(-(end.DayNumber - start.DayNumber + 1));
        var previousFromUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(previousStart);
        var previous = await db.SaleDocuments.AsNoTracking().Where(x => x.Status == SaleDocumentStatus.Posted && x.PostedAtUtc >= previousFromUtc && x.PostedAtUtc < fromUtc)
            .GroupBy(_ => 1).Select(g => new { Count = g.Count(), Value = g.Sum(x => x.Total) }).SingleOrDefaultAsync(ct);
        var lines = await db.SaleLines.AsNoTracking().Where(x => sales.Select(s => s.Id).Contains(x.SaleDocumentId)).CountAsync(ct);
        var dailyRows = await db.Database.SqlQuery<ReportDailyAggregateProjection>($"""
            SELECT "Day", count(*)::int AS "Count", coalesce(sum(total), 0)::numeric AS "Value"
            FROM (
                SELECT (posted_at_utc AT TIME ZONE {pharmacyCalendar.PostgreSqlTimeZoneId})::date AS "Day", total
                FROM sale_documents
                WHERE status = 'Posted' AND posted_at_utc >= {fromUtc} AND posted_at_utc < {untilUtc}
            ) AS business_day_sales
            GROUP BY "Day"
            ORDER BY "Day"
            """).ToListAsync(ct);
        var grouped = dailyRows.Select(x => (Day: x.Day, x.Count, x.Value)).GroupBy(x => grouping switch { "week" => x.Day.AddDays(-(((int)x.Day.DayOfWeek + 6) % 7)), "month" => new DateOnly(x.Day.Year, x.Day.Month, 1), _ => x.Day })
            .OrderBy(x => x.Key).Select(g => (Day: g.Key, Count: g.Sum(x => x.Count), Value: g.Sum(x => x.Value))).ToList();
        var peak = grouped.Select(x => x.Value).DefaultIfEmpty(0m).Max();
        var daily = grouped.Select(x => new ReportDailySalesPoint(x.Day, x.Count, Fmt(x.Value), peak == 0 ? 0 : (int)Math.Round(x.Value * 100m / peak, MidpointRounding.AwayFromZero))).ToList();
        var top = await db.SaleLines.AsNoTracking().Where(x => sales.Select(s => s.Id).Contains(x.SaleDocumentId))
            .GroupBy(x => new { x.CatalogProductId, x.ProductNameArSnapshot })
            .Select(g => new { g.Key.CatalogProductId, g.Key.ProductNameArSnapshot, Count = g.Count(), Value = g.Sum(x => x.LineTotal) })
            .OrderByDescending(x => x.Count).ThenBy(x => x.ProductNameArSnapshot).Take(10)
            .Select(x => new ReportTopProduct(x.CatalogProductId, x.ProductNameArSnapshot, x.Count, x.Value.ToString("0.####", CultureInfo.InvariantCulture))).ToListAsync(ct);

        var stock = db.StockBalances.AsNoTracking().Where(x => x.Status == InventoryStockStatus.Available && x.Quantity != null);
        var inventoryCounts = await stock.GroupBy(_ => 1).Select(g => new { Available = g.Count(), Expired = g.Count(x => x.StockIdentity.ExpiryDate < today), Near = g.Count(x => x.StockIdentity.ExpiryDate >= today && x.StockIdentity.ExpiryDate <= today.AddDays(90)) }).SingleOrDefaultAsync(ct);
        var zeroCount = await db.StockBalances.AsNoTracking().CountAsync(x => x.Status == InventoryStockStatus.EstablishedZero, ct);
        var returns = await db.SaleReturns.AsNoTracking().CountAsync(x => x.Status == SaleReturnStatus.Posted && x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc < untilUtc, ct);
        var receipts = await db.GoodsReceipts.AsNoTracking().CountAsync(x => x.Status == GoodsReceiptStatus.Posted && x.PostedAtUtc >= fromUtc && x.PostedAtUtc < untilUtc, ct);
        return new(start, end, grouping, clock.UtcNow, salesSummary?.Count ?? 0, Fmt(salesSummary?.Value ?? 0), lines, previous?.Count ?? 0, Fmt(previous?.Value ?? 0), returns, receipts,
            inventoryCounts?.Available ?? 0, zeroCount, inventoryCounts?.Expired ?? 0, inventoryCounts?.Near ?? 0,
            daily, top, ["صافي الربح وهامش الربح وتكلفة البضاعة: غير متاحة لعدم وجود قاعدة تقييم معتمدة.", "حد النواقص: غير متاح لعدم وجود حد إعادة طلب معتمد.", "تاريخ المبيعات التاريخية: وقت إدخال المصدر فقط ولا يمثل تاريخ البيع."]);
    }

    public async Task<IReadOnlyList<ReportEmployeePerformance>> EmployeePerformanceAsync(DateOnly? from, DateOnly? to, CancellationToken ct)
    {
        var end = to ?? pharmacyCalendar.GetBusinessDate(clock.UtcNow); var start = from ?? end.AddDays(-29);
        if (end < start || end.DayNumber - start.DayNumber > 366) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["period"] = ["الفترة لازم تكون صحيحة وبحد أقصى سنة."] });
        var fromUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(start); var untilUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(end.AddDays(1));
        var sales = await db.SaleDocuments.AsNoTracking().Where(x => x.Status == SaleDocumentStatus.Posted && x.PostedAtUtc >= fromUtc && x.PostedAtUtc < untilUtc)
            .GroupBy(x => x.ActorUserId).Select(g => new { UserId = g.Key, Count = g.Count(), Value = g.Sum(x => x.Total) }).ToListAsync(ct);
        var returnGroups = await db.SaleReturns.AsNoTracking().Where(x => x.Status == SaleReturnStatus.Posted && x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc < untilUtc)
            .GroupBy(x => x.ActorUserId).Select(g => new { UserId = g.Key, Count = g.Count() }).ToListAsync(ct);
        var returns = returnGroups.Where(x => x.UserId.HasValue).ToDictionary(x => x.UserId!.Value, x => x.Count);
        var unassignedReturns = returnGroups.Where(x => !x.UserId.HasValue).Select(x => x.Count).SingleOrDefault();
        var names = await db.UserAccounts.AsNoTracking().ToDictionaryAsync(x => x.Id, x => x.DisplayName, ct);
        return sales.Select(x => new ReportEmployeePerformance(x.UserId, x.UserId.HasValue ? names.GetValueOrDefault(x.UserId.Value, "حساب غير متاح") : "بدون تسجيل موظف", x.Count, Fmt(x.Value), x.UserId.HasValue ? returns.GetValueOrDefault(x.UserId.Value) : unassignedReturns)).OrderByDescending(x => x.SalesCount).ToList();
    }

    public async Task<ReportFinancialSummary> FinancialSummaryAsync(CancellationToken ct)
    {
        var cash = await db.FinancialAccounts.AsNoTracking().Where(x => x.IsActive).Select(a => (decimal?)db.AccountMovements.Where(m => m.AccountId == a.Id).Sum(m => (decimal?)m.Amount)).SumAsync(ct) ?? 0m;
        var accountCount = await db.FinancialAccounts.AsNoTracking().CountAsync(x => x.IsActive, ct);
        var receivable = await db.CustomerReceivables.AsNoTracking().SumAsync(x => (decimal?)x.OutstandingAmount, ct) ?? 0m;
        var payable = await db.SupplierPayables.AsNoTracking().SumAsync(x => (decimal?)x.OutstandingAmount, ct) ?? 0m;
        var openings = await db.FinancialOpeningBalances.AsNoTracking().CountAsync(x => x.Status == FinancialOpeningBalanceStatus.PendingApproval, ct);
        var variances = await db.CashBalanceReconciliations.AsNoTracking().CountAsync(x => x.Variance != 0, ct);
        return new(accountCount, Fmt(cash), Fmt(receivable), Fmt(payable), openings, variances);
    }

    public async Task<ReportMigrationSummary> MigrationSummaryAsync(CancellationToken ct)
    {
        var evidence = db.LegacyFinancialEvidence.AsNoTracking();
        var count = await evidence.CountAsync(ct);
        var review = await evidence.CountAsync(x => x.ReviewStatus == "NeedsReview" && x.IsCurrentSnapshot, ct);
        var sales = await db.LegacySalesEvidence.AsNoTracking().CountAsync(ct);
        var purchases = await db.LegacyPurchaseEvidence.AsNoTracking().CountAsync(ct);
        var latest = await db.UnifiedLegacyRefreshExecutions.AsNoTracking().Where(x => x.Status == PharmaCore.Api.Modules.LegacyImport.Entities.UnifiedLegacyRefreshStatus.Completed).MaxAsync(x => (DateTimeOffset?)x.CompletedAtUtc, ct);
        return new(count, review, sales, purchases, latest);
    }

    public async Task<IReadOnlyList<ReportStockRow>> StockAsync(Guid? storeId, string? search, int limit, CancellationToken ct)
    {
        var rows = from balance in db.StockBalances.AsNoTracking()
                   join identity in db.StockIdentities.AsNoTracking() on balance.StockIdentityId equals identity.Id
                   join product in db.CatalogProducts.AsNoTracking() on identity.CatalogProductId equals product.Id
                   join store in db.StoreLocations.AsNoTracking() on identity.StoreLocationId equals store.Id
                   join unit in db.UnitDefinitions.AsNoTracking() on identity.UnitDefinitionId equals unit.Id
                   where balance.Status == InventoryStockStatus.Available || balance.Status == InventoryStockStatus.EstablishedZero
                   select new { balance, identity, product, store, unit };
        if (storeId.HasValue) rows = rows.Where(x => x.identity.StoreLocationId == storeId.Value);
        if (!string.IsNullOrWhiteSpace(search)) rows = rows.Where(x => x.product.NameAr.Contains(search) || (x.product.NameEn != null && x.product.NameEn.Contains(search)));
        var projected = rows.OrderBy(x => x.product.NameAr).ThenBy(x => x.store.NameAr).ThenBy(x => x.identity.ExpiryDate)
            .Select(x => new ReportStockRow(x.product.Id, x.product.NameAr, x.store.Id, x.store.NameAr, x.unit.Id, x.unit.NameAr,
                x.balance.Quantity == null ? "" : x.balance.Quantity.Value.ToString(), x.identity.ExpiryDate, x.balance.Status.ToString(), x.identity.Provenance));
        return await projected.Take(Math.Clamp(limit, 1, 250)).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ReportAccountRow>> AccountsAsync(CancellationToken ct) => await db.FinancialAccounts.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name)
        .Select(a => new ReportAccountRow(a.Id, a.Name, a.Type.ToString(), a.Currency, (db.AccountMovements.Where(m => m.AccountId == a.Id).Sum(m => (decimal?)m.Amount) ?? 0m).ToString()))
        .ToListAsync(ct);

    public async Task<IReadOnlyList<ReportSupplierPayableRow>> SupplierBalancesAsync(int limit, CancellationToken ct) => await db.SupplierPayables.AsNoTracking().Where(x => x.OutstandingAmount != 0)
        .GroupBy(x => x.SupplierId).Select(g => new { Id = g.Key, Value = g.Sum(x => x.OutstandingAmount) }).OrderByDescending(x => x.Value).Take(Math.Clamp(limit, 1, 250))
        .Join(db.Suppliers.AsNoTracking(), x => x.Id, s => s.Id, (x, s) => new ReportSupplierPayableRow(s.Id, s.NameAr, x.Value.ToString())).ToListAsync(ct);

    public async Task<IReadOnlyList<ReportCustomerReceivableRow>> CustomerBalancesAsync(int limit, CancellationToken ct) => await db.CustomerReceivables.AsNoTracking().Where(x => x.OutstandingAmount != 0)
        .GroupBy(x => x.CustomerId).Select(g => new { Id = g.Key, Value = g.Sum(x => x.OutstandingAmount) }).OrderByDescending(x => x.Value).Take(Math.Clamp(limit, 1, 250))
        .Join(db.Customers.AsNoTracking(), x => x.Id, c => c.Id, (x, c) => new ReportCustomerReceivableRow(c.Id, c.NameAr, x.Value.ToString())).ToListAsync(ct);

    public async Task<string> ExportSalesCsvAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (to < from || to.DayNumber - from.DayNumber > 366) throw new ApplicationValidationException(new Dictionary<string, string[]> { ["period"] = ["الفترة لازم تكون صحيحة وبحد أقصى سنة."] });
        var start = pharmacyCalendar.GetStartOfBusinessDateUtc(from); var end = pharmacyCalendar.GetStartOfBusinessDateUtc(to.AddDays(1));
        var query = db.SaleDocuments.AsNoTracking().Where(x => x.Status == SaleDocumentStatus.Posted && x.PostedAtUtc >= start && x.PostedAtUtc < end);
        if (await query.CountAsync(ct) > 10000) throw new ApplicationBlockedException("عدد الفواتير أكبر من الحد الآمن للتصدير (10,000). ضيّق الفترة الزمنية.", ["REPORT_EXPORT_RANGE_TOO_LARGE"]);
        var rows = await query.OrderBy(x => x.PostedAtUtc).ThenBy(x => x.DocumentNumber).Select(x => new { x.DocumentNumber, x.PostedAtUtc, x.TotalText, x.Status }).ToListAsync(ct);
        static string Csv(string s) { var safe = s.StartsWith('=') || s.StartsWith('+') || s.StartsWith('-') || s.StartsWith('@') ? "'" + s : s; return "\"" + safe.Replace("\"", "\"\"") + "\""; }
        return "\uFEFFرقم الفاتورة,وقت الترحيل UTC,الإجمالي,الحالة\r\n" + string.Join("\r\n", rows.Select(x => string.Join(',', Csv(x.DocumentNumber.ToString(CultureInfo.InvariantCulture)), Csv(x.PostedAtUtc?.ToString("O", CultureInfo.InvariantCulture) ?? ""), Csv(x.TotalText), Csv(x.Status.ToString()))));
    }

    private static string Fmt(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);
}
