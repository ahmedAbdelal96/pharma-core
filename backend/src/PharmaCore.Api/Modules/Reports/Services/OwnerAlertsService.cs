using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Time;
using PharmaCore.Api.Infrastructure.Database;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Identity.Interfaces;
using PharmaCore.Api.Modules.Inventory.DTOs;
using PharmaCore.Api.Modules.Inventory.Interfaces;
using PharmaCore.Api.Modules.Platform.Interfaces;
using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Modules.Reports.Interfaces;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>
/// Derived owner alerts: no dismissal state to go stale. A section appears
/// only when the owner-alert permission AND that section's underlying data
/// permission are present, so counts never leak across permissions. Cost and
/// profit are never selected here.
/// </summary>
public sealed class OwnerAlertsService(
    PharmaCoreDbContext db,
    IInventoryReportingReader inventoryReader,
    IInventoryShortageService shortages,
    IBackupStatusReader backupReader,
    ICurrentUserContext currentUser,
    IClock clock,
    IPharmacyCalendar calendar,
    IConfiguration configuration) : IOwnerAlertsService
{
    public async Task<OwnerAlertsResponse> GetAsync(CancellationToken cancellationToken = default)
    {
        if (!currentUser.HasPermission("reports.owner-alerts.view")) throw new ApplicationForbiddenException();
        var now = clock.UtcNow;
        var today = calendar.GetBusinessDate(now);
        var sections = new List<OwnerAlertSectionResponse>();

        if (Has("reports.operational.view") && Has("inventory.stock.view") && Has("inventory.stores.view"))
        {
            var summaryPage = await inventoryReader.ReadExpiryAsync(
                new InventoryExpiryQuery(null, null, InventoryExpiryBucket.All, 180, null, null, false, false, "expiry", "asc", 1, 1), cancellationToken);
            var expiredPage = summaryPage.Summary.ExpiredCount == 0 ? null : await inventoryReader.ReadExpiryAsync(
                new InventoryExpiryQuery(null, null, InventoryExpiryBucket.Expired, 180, null, null, false, false, "expiry", "asc", 1, 10), cancellationToken);
            var nearPage = summaryPage.Summary.NearExpiryCount == 0 ? null : await inventoryReader.ReadExpiryAsync(
                new InventoryExpiryQuery(null, null, InventoryExpiryBucket.NearExpiry, 180, null, null, false, false, "expiry", "asc", 1, 10), cancellationToken);
            var unknownPage = summaryPage.Summary.UnknownExpiryCount == 0 ? null : await inventoryReader.ReadExpiryAsync(
                new InventoryExpiryQuery(null, null, InventoryExpiryBucket.UnknownExpiry, 180, null, null, false, false, "expiry", "asc", 1, 5), cancellationToken);
            var count = summaryPage.Summary.ExpiredCount + summaryPage.Summary.NearExpiryCount + summaryPage.Summary.UnknownExpiryCount;
            var items = new List<OwnerAlertItemResponse>();
            foreach (var row in expiredPage?.Items ?? [])
                items.Add(new(row.StockIdentityId.ToString(), row.ProductNameAr,
                    $"منتهي الصلاحية من {row.ExpiryDate:yyyy-MM-dd} · المتاح {row.QuantityText ?? "غير مثبت"} {row.UnitNameAr} · {row.StoreNameAr}",
                    "Critical", null, "/reports/expiry"));
            foreach (var row in nearPage?.Items ?? [])
                items.Add(new(row.StockIdentityId.ToString(), row.ProductNameAr,
                    $"ينتهي {row.ExpiryDate:yyyy-MM-dd} ({row.DaysRemaining} يوم) · المتاح {row.QuantityText ?? "غير مثبت"} {row.UnitNameAr} · {row.StoreNameAr}",
                    "Warning", null, "/reports/expiry"));
            foreach (var row in unknownPage?.Items ?? [])
                items.Add(new(row.StockIdentityId.ToString(), row.ProductNameAr,
                    $"رصيد من غير تاريخ صلاحية موثق · {row.QuantityText ?? "غير مثبت"} {row.UnitNameAr} · {row.StoreNameAr}",
                    "Warning", null, "/reports/expiry"));
            sections.Add(new("expiry", "الصلاحية", count,
                summaryPage.Summary.ExpiredCount > 0 ? "Critical" : count > 0 ? "Warning" : "Info",
                $"منتهي: {summaryPage.Summary.ExpiredCount} · قرب ينتهي خلال 6 شهور: {summaryPage.Summary.NearExpiryCount} · من غير تاريخ موثق: {summaryPage.Summary.UnknownExpiryCount}",
                "/reports/expiry", items.Take(15).ToList()));
        }

        if (Has("inventory.shortage.view"))
        {
            var page = await shortages.QueryShortagesAsync(new QueryInventoryShortagesRequest { Page = 1, PageSize = 10, Status = "Pending" }, cancellationToken);
            var count = page.AutomaticCount + page.ManualCount;
            sections.Add(new("shortages", "النواقص", count, count > 0 ? "Warning" : "Info",
                $"نواقص تلقائية تحت الحد: {page.AutomaticCount} · نواقص مسجلة يدويًا أو من البيع: {page.ManualCount}",
                "/inventory/shortages",
                page.Items.Select(item => new OwnerAlertItemResponse(item.Id.ToString(), item.ProductNameAr,
                    $"{(item.Kind == "Automatic" ? "تحت الحد الأدنى" : "نقص مسجل")} · المتاح {item.SellableQuantityText ?? "غير مثبت"} {item.UnitNameAr} · المطلوب/المقترح {item.SuggestedQuantityText ?? item.RemainingQuantityText ?? item.RequestedQuantityText ?? "-"} {item.UnitNameAr}",
                    item.Status == "OutOfStock" ? "Critical" : "Warning", item.CreatedAtUtc, "/inventory/shortages")).ToList()));
        }

        var heldHours = Math.Clamp(configuration.GetValue("Platform:HeldInvoiceAlertHours", 24), 1, 24 * 30);
        var heldBefore = now.AddHours(-heldHours);
        if (Has("sales.pos.access"))
        {
            var query = db.HeldSales.AsNoTracking().Where(x => x.Status == HeldSaleStatus.Held && x.UpdatedAtUtc <= heldBefore);
            var count = await query.CountAsync(cancellationToken);
            var rows = await query.OrderBy(x => x.UpdatedAtUtc).Take(10)
                .Select(x => new { x.Id, x.UpdatedAtUtc, Lines = x.Lines.Count, CustomerName = x.CustomerId == null ? null : db.Customers.Where(c => c.Id == x.CustomerId).Select(c => c.NameAr).FirstOrDefault() })
                .ToListAsync(cancellationToken);
            sections.Add(new("held-sales", "فواتير بيع معلقة قديمة", count, count > 0 ? "Warning" : "Info",
                $"فواتير بيع معلقة من أكثر من {heldHours} ساعة ولسه ما اكتملتش أو اتلغت.",
                "/sales",
                rows.Select(row => new OwnerAlertItemResponse(row.Id.ToString(), row.CustomerName ?? "فاتورة بيع معلقة",
                    $"{row.Lines} صنف · آخر تعديل {row.UpdatedAtUtc:yyyy-MM-dd HH:mm} UTC", "Warning", row.UpdatedAtUtc, "/sales")).ToList()));
        }

        if (Has("purchases.view"))
        {
            var heldQuery = db.PurchaseDocuments.AsNoTracking().Where(x => x.Status == PurchaseDocumentStatus.Held && (x.HeldAtUtc ?? x.UpdatedAtUtc) <= heldBefore);
            var failedQuery = db.PurchaseDocuments.AsNoTracking().Where(x => x.Status == PurchaseDocumentStatus.PostingFailed);
            var heldCount = await heldQuery.CountAsync(cancellationToken);
            var failedCount = await failedQuery.CountAsync(cancellationToken);
            var heldRows = await heldQuery.OrderBy(x => x.HeldAtUtc ?? x.UpdatedAtUtc).Take(10)
                .Select(x => new { x.Id, x.InvoiceNumber, x.GrandTotal, x.HeldAtUtc, x.UpdatedAtUtc, SupplierName = x.Supplier.NameAr })
                .ToListAsync(cancellationToken);
            var failedRows = await failedQuery.OrderByDescending(x => x.UpdatedAtUtc).Take(10)
                .Select(x => new { x.Id, x.InvoiceNumber, x.LastPostingError, x.UpdatedAtUtc, SupplierName = x.Supplier.NameAr })
                .ToListAsync(cancellationToken);
            var items = failedRows.Select(row => new OwnerAlertItemResponse(row.Id.ToString(), $"فاتورة شراء {row.InvoiceNumber} — {row.SupplierName}",
                    $"ترحيلها متعثر: {row.LastPostingError ?? "راجع الفاتورة"}", "Critical", row.UpdatedAtUtc, $"/purchases/{row.Id}"))
                .Concat(heldRows.Select(row => new OwnerAlertItemResponse(row.Id.ToString(), $"فاتورة شراء معلقة {row.InvoiceNumber} — {row.SupplierName}",
                    $"إجماليها {Money(row.GrandTotal)} جنيه · معلقة من {(row.HeldAtUtc ?? row.UpdatedAtUtc):yyyy-MM-dd HH:mm} UTC",
                    "Warning", row.HeldAtUtc ?? row.UpdatedAtUtc, $"/purchases/{row.Id}/edit"))).Take(15).ToList();
            sections.Add(new("held-purchases", "فواتير شراء معلقة أو متعثرة", heldCount + failedCount,
                failedCount > 0 ? "Critical" : heldCount > 0 ? "Warning" : "Info",
                $"معلقة قديمة: {heldCount} · ترحيل متعثر: {failedCount}. المعلقة لا تؤثر في المخزون أو حساب المورد.",
                "/purchases", items));
        }

        if (Has("suppliers.view") && Has("purchases.financial.view"))
        {
            // Same علينا definition as the suppliers report: signed balance
            // netted per supplier from outstanding payables; limit null is
            // open and never alerts. Age is never labelled overdue.
            var balances = await db.SupplierPayables.AsNoTracking()
                .GroupBy(x => x.SupplierId)
                .Select(g => new { SupplierId = g.Key, Signed = g.Sum(x => x.OutstandingAmount) })
                .ToListAsync(cancellationToken);
            var limitedSuppliers = await db.Suppliers.AsNoTracking()
                .Where(x => x.MaxPayableLimit != null)
                .Select(x => new { x.Id, x.NameAr, Limit = x.MaxPayableLimit!.Value })
                .ToListAsync(cancellationToken);
            var balanceBySupplier = balances.ToDictionary(x => x.SupplierId, x => x.Signed);
            var overLimit = limitedSuppliers
                .Select(x => new { x.Id, x.NameAr, x.Limit, Signed = balanceBySupplier.GetValueOrDefault(x.Id) })
                .Where(x => x.Signed > x.Limit)
                .OrderByDescending(x => x.Signed - x.Limit).ToList();
            var unresolvedReturns = Has("purchases.view")
                ? await db.PurchaseReturnDocuments.AsNoTracking()
                    .Where(x => x.Status == PurchaseReturnStatus.Posted
                        && x.FinancialStatus != "SupplierCreditPosted")
                    .OrderByDescending(x => x.PostedAtUtc ?? x.CreatedAtUtc).Take(10)
                    .Select(x => new { x.Id, x.PostedAtUtc, x.CreatedAtUtc, SupplierName = x.SupplierId })
                    .ToListAsync(cancellationToken)
                : [];
            var unresolvedCount = Has("purchases.view")
                ? await db.PurchaseReturnDocuments.AsNoTracking()
                    .CountAsync(x => x.Status == PurchaseReturnStatus.Posted
                        && x.FinancialStatus != "SupplierCreditPosted", cancellationToken)
                : 0;
            var supplierNames = unresolvedReturns.Count == 0
                ? new Dictionary<Guid, string>()
                : await db.Suppliers.AsNoTracking()
                    .Where(x => unresolvedReturns.Select(r => r.SupplierName).Contains(x.Id))
                    .ToDictionaryAsync(x => x.Id, x => x.NameAr, cancellationToken);
            var items = overLimit.Take(10).Select(row => new OwnerAlertItemResponse(row.Id.ToString(),
                    $"مورد عدّى الحد: {row.NameAr}",
                    $"علينا {Money(row.Signed)} جنيه والحد {Money(row.Limit)} جنيه — نفس رقم تقرير الموردين",
                    "Warning", null, $"/reports/supplier-statement?supplierId={row.Id}"))
                .Concat(unresolvedReturns.Select(row => new OwnerAlertItemResponse(row.Id.ToString(),
                    $"مرتجع مشتريات ماليته غير محسومة — {supplierNames.GetValueOrDefault(row.SupplierName, "مورد")}",
                    "رصيده الدائن لسه ما اترحلش للمورد أو محتاج مراجعة مالية",
                    "Warning", row.PostedAtUtc ?? row.CreatedAtUtc,
                    "/reports/purchase-returns?financialState=unresolved")))
                .Take(15).ToList();
            sections.Add(new("suppliers", "الموردون ومرتجعات المشتريات", overLimit.Count + unresolvedCount,
                overLimit.Count + unresolvedCount > 0 ? "Warning" : "Info",
                $"موردين عدّوا حد علينا: {overLimit.Count} · مرتجعات مشتريات ماليتها غير محسومة: {unresolvedCount}. بدون حد يعني مفتوح ومش بيتنبه.",
                "/reports/suppliers?limitState=over", items));
        }

        if (Has("cash.shift.review") && Has("cash.balances.view"))
        {
            var query = db.CashierShifts.AsNoTracking().Where(x =>
                (x.Status == CashierShiftStatus.Open && x.BusinessDate < today)
                || (x.ReviewedAtUtc == null && (x.ClosedWithoutCount || x.Status == CashierShiftStatus.ClosedWithoutCount || x.Status == CashierShiftStatus.NeedsReview
                    || (x.Status == CashierShiftStatus.Closed && x.Variance != null && x.Variance != 0m))));
            var count = await query.CountAsync(cancellationToken);
            var rows = await query.OrderBy(x => x.BusinessDate).ThenBy(x => x.OpenedAtUtc).Take(10).ToListAsync(cancellationToken);
            var userIds = rows.Select(x => x.CashierUserId).Distinct().ToArray();
            var names = userIds.Length == 0 ? new Dictionary<Guid, string>() : await db.UserAccounts.AsNoTracking()
                .Where(x => userIds.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.DisplayName, cancellationToken);
            sections.Add(new("shifts", "الورديات ودرج الكاش", count, count > 0 ? "Critical" : "Info",
                "ورديات مفتوحة من يوم فات، أو تقفيل من غير عدّ، أو فرق درج لسه ما اتراجعش.",
                "/financial-shifts",
                rows.Select(row => new OwnerAlertItemResponse(row.Id.ToString(),
                    $"{names.GetValueOrDefault(row.CashierUserId, "موظف")} — وردية {row.BusinessDate:yyyy-MM-dd}",
                    row.Status == CashierShiftStatus.Open ? "لسه مفتوحة من يوم شغل فات."
                        : row.ClosedWithoutCount || row.Status == CashierShiftStatus.ClosedWithoutCount ? "اتقفلت من غير عدّ مبلغ الدرج ولسه ما اتراجعتش."
                        : $"فرق الدرج {row.VarianceText ?? Money(row.Variance ?? 0m)} جنيه ولسه ما اتراجعش.",
                    "Critical", row.ClosedAtUtc ?? row.OpenedAtUtc, "/financial-shifts")).ToList()));
        }

        var discountThreshold = Math.Max(0m, configuration.GetValue("Platform:LargeDiscountAmountThreshold", 100m));
        if (Has("reports.employee.view") && Has("sales.receipt.reprint"))
        {
            var from = calendar.GetStartOfBusinessDateUtc(today.AddDays(-6));
            var query = db.SaleDocuments.AsNoTracking().Where(x => x.Status == SaleDocumentStatus.Posted && x.CreatedAtUtc >= from
                && (x.LineDiscountTotal + x.InvoiceDiscountAmount >= discountThreshold || x.Lines.Any(line => line.IsPriceOverride)));
            var count = await query.CountAsync(cancellationToken);
            var rows = await query.OrderByDescending(x => x.CreatedAtUtc).Take(10)
                .Select(x => new { x.Id, x.DocumentNumber, x.CreatedAtUtc, Discount = x.LineDiscountTotal + x.InvoiceDiscountAmount, x.TotalText, x.ActorUserId, Overrides = x.Lines.Count(line => line.IsPriceOverride) })
                .ToListAsync(cancellationToken);
            var names = await UserNamesAsync(rows.Where(x => x.ActorUserId.HasValue).Select(x => x.ActorUserId!.Value), cancellationToken);
            sections.Add(new("discounts", "خصومات وتعديلات سعر كبيرة", count, count > 0 ? "Warning" : "Info",
                $"آخر 7 أيام: فواتير خصمها {Money(discountThreshold)} جنيه أو أكثر، أو فيها تعديل سعر بيع.",
                "/reports",
                rows.Select(row => new OwnerAlertItemResponse(row.Id.ToString(), $"فاتورة بيع {row.DocumentNumber}",
                    $"خصم {Money(row.Discount)} جنيه · إجمالي {row.TotalText} جنيه · تعديلات سعر: {row.Overrides} · بواسطة {(row.ActorUserId.HasValue ? names.GetValueOrDefault(row.ActorUserId.Value, "موظف") : "غير مسجل")}",
                    "Warning", row.CreatedAtUtc, "/sales/invoices")).ToList()));
        }

        var returnThreshold = Math.Max(0m, configuration.GetValue("Platform:LargeReturnAmountThreshold", 500m));
        if (Has("sales.return.others"))
        {
            var from = calendar.GetStartOfBusinessDateUtc(today.AddDays(-6));
            var query = db.SaleReturns.AsNoTracking().Where(x => x.Status == SaleReturnStatus.Posted && x.CreatedAtUtc >= from
                && (x.TotalRefundAmount >= returnThreshold || x.OriginalSaleId == null));
            var count = await query.CountAsync(cancellationToken);
            var rows = await query.OrderByDescending(x => x.CreatedAtUtc).Take(10)
                .Select(x => new { x.Id, x.DocumentNumber, x.CreatedAtUtc, x.TotalRefundAmount, x.OriginalSaleId, x.ActorUserId, x.Reason })
                .ToListAsync(cancellationToken);
            var names = await UserNamesAsync(rows.Where(x => x.ActorUserId.HasValue).Select(x => x.ActorUserId!.Value), cancellationToken);
            sections.Add(new("returns", "مرتجعات كبيرة أو من غير فاتورة", count, count > 0 ? "Warning" : "Info",
                $"آخر 7 أيام: مرتجع {Money(returnThreshold)} جنيه أو أكثر، أو مرتجع من غير فاتورة أصلية.",
                "/sales/returns",
                rows.Select(row => new OwnerAlertItemResponse(row.Id.ToString(), $"مرتجع {row.DocumentNumber}",
                    $"{Money(row.TotalRefundAmount)} جنيه · {(row.OriginalSaleId is null ? "من غير فاتورة أصلية" : "بفاتورة أصلية")} · بواسطة {(row.ActorUserId.HasValue ? names.GetValueOrDefault(row.ActorUserId.Value, "موظف") : "غير مسجل")} · {row.Reason}",
                    row.OriginalSaleId is null ? "Critical" : "Warning", row.CreatedAtUtc, "/sales/returns")).ToList()));
        }


        if (Has("reports.operational.view") && Has("identity.audit.view"))
        {
            // Same exception predicate and 7-business-day window as the R16
            // audit report; grouped count is exact without loading events.
            var fromDate = today.AddDays(-6);
            var fromUtc = calendar.GetStartOfBusinessDateUtc(fromDate);
            var untilUtc = calendar.GetStartOfBusinessDateUtc(today.AddDays(1));
            var groups = await db.SecurityAuditLogs.AsNoTracking()
                .Where(x => x.OccurredAtUtc >= fromUtc && x.OccurredAtUtc < untilUtc)
                .GroupBy(x => new { x.Module, x.Action, x.EventType, x.Result })
                .Select(g => new { g.Key.Module, g.Key.Action, g.Key.EventType, g.Key.Result, Count = g.Count() })
                .ToListAsync(cancellationToken);
            var exceptionCount = groups
                .Where(g => ReportsService.IsAuditException(g.Module, g.Action, g.EventType, g.Result))
                .Sum(g => g.Count);
            var deniedCount = groups
                .Where(g => string.Equals(g.Result, "DENIED", StringComparison.OrdinalIgnoreCase))
                .Sum(g => g.Count);
            var recent = await db.SecurityAuditLogs.AsNoTracking()
                .Where(x => x.OccurredAtUtc >= fromUtc && x.OccurredAtUtc < untilUtc)
                .OrderByDescending(x => x.OccurredAtUtc).ThenByDescending(x => x.Id)
                .Take(500)
                .Select(x => new { x.Id, x.OccurredAtUtc, x.Module, x.Action, x.EventType, x.Result, x.ActorUserId })
                .ToListAsync(cancellationToken);
            var exceptionRows = recent
                .Where(x => ReportsService.IsAuditException(x.Module, x.Action, x.EventType, x.Result))
                .Take(10).ToList();
            var names = Has("employees.list.view") || Has("reports.employee.view")
                ? await UserNamesAsync(exceptionRows.Where(x => x.ActorUserId.HasValue)
                    .Select(x => x.ActorUserId!.Value), cancellationToken)
                : new Dictionary<Guid, string>();
            var auditPath = $"/reports/audit-exceptions?from={fromDate:yyyy-MM-dd}&to={today:yyyy-MM-dd}&exceptionsOnly=true";
            sections.Add(new("audit-exceptions", "استثناءات التدقيق والمحاولات المرفوضة",
                exceptionCount, deniedCount > 0 ? "Critical" : exceptionCount > 0 ? "Warning" : "Info",
                $"آخر 7 أيام: استثناءات {exceptionCount} منها مرفوض بالصلاحية {deniedCount} — نفس رقم تقرير استثناءات التدقيق لنفس الفترة.",
                auditPath,
                exceptionRows.Select(row => new OwnerAlertItemResponse(row.Id.ToString(),
                    $"{row.Module} · {row.Action}",
                    $"{row.Result} · بواسطة {(row.ActorUserId.HasValue ? names.GetValueOrDefault(row.ActorUserId.Value, "حساب") : "غير مسجل")}",
                    string.Equals(row.Result, "DENIED", StringComparison.OrdinalIgnoreCase) ? "Critical" : "Warning",
                    row.OccurredAtUtc, auditPath)).ToList()));
        }

        if (Has("reports.operational.view") && Has("duplicates.review") && Has("reports.migration.view"))
        {
            // Same needs-review definition as R16 data-quality totals.
            var needsReview = await db.LegacyImportChanges.AsNoTracking()
                .CountAsync(x => x.ChangeKind == PharmaCore.Api.Modules.LegacyImport.Entities.LegacyImportChangeKind.NeedsReview,
                    cancellationToken);
            sections.Add(new("data-quality", "جودة البيانات ومطابقة القديم",
                needsReview, needsReview > 0 ? "Warning" : "Info",
                $"سجلات بيانات قديمة محتاجة مراجعة: {needsReview} — نفس رقم تقرير المكررات وجودة البيانات. الأدلة القديمة منفصلة ولا تدخل أرقام التشغيل.",
                "/reports/data-quality?section=migration&status=NeedsReview",
                needsReview == 0 ? [] : [new OwnerAlertItemResponse("migration-needs-review",
                    "راجع سجلات البيانات القديمة", $"{needsReview} سجل محتاج مراجعة قبل الاعتماد عليه.",
                    "Warning", null, "/reports/data-quality?section=migration&status=NeedsReview")]));
        }

        if (Has("platform.acceptance.view"))
        {
            var backup = backupReader.Read();
            var staleHours = Math.Clamp(configuration.GetValue("Platform:BackupStaleHours", 36), 1, 24 * 30);
            var stale = backup.FinishedAtUtc.HasValue && now - backup.FinishedAtUtc.Value > TimeSpan.FromHours(staleHours);
            var bad = backup.State == "Failed" || stale || (backup.IsReadable && backup.State == "Succeeded" && !backup.OffsiteConfigured);
            var unknown = !backup.IsReadable || backup.State is not ("Succeeded" or "Failed");
            var count = bad || unknown ? 1 : 0;
            sections.Add(new("backup", "النسخ الاحتياطي", count, bad ? "Critical" : unknown ? "Warning" : "Info",
                backup.MessageAr + (stale ? $" آخر نسخة أقدم من {staleHours} ساعة." : string.Empty),
                "/platform/acceptance",
                count == 0 ? [] : [new OwnerAlertItemResponse("backup", "راجع النسخ الاحتياطي", backup.MessageAr,
                    bad ? "Critical" : "Warning", backup.FinishedAtUtc, "/platform/acceptance")]));
        }

        var ordered = sections.OrderBy(section => section.Severity == "Critical" ? 0 : section.Severity == "Warning" ? 1 : 2)
            .ThenByDescending(section => section.Count).ToList();
        return new OwnerAlertsResponse(today, calendar.TimeZoneId, ordered.Sum(x => x.Count),
            ordered.Where(x => x.Severity == "Critical").Sum(x => x.Count),
            ordered.Where(x => x.Severity == "Warning").Sum(x => x.Count), ordered);
    }

    private bool Has(string permission) => currentUser.HasPermission(permission);
    private async Task<IReadOnlyDictionary<Guid, string>> UserNamesAsync(IEnumerable<Guid> ids, CancellationToken ct)
    {
        var distinct = ids.Distinct().ToArray();
        return distinct.Length == 0 ? new Dictionary<Guid, string>() : await db.UserAccounts.AsNoTracking()
            .Where(x => distinct.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.DisplayName, ct);
    }
    private static string Money(decimal value) => value.ToString("0.####", CultureInfo.InvariantCulture);
}
