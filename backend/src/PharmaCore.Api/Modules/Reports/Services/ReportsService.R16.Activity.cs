using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Common.Quantities;
using PharmaCore.Api.Modules.CashFinancial.Entities;
using PharmaCore.Api.Modules.Employees.Entities;
using PharmaCore.Api.Modules.Identity.Entities;
using PharmaCore.Api.Modules.Inventory.Entities;
using PharmaCore.Api.Modules.ProductsCatalog.Entities;
using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Modules.Sales.Entities;
using PharmaCore.Api.Modules.SuppliersPurchases.Entities;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>R16 employee/user activity. Every figure reuses the definition of
/// its source report (R9 sales/returns/discounts, R11 purchases, R13
/// stocktake/losses, R14 collections/payments/expenses/shifts) on the
/// Africa/Cairo business date; held and reversal bases are labelled and
/// never mixed into posted totals. Actor identity is the recorded user,
/// linked to an employee only through Employee.UserAccountId.</summary>
public sealed partial class ReportsService
{
    internal static bool IsSensitiveAudit(string module, string action, string eventType)
    {
        var text = $"{module} {action} {eventType}".ToLowerInvariant();
        return new[]
        {
            "identity", "permission", "role", "password", "session", "lockout",
            "discount", "override", "price", "salary", "owner-capital", "owner_capital",
            "duplicate_merge", "export", "return_others", "shift_close_without",
            "opening_balance", "legacy", "cutover", "bootstrap", "denied",
        }.Any(text.Contains);
    }

    internal static bool IsAuditException(string module, string action, string eventType, string result) =>
        !string.Equals(result, "SUCCESS", StringComparison.OrdinalIgnoreCase)
        || IsSensitiveAudit(module, action, eventType);

    private static string LinkLabelAr(string link) => link switch
    {
        "linked" => "موظف مربوط بحساب",
        "unlinked" => "حساب مستخدم غير مربوط بموظف",
        "unassigned" => "غير مسجل / بدون موظف",
        _ => "محجوب بالصلاحية",
    };

    private sealed class ActorAcc
    {
        public Guid? UserId;
        public DateTimeOffset? Last;
        public int SalesInvoices, SalesLines, Returns, ReturnLines, ReturnsUnknown, ReturnsOthers, ReturnsNoInvoice;
        public decimal Gross, Discount, ProductNet, Service, InvoiceTotal, ReturnsCommercial, ReturnRefund;
        public int DiscountInvoices, OverrideLines; public decimal OverrideDelta;
        public decimal? MaxDiscountPercent; public int OverLimit; public bool OverLimitKnown;
        public int HeldCreated, HeldStill, HeldCompleted, HeldCancelled;
        public int PurchasePosted, PurchaseHeldNow, PurchaseReturns, PurchaseReturnsUnresolved;
        public decimal PurchaseValue, PurchaseHeldValue;
        public int Stocktake, StocktakeShort, StocktakeOver, StocktakeZero, StocktakeUnknown;
        public decimal StocktakeNetValue;
        public int Adjustments, Losses, LossUnknown; public decimal LossKnown;
        public int PriceChanges, PriceBatches, LabelsQueued, LabelsPrinted, LabelsPrintedQty;
        public int Collections, SupplierPayments; public decimal CollectionsNet, SupplierPaymentsNet;
        public int Expenses, OtherIncome, SalaryDocs;
        public decimal ExpensesNet, OtherIncomeNet, SalaryNet;
        public int Shifts, ShiftVariances, Forgotten, ClosedNoCount;
        public decimal ShiftVarianceNet, ShiftShortage, ShiftSurplus;
        public int Merges, Denied, AuditExceptions;
        public void Touch(DateTimeOffset? at)
        { if (at.HasValue && (Last is null || at > Last)) Last = at; }
        public void Add(ActorAcc o)
        {
            Touch(o.Last);
            SalesInvoices += o.SalesInvoices; SalesLines += o.SalesLines; Returns += o.Returns;
            ReturnLines += o.ReturnLines; ReturnsUnknown += o.ReturnsUnknown;
            ReturnsOthers += o.ReturnsOthers; ReturnsNoInvoice += o.ReturnsNoInvoice;
            Gross += o.Gross; Discount += o.Discount; ProductNet += o.ProductNet;
            Service += o.Service; InvoiceTotal += o.InvoiceTotal;
            ReturnsCommercial += o.ReturnsCommercial; ReturnRefund += o.ReturnRefund;
            DiscountInvoices += o.DiscountInvoices; OverrideLines += o.OverrideLines;
            OverrideDelta += o.OverrideDelta; OverLimit += o.OverLimit;
            OverLimitKnown |= o.OverLimitKnown;
            if (o.MaxDiscountPercent.HasValue)
                MaxDiscountPercent = MaxDiscountPercent.HasValue
                    ? Math.Max(MaxDiscountPercent.Value, o.MaxDiscountPercent.Value) : o.MaxDiscountPercent;
            HeldCreated += o.HeldCreated; HeldStill += o.HeldStill;
            HeldCompleted += o.HeldCompleted; HeldCancelled += o.HeldCancelled;
            PurchasePosted += o.PurchasePosted; PurchaseHeldNow += o.PurchaseHeldNow;
            PurchaseReturns += o.PurchaseReturns; PurchaseReturnsUnresolved += o.PurchaseReturnsUnresolved;
            PurchaseValue += o.PurchaseValue; PurchaseHeldValue += o.PurchaseHeldValue;
            Stocktake += o.Stocktake; StocktakeShort += o.StocktakeShort;
            StocktakeOver += o.StocktakeOver; StocktakeZero += o.StocktakeZero;
            StocktakeUnknown += o.StocktakeUnknown; StocktakeNetValue += o.StocktakeNetValue;
            Adjustments += o.Adjustments; Losses += o.Losses; LossUnknown += o.LossUnknown;
            LossKnown += o.LossKnown; PriceChanges += o.PriceChanges; PriceBatches += o.PriceBatches;
            LabelsQueued += o.LabelsQueued; LabelsPrinted += o.LabelsPrinted;
            LabelsPrintedQty += o.LabelsPrintedQty;
            Collections += o.Collections; SupplierPayments += o.SupplierPayments;
            CollectionsNet += o.CollectionsNet; SupplierPaymentsNet += o.SupplierPaymentsNet;
            Expenses += o.Expenses; OtherIncome += o.OtherIncome; SalaryDocs += o.SalaryDocs;
            ExpensesNet += o.ExpensesNet; OtherIncomeNet += o.OtherIncomeNet; SalaryNet += o.SalaryNet;
            Shifts += o.Shifts; ShiftVariances += o.ShiftVariances;
            Forgotten += o.Forgotten; ClosedNoCount += o.ClosedNoCount;
            ShiftVarianceNet += o.ShiftVarianceNet; ShiftShortage += o.ShiftShortage;
            ShiftSurplus += o.ShiftSurplus; Merges += o.Merges; Denied += o.Denied;
            AuditExceptions += o.AuditExceptions;
        }
    }

    private static void R16Bounded(int count, string what)
    {
        if (count > 50_000)
            throw ExportLimit($"{what} في الفترة أكبر من الحد الآمن (50,000). ضيّق الفترة أو الفلاتر.");
    }

    public async Task<EmployeeActivityResponse> EmployeeActivityAsync(
        EmployeeActivityRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        if (request.Page < 1) throw InvalidField("page", "رقم الصفحة غير صحيح.");
        var includeIdentity = CanEmployee(permissions);
        var includeCost = permissions.Contains("reports.cost.view");
        var includePurchaseMoney = includeCost || permissions.Contains("purchases.financial.view");
        var includeFinancial = permissions.Contains("reports.financial.view")
            && permissions.Contains("cash.summary.view");
        var includeSalary = permissions.Contains("employees.salary.view");
        if (request.EmployeeUserId.HasValue && !includeIdentity)
            throw new ApplicationBlockedException("فلتر الموظف يحتاج صلاحية عرض الموظفين.", ["REPORT_PERMISSION_REQUIRED"]);
        var linkFilter = string.IsNullOrWhiteSpace(request.LinkStatus) ? null
            : request.LinkStatus.Trim().ToLowerInvariant();
        if (linkFilter is not (null or "linked" or "unlinked" or "unassigned"))
            throw InvalidField("linkStatus", "حالة الربط لازم تكون مربوط أو غير مربوط أو غير مسجل.");
        if (linkFilter is not null && !includeIdentity)
            throw new ApplicationBlockedException("فلتر الربط يحتاج صلاحية عرض الموظفين.", ["REPORT_PERMISSION_REQUIRED"]);
        var search = NormalizeSearch(request.Search);
        if (search is not null && !includeIdentity)
            throw new ApplicationBlockedException("البحث بالاسم يحتاج صلاحية عرض الموظفين.", ["REPORT_PERMISSION_REQUIRED"]);
        var sort = (request.SortBy ?? "lastActivity").Trim();
        if (sort is not ("lastActivity" or "name" or "sales" or "returns" or "discount"
            or "purchases" or "stocktake" or "collections" or "shifts" or "denied" or "exceptions"))
            throw InvalidField("sortBy", "ترتيب نشاط الموظفين غير معروف.");
        if (sort is "purchases" && !includePurchaseMoney
            || sort is "collections" or "shifts" && !includeFinancial)
            throw new ApplicationBlockedException("الترتيب ده يحتاج صلاحية مالية/تكلفة.", ["REPORT_PERMISSION_REQUIRED"]);
        var descending = !string.Equals(request.SortDirection, "asc", StringComparison.OrdinalIgnoreCase);
        var (from, to) = R9Period(request.From, request.To);
        var fromUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(from);
        var untilUtc = pharmacyCalendar.GetStartOfBusinessDateUtc(to.AddDays(1));
        var today = pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var storeId = request.StoreId;

        await using var snapshot = db.Database.CurrentTransaction is null
            ? await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct) : null;

        var accs = new Dictionary<string, ActorAcc>(StringComparer.Ordinal);
        ActorAcc Acc(Guid? userId)
        {
            var key = userId?.ToString("D") ?? "unassigned";
            if (!accs.TryGetValue(key, out var acc))
                accs[key] = acc = new ActorAcc { UserId = userId };
            return acc;
        }

        // --- Sales (R9 posted, PostedAtUtc) + discounts/overrides vs current limit ---
        var sales = await db.SaleDocuments.AsNoTracking()
            .Where(x => x.Status == SaleDocumentStatus.Posted
                && x.PostedAtUtc >= fromUtc && x.PostedAtUtc < untilUtc
                && (storeId == null || x.StoreLocationId == storeId))
            .Select(x => new { x.Id, x.ActorUserId, x.PostedAtUtc, x.Subtotal, x.AdditionalChargeTotal, x.Total })
            .Take(50_001).ToListAsync(ct);
        R16Bounded(sales.Count, "فواتير البيع");
        var saleIds = sales.Select(x => x.Id).ToArray();
        var saleLines = saleIds.Length == 0 ? [] : await db.SaleLines.AsNoTracking()
            .Where(x => saleIds.Contains(x.SaleDocumentId))
            .Select(x => new
            {
                x.SaleDocumentId, x.GrossAmount, x.LineTotal, x.LineDiscountAmount,
                x.AllocatedInvoiceDiscountAmount, x.IsPriceOverride,
                x.OriginalUnitPrice, x.UnitPrice, x.ExactQuantityNumerator, x.ExactQuantityDenominator,
            }).Take(50_001).ToListAsync(ct);
        R16Bounded(saleLines.Count, "سطور البيع");
        var linesBySale = saleLines.GroupBy(x => x.SaleDocumentId)
            .ToDictionary(g => g.Key, g => g.ToArray());
        var userLimits = new Dictionary<Guid, (decimal? Percent, decimal? Amount)>();
        foreach (var sale in sales)
        {
            var acc = Acc(sale.ActorUserId); acc.Touch(sale.PostedAtUtc);
            acc.SalesInvoices++; acc.Service += sale.AdditionalChargeTotal; acc.InvoiceTotal += sale.Total;
            var lines = linesBySale.GetValueOrDefault(sale.Id) ?? [];
            acc.SalesLines += lines.Length;
            var invoiceDiscount = 0m; var hasDiscountOrOverride = false;
            foreach (var line in lines)
            {
                acc.Gross += line.GrossAmount;
                acc.Discount += line.GrossAmount - line.LineTotal;
                acc.ProductNet += line.LineTotal;
                invoiceDiscount += line.GrossAmount - line.LineTotal;
                if (line.GrossAmount != line.LineTotal || line.IsPriceOverride) hasDiscountOrOverride = true;
                if (line.IsPriceOverride)
                {
                    acc.OverrideLines++;
                    var qty = ExactQty(line.ExactQuantityNumerator, line.ExactQuantityDenominator, null);
                    if (qty.HasValue && qty.Value.TryToDecimal(out var q))
                        acc.OverrideDelta += Math.Round((line.OriginalUnitPrice - line.UnitPrice) * q, 4);
                }
            }
            if (hasDiscountOrOverride)
            {
                acc.DiscountInvoices++;
                if (sale.Subtotal > 0)
                {
                    var percent = Math.Round(invoiceDiscount / sale.Subtotal * 100m, 4);
                    acc.MaxDiscountPercent = acc.MaxDiscountPercent.HasValue
                        ? Math.Max(acc.MaxDiscountPercent.Value, percent) : percent;
                }
                if (sale.ActorUserId.HasValue)
                {
                    if (!userLimits.TryGetValue(sale.ActorUserId.Value, out var limit))
                    {
                        var user = await db.UserAccounts.AsNoTracking()
                            .Where(x => x.Id == sale.ActorUserId.Value)
                            .Select(x => new { x.MaxSalesDiscountPercent, x.MaxSalesDiscountAmount })
                            .SingleOrDefaultAsync(ct);
                        limit = (user?.MaxSalesDiscountPercent, user?.MaxSalesDiscountAmount);
                        userLimits[sale.ActorUserId.Value] = limit;
                    }
                    acc.OverLimitKnown = true;
                    if (limit.Percent.HasValue && sale.Subtotal > 0
                            && Math.Round(invoiceDiscount / sale.Subtotal * 100m, 4) > limit.Percent.Value
                        || limit.Amount.HasValue && invoiceDiscount > limit.Amount.Value)
                        acc.OverLimit++;
                }
            }
        }

        // --- Returns (R9 event basis; commercial = cumulative allocation) ---
        var returns = await db.SaleReturns.AsNoTracking()
            .Where(x => x.Status == SaleReturnStatus.Posted
                && x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc < untilUtc
                && (storeId == null || x.StoreLocationId == storeId))
            .Select(x => new { x.Id, x.ActorUserId, x.CreatedAtUtc, x.OriginalSaleId, x.TotalRefundAmount })
            .Take(50_001).ToListAsync(ct);
        R16Bounded(returns.Count, "مرتجعات البيع");
        var returnIds = returns.Select(x => x.Id).ToArray();
        var returnLines = returnIds.Length == 0 ? [] : await db.SaleReturnLines.AsNoTracking()
            .Where(x => returnIds.Contains(x.SaleReturnId))
            .Select(x => new { x.Id, x.SaleReturnId, x.OriginalSaleLineId, x.ExactQuantityNumerator, x.ExactQuantityDenominator })
            .Take(50_001).ToListAsync(ct);
        R16Bounded(returnLines.Count, "سطور مرتجعات البيع");
        var commercialByLine = await ReturnCommercialAsync(returnLines.Select(x => x.Id).ToArray(), ct);
        var originalSaleIds = returns.Where(x => x.OriginalSaleId.HasValue)
            .Select(x => x.OriginalSaleId!.Value).Distinct().ToArray();
        var originalActors = originalSaleIds.Length == 0
            ? new Dictionary<Guid, Guid?>()
            : await db.SaleDocuments.AsNoTracking().Where(x => originalSaleIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.ActorUserId, ct);
        var linesByReturn = returnLines.GroupBy(x => x.SaleReturnId)
            .ToDictionary(g => g.Key, g => g.ToArray());
        foreach (var ret in returns)
        {
            var acc = Acc(ret.ActorUserId); acc.Touch(ret.CreatedAtUtc);
            acc.Returns++; acc.ReturnRefund += ret.TotalRefundAmount;
            if (ret.OriginalSaleId is null) acc.ReturnsNoInvoice++;
            else if (originalActors.TryGetValue(ret.OriginalSaleId.Value, out var originalActor)
                && originalActor.HasValue && originalActor != ret.ActorUserId)
                acc.ReturnsOthers++;
            foreach (var line in linesByReturn.GetValueOrDefault(ret.Id) ?? [])
            {
                acc.ReturnLines++;
                if (commercialByLine.TryGetValue(line.Id, out var value) && value.HasValue)
                    acc.ReturnsCommercial += value.Value;
                else acc.ReturnsUnknown++;
            }
        }

        // --- Held sales (created in period; still-held is a current state) ---
        var heldSales = await db.HeldSales.AsNoTracking()
            .Where(x => x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc < untilUtc
                && (storeId == null || x.StoreLocationId == storeId))
            .Select(x => new { x.CreatedByUserId, x.Status, x.CreatedAtUtc, x.UpdatedAtUtc })
            .Take(50_001).ToListAsync(ct);
        R16Bounded(heldSales.Count, "الفواتير المعلقة");
        foreach (var held in heldSales)
        {
            var acc = Acc(held.CreatedByUserId); acc.Touch(held.UpdatedAtUtc);
            acc.HeldCreated++;
            if (held.Status == HeldSaleStatus.Held) acc.HeldStill++;
            else if (held.Status == HeldSaleStatus.Completed) acc.HeldCompleted++;
            else if (held.Status == HeldSaleStatus.Cancelled) acc.HeldCancelled++;
        }

        // --- Purchases (R11: posted by supplier invoice date; held = now) ---
        var purchases = await db.PurchaseDocuments.AsNoTracking()
            .Where(x => x.Status == PurchaseDocumentStatus.Posted
                && x.InvoiceDate >= from && x.InvoiceDate <= to
                && (storeId == null || x.StoreLocationId == storeId))
            .Select(x => new { Actor = x.PostedByUserId ?? x.CreatedByUserId, x.GrandTotal, x.PostedAtUtc, x.InvoiceDate })
            .Take(50_001).ToListAsync(ct);
        R16Bounded(purchases.Count, "فواتير الشراء");
        foreach (var purchase in purchases)
        {
            var acc = Acc(purchase.Actor);
            acc.Touch(purchase.PostedAtUtc ?? pharmacyCalendar.GetStartOfBusinessDateUtc(purchase.InvoiceDate));
            acc.PurchasePosted++; acc.PurchaseValue += purchase.GrandTotal;
        }
        var heldPurchases = await db.PurchaseDocuments.AsNoTracking()
            .Where(x => x.Status == PurchaseDocumentStatus.Held
                && (storeId == null || x.StoreLocationId == storeId))
            .Select(x => new { Actor = x.HeldByUserId ?? x.CreatedByUserId, x.GrandTotal, x.HeldAtUtc, x.UpdatedAtUtc })
            .Take(50_001).ToListAsync(ct);
        R16Bounded(heldPurchases.Count, "فواتير الشراء المعلقة");
        foreach (var held in heldPurchases)
        {
            var acc = Acc(held.Actor); acc.Touch(held.HeldAtUtc ?? held.UpdatedAtUtc);
            acc.PurchaseHeldNow++; acc.PurchaseHeldValue += held.GrandTotal;
        }
        var purchaseReturns = await db.PurchaseReturnDocuments.AsNoTracking()
            .Where(x => x.Status == PurchaseReturnStatus.Posted
                && (x.PostedAtUtc ?? x.CreatedAtUtc) >= fromUtc
                && (x.PostedAtUtc ?? x.CreatedAtUtc) < untilUtc
                && (storeId == null || x.StoreLocationId == storeId))
            .Select(x => new { x.CreatedByUserId, x.FinancialStatus, x.PostedAtUtc, x.CreatedAtUtc })
            .Take(50_001).ToListAsync(ct);
        R16Bounded(purchaseReturns.Count, "مرتجعات المشتريات");
        foreach (var ret in purchaseReturns)
        {
            var acc = Acc(ret.CreatedByUserId); acc.Touch(ret.PostedAtUtc ?? ret.CreatedAtUtc);
            acc.PurchaseReturns++;
            if (ret.FinancialStatus != "SupplierCreditPosted") acc.PurchaseReturnsUnresolved++;
        }

        // --- Stocktake (R13) + adjustments/losses ---
        var countItems = await (from item in db.StockCountItems.AsNoTracking()
                                join session in db.StockCountSessions.AsNoTracking()
                                    on item.StockCountSessionId equals session.Id
                                where item.Status == StockCountItemStatus.Posted
                                    && item.CountedAtUtc >= fromUtc && item.CountedAtUtc < untilUtc
                                    && (storeId == null || session.StoreLocationId == storeId)
                                select new
                                {
                                    item.Id, item.CountedByUserId, item.CountedAtUtc,
                                    item.BeforeExactNumerator, item.BeforeExactDenominator,
                                    item.AfterExactNumerator, item.AfterExactDenominator,
                                }).Take(50_001).ToListAsync(ct);
        R16Bounded(countItems.Count, "أصناف الجرد");
        var countItemIds = countItems.Select(x => x.Id).ToArray();
        var countMovements = countItemIds.Length == 0 ? [] : await db.StockMovements.AsNoTracking()
            .Where(x => x.StockCountItemId != null && countItemIds.Contains(x.StockCountItemId.Value)
                && x.State == StockMovementState.Posted)
            .Select(x => new { x.Id, x.StockCountItemId, x.CostStatus }).ToListAsync(ct);
        var costByMovement = await KnownCostByMovementAsync(
            countMovements.Select(x => x.Id).ToArray(), ct);
        var movementsByItem = countMovements.GroupBy(x => x.StockCountItemId!.Value)
            .ToDictionary(g => g.Key, g => g.ToArray());
        foreach (var item in countItems)
        {
            var acc = Acc(item.CountedByUserId); acc.Touch(item.CountedAtUtc);
            acc.Stocktake++;
            var before = ExactQty(item.BeforeExactNumerator, item.BeforeExactDenominator, null) ?? ExactRational.Zero;
            var after = ExactQty(item.AfterExactNumerator, item.AfterExactDenominator, null) ?? ExactRational.Zero;
            var diff = after.Subtract(before);
            if (diff.IsZero) acc.StocktakeZero++;
            else if (diff.IsNegative) acc.StocktakeShort++;
            else acc.StocktakeOver++;
            var itemMovements = movementsByItem.GetValueOrDefault(item.Id) ?? [];
            var unknown = itemMovements.Any(m =>
                m.CostStatus is not (InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero)
                || !costByMovement.TryGetValue(m.Id, out var c) || c.Unknown || c.Events == 0);
            if (unknown) acc.StocktakeUnknown++;
            else acc.StocktakeNetValue += itemMovements.Sum(m =>
                costByMovement.TryGetValue(m.Id, out var c) ? c.SignedKnown : 0m);
        }

        var adjustments = await db.StockMovements.AsNoTracking()
            .Where(x => x.State == StockMovementState.Posted
                && x.MovementType == StockMovementType.Adjustment
                && x.LossReason != InventoryLossReason.CountCorrection
                && x.EffectiveAtUtc >= fromUtc && x.EffectiveAtUtc < untilUtc
                && (storeId == null || x.StoreLocationId == storeId))
            .Select(x => new { x.Id, x.ActorUserId, x.EffectiveAtUtc, x.LossReason, x.Quantity, x.CostStatus })
            .Take(50_001).ToListAsync(ct);
        R16Bounded(adjustments.Count, "تسويات المخزون");
        var lossCosts = await KnownCostByMovementAsync(adjustments.Select(x => x.Id).ToArray(), ct);
        foreach (var movement in adjustments)
        {
            var acc = Acc(movement.ActorUserId); acc.Touch(movement.EffectiveAtUtc);
            acc.Adjustments++;
            if (movement.LossReason.HasValue && movement.Quantity is < 0)
            {
                acc.Losses++;
                var known = movement.CostStatus is InventoryCostStatus.Verified
                    or InventoryCostStatus.VerifiedZero or InventoryCostStatus.Partial;
                if (known && lossCosts.TryGetValue(movement.Id, out var c))
                    acc.LossKnown += -c.SignedKnown;
                if (movement.CostStatus is not (InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero)
                    || !lossCosts.TryGetValue(movement.Id, out var cc) || cc.Unknown || cc.Events == 0)
                    acc.LossUnknown++;
            }
        }

        // --- Price / label (no store dimension; excluded under a store filter) ---
        var undatedCash = 0; var otherCurrencyCash = 0;
        if (storeId is null)
        {
            var prices = await db.ProductSalePrices.AsNoTracking()
                .Where(x => x.EffectiveFromUtc >= fromUtc && x.EffectiveFromUtc < untilUtc)
                .Select(x => new { x.CreatedByUserId, x.EffectiveFromUtc })
                .Take(50_001).ToListAsync(ct);
            R16Bounded(prices.Count, "تغييرات الأسعار");
            foreach (var price in prices)
            { var a = Acc(price.CreatedByUserId); a.Touch(price.EffectiveFromUtc); a.PriceChanges++; }
            var batches = await db.ProductPriceBulkBatches.AsNoTracking()
                .Where(x => x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc < untilUtc)
                .Select(x => new { x.CreatedByUserId, x.CreatedAtUtc })
                .Take(50_001).ToListAsync(ct);
            R16Bounded(batches.Count, "دفعات تغيير الأسعار");
            foreach (var batch in batches)
            { var a = Acc(batch.CreatedByUserId); a.Touch(batch.CreatedAtUtc); a.PriceBatches++; }
            var queued = await db.ProductLabelPrintQueueItems.AsNoTracking()
                .Where(x => x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc < untilUtc)
                .Select(x => new { x.CreatedByUserId, x.CreatedAtUtc })
                .Take(50_001).ToListAsync(ct);
            R16Bounded(queued.Count, "ملصقات الأسعار");
            foreach (var label in queued)
            { var a = Acc(label.CreatedByUserId); a.Touch(label.CreatedAtUtc); a.LabelsQueued++; }
            var printed = await db.ProductLabelPrintQueueItems.AsNoTracking()
                .Where(x => x.PrintedAtUtc >= fromUtc && x.PrintedAtUtc < untilUtc)
                .Select(x => new { x.PrintedByUserId, x.PrintedAtUtc, x.Quantity })
                .Take(50_001).ToListAsync(ct);
            R16Bounded(printed.Count, "ملصقات الأسعار المطبوعة");
            foreach (var label in printed)
            {
                var a = Acc(label.PrintedByUserId); a.Touch(label.PrintedAtUtc);
                a.LabelsPrinted++; a.LabelsPrintedQty += label.Quantity;
            }
        }

        // --- Collections / supplier payments (R14 business date, EGP only) ---
        var accounts = await db.FinancialAccounts.AsNoTracking()
            .Select(x => new { x.Id, x.StoreLocationId, x.Currency })
            .ToDictionaryAsync(x => x.Id, ct);
        var cashMovements = await db.AccountMovements.AsNoTracking()
            .Where(x => x.BusinessDate >= from && x.BusinessDate <= to)
            .Select(x => new
            {
                x.Id, x.AccountId, x.MovementType, x.Amount, x.ActorUserId,
                x.ReversesMovementId, x.CreatedAtUtc, x.BusinessDate,
            }).Take(50_001).ToListAsync(ct);
        R16Bounded(cashMovements.Count, "حركات النقدية");
        var reversalOriginalIds = cashMovements.Where(x => x.ReversesMovementId.HasValue)
            .Select(x => x.ReversesMovementId!.Value).Distinct().ToArray();
        var originalTypes = reversalOriginalIds.Length == 0
            ? new Dictionary<Guid, FinancialMovementType>()
            : await db.AccountMovements.AsNoTracking()
                .Where(x => reversalOriginalIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.MovementType, ct);
        foreach (var movement in cashMovements)
        {
            if (!accounts.TryGetValue(movement.AccountId, out var account)) continue;
            if (storeId.HasValue && account.StoreLocationId != storeId) continue;
            var effective = movement.MovementType == FinancialMovementType.Reversal
                && movement.ReversesMovementId.HasValue
                && originalTypes.TryGetValue(movement.ReversesMovementId.Value, out var original)
                ? original : movement.MovementType;
            if (effective is not (FinancialMovementType.CustomerCollection
                or FinancialMovementType.SupplierPayment)) continue;
            if (!string.Equals(account.Currency, "EGP", StringComparison.OrdinalIgnoreCase))
            { otherCurrencyCash++; continue; }
            var acc = Acc(movement.ActorUserId); acc.Touch(movement.CreatedAtUtc);
            if (effective == FinancialMovementType.CustomerCollection)
            { acc.Collections++; acc.CollectionsNet += movement.Amount; }
            else { acc.SupplierPayments++; acc.SupplierPaymentsNet += movement.Amount; }
        }
        undatedCash = await db.AccountMovements.AsNoTracking().CountAsync(x =>
            x.BusinessDate == null && x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc < untilUtc
            && (x.MovementType == FinancialMovementType.CustomerCollection
                || x.MovementType == FinancialMovementType.SupplierPayment), ct);

        // --- Expenses / other income / salary documents (R14 net basis) ---
        var salaryDocIds = (await db.SalaryPayments.AsNoTracking()
            .Select(x => x.FinancialDocumentId).ToListAsync(ct)).ToHashSet();
        var finDocs = await db.FinancialDocuments.AsNoTracking()
            .Where(x => x.BusinessDate >= from && x.BusinessDate <= to
                && x.Status != FinancialDocumentStatus.Draft)
            .Select(x => new
            {
                x.Id, x.Kind, x.AccountId, x.Amount, x.Status,
                Actor = x.PostedByUserId ?? x.CreatedByUserId, x.PostedAtUtc, x.CreatedAtUtc,
            }).Take(50_001).ToListAsync(ct);
        R16Bounded(finDocs.Count, "المستندات المالية");
        foreach (var doc in finDocs)
        {
            if (!accounts.TryGetValue(doc.AccountId, out var account)) continue;
            if (storeId.HasValue && account.StoreLocationId != storeId) continue;
            if (!string.Equals(account.Currency, "EGP", StringComparison.OrdinalIgnoreCase)) continue;
            var acc = Acc(doc.Actor); acc.Touch(doc.PostedAtUtc ?? doc.CreatedAtUtc);
            var net = doc.Status == FinancialDocumentStatus.Posted ? doc.Amount : 0m;
            if (salaryDocIds.Contains(doc.Id))
            { acc.SalaryDocs++; acc.SalaryNet += net; }
            else if (doc.Kind == FinancialDocumentKind.Expense)
            { acc.Expenses++; acc.ExpensesNet += net; }
            else if (doc.Kind == FinancialDocumentKind.OtherIncome)
            { acc.OtherIncome++; acc.OtherIncomeNet += net; }
        }

        // --- Shifts (R14) ---
        var shifts = await db.CashierShifts.AsNoTracking()
            .Where(x => x.BusinessDate >= from && x.BusinessDate <= to)
            .Select(x => new
            {
                x.AccountId, x.CashierUserId, x.BusinessDate, x.Status,
                VarianceAmount = x.Variance, x.OpenedAtUtc, x.ClosedAtUtc, x.ClosedWithoutCount,
            }).Take(50_001).ToListAsync(ct);
        R16Bounded(shifts.Count, "الورديات");
        foreach (var shift in shifts)
        {
            if (!accounts.TryGetValue(shift.AccountId, out var account)) continue;
            if (storeId.HasValue && account.StoreLocationId != storeId) continue;
            var acc = Acc(shift.CashierUserId); acc.Touch(shift.ClosedAtUtc ?? shift.OpenedAtUtc);
            acc.Shifts++;
            if (shift.VarianceAmount.HasValue && shift.VarianceAmount.Value != 0)
            {
                acc.ShiftVariances++;
                acc.ShiftVarianceNet += shift.VarianceAmount.Value;
                if (shift.VarianceAmount.Value < 0) acc.ShiftShortage += -shift.VarianceAmount.Value;
                else acc.ShiftSurplus += shift.VarianceAmount.Value;
            }
            if (shift.Status == CashierShiftStatus.Open && shift.BusinessDate < today) acc.Forgotten++;
            if (shift.ClosedWithoutCount || shift.Status == CashierShiftStatus.ClosedWithoutCount)
                acc.ClosedNoCount++;
        }

        // --- Duplicate merges + denied/audit exceptions (no store dimension) ---
        if (storeId is null)
        {
            var merges = await db.DuplicateMerges.AsNoTracking()
                .Where(x => x.CreatedAtUtc >= fromUtc && x.CreatedAtUtc < untilUtc)
                .Select(x => new { x.CreatedByUserId, x.CreatedAtUtc })
                .Take(50_001).ToListAsync(ct);
            R16Bounded(merges.Count, "عمليات دمج المكررات");
            foreach (var merge in merges)
            { var a = Acc(merge.CreatedByUserId); a.Touch(merge.CreatedAtUtc); a.Merges++; }
            var audit = await db.SecurityAuditLogs.AsNoTracking()
                .Where(x => x.OccurredAtUtc >= fromUtc && x.OccurredAtUtc < untilUtc)
                .Select(x => new { x.ActorUserId, x.Module, x.Action, x.EventType, x.Result, x.OccurredAtUtc })
                .Take(50_001).ToListAsync(ct);
            R16Bounded(audit.Count, "أحداث التدقيق");
            foreach (var row in audit)
            {
                var denied = string.Equals(row.Result, "DENIED", StringComparison.OrdinalIgnoreCase);
                var exception = IsAuditException(row.Module, row.Action, row.EventType, row.Result);
                if (!denied && !exception) continue;
                var a = Acc(row.ActorUserId); a.Touch(row.OccurredAtUtc);
                if (denied) a.Denied++;
                if (exception) a.AuditExceptions++;
            }
        }

        // --- Identity resolution (never inferred) ---
        var actorIds = accs.Values.Where(x => x.UserId.HasValue)
            .Select(x => x.UserId!.Value).Distinct().ToArray();
        if (request.EmployeeUserId.HasValue && Array.IndexOf(actorIds, request.EmployeeUserId.Value) < 0)
        { Acc(request.EmployeeUserId.Value); actorIds = [.. actorIds, request.EmployeeUserId.Value]; }
        var users = actorIds.Length == 0 ? new Dictionary<Guid, UserAccount>()
            : await db.UserAccounts.AsNoTracking().Where(x => actorIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, ct);
        var employees = actorIds.Length == 0 ? new Dictionary<Guid, Employee>()
            : await db.Employees.AsNoTracking()
                .Where(x => x.UserAccountId != null && actorIds.Contains(x.UserAccountId.Value))
                .ToDictionaryAsync(x => x.UserAccountId!.Value, ct);
        string LinkOf(ActorAcc acc) => acc.UserId is null ? "unassigned"
            : employees.ContainsKey(acc.UserId.Value) ? "linked" : "unlinked";

        var rows = accs.Values.ToList();
        if (request.EmployeeUserId.HasValue)
            rows = rows.Where(x => x.UserId == request.EmployeeUserId.Value).ToList();
        if (linkFilter is not null)
            rows = rows.Where(x => LinkOf(x) == linkFilter).ToList();
        if (search is not null)
            rows = rows.Where(acc =>
            {
                if (acc.UserId is null) return "غير مسجل".Contains(search, StringComparison.OrdinalIgnoreCase);
                var user = users.GetValueOrDefault(acc.UserId.Value);
                var employee = employees.GetValueOrDefault(acc.UserId.Value);
                return (user?.DisplayName.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (user?.Username.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (employee?.NameAr.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (employee?.NameEn?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false)
                    || (employee?.EmployeeCode?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false);
            }).ToList();

        if (!includeIdentity && rows.Count > 0)
        {
            var merged = new ActorAcc();
            foreach (var row in rows) merged.Add(row);
            rows = [merged];
        }

        string NameOf(ActorAcc acc) => acc.UserId is null ? "غير مسجل / بدون موظف"
            : employees.TryGetValue(acc.UserId.Value, out var e) ? e.NameAr
            : users.TryGetValue(acc.UserId.Value, out var u) ? u.DisplayName : "حساب غير معروف";
        IOrderedEnumerable<ActorAcc> ordered = sort switch
        {
            "name" => descending
                ? rows.OrderByDescending(NameOf, StringComparer.Ordinal)
                : rows.OrderBy(NameOf, StringComparer.Ordinal),
            "sales" => Order(rows, x => x.InvoiceTotal, descending),
            "returns" => Order(rows, x => (decimal)x.Returns, descending),
            "discount" => Order(rows, x => x.Discount, descending),
            "purchases" => Order(rows, x => x.PurchaseValue, descending),
            "stocktake" => Order(rows, x => (decimal)x.Stocktake, descending),
            "collections" => Order(rows, x => x.CollectionsNet, descending),
            "shifts" => Order(rows, x => (decimal)x.ShiftVariances, descending),
            "denied" => Order(rows, x => (decimal)x.Denied, descending),
            "exceptions" => Order(rows, x => (decimal)x.AuditExceptions, descending),
            _ => descending
                ? rows.OrderByDescending(x => x.Last ?? DateTimeOffset.MinValue)
                : rows.OrderBy(x => x.Last ?? DateTimeOffset.MinValue),
        };
        var sorted = ordered.ThenBy(x => x.UserId?.ToString("D") ?? "zzzz", StringComparer.Ordinal).ToArray();
        var totalCount = sorted.Length;
        var pageRows = sorted.Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize).ToArray();

        EmployeeActivityRowDto ToRow(ActorAcc acc)
        {
            var link = includeIdentity ? LinkOf(acc) : "masked";
            var user = includeIdentity && acc.UserId.HasValue
                ? users.GetValueOrDefault(acc.UserId.Value) : null;
            var employee = includeIdentity && acc.UserId.HasValue
                ? employees.GetValueOrDefault(acc.UserId.Value) : null;
            var display = !includeIdentity ? "محجوب بالصلاحية"
                : acc.UserId is null ? "غير مسجل / بدون موظف"
                : employee?.NameAr ?? user?.DisplayName ?? "حساب غير معروف";
            var actorFilter = includeIdentity && acc.UserId.HasValue
                ? $"&employeeUserId={acc.UserId.Value}" : "";
            var period = $"from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}";
            var storeFilter = storeId.HasValue ? $"&storeId={storeId.Value}" : "";
            return new EmployeeActivityRowDto(
                acc.UserId?.ToString("D") ?? "unassigned",
                includeIdentity ? acc.UserId : null, employee?.Id,
                display, user?.Username, employee?.NameAr, employee?.EmployeeCode,
                link, LinkLabelAr(link),
                user?.Status.ToString(), employee?.Status.ToString(), acc.Last,
                acc.SalesInvoices, acc.SalesLines, Fmt(acc.Gross), Fmt(acc.Discount),
                Fmt(acc.ProductNet), Fmt(acc.Service), Fmt(acc.InvoiceTotal),
                acc.Returns, acc.ReturnLines, Fmt(acc.ReturnsCommercial), acc.ReturnsUnknown,
                includeFinancial ? Fmt(acc.ReturnRefund) : null,
                acc.ReturnsOthers, acc.ReturnsNoInvoice,
                acc.DiscountInvoices, acc.OverrideLines, Fmt(acc.OverrideDelta),
                acc.MaxDiscountPercent.HasValue ? Fmt(acc.MaxDiscountPercent.Value) : null,
                user?.MaxSalesDiscountPercent.HasValue == true ? Fmt(user.MaxSalesDiscountPercent!.Value) : null,
                user?.MaxSalesDiscountAmount.HasValue == true ? Fmt(user.MaxSalesDiscountAmount!.Value) : null,
                acc.OverLimitKnown ? acc.OverLimit : null,
                acc.HeldCreated, acc.HeldStill, acc.HeldCompleted, acc.HeldCancelled,
                acc.PurchasePosted, includePurchaseMoney ? Fmt(acc.PurchaseValue) : null,
                acc.PurchaseHeldNow, includePurchaseMoney ? Fmt(acc.PurchaseHeldValue) : null,
                acc.PurchaseReturns, acc.PurchaseReturnsUnresolved,
                acc.Stocktake, acc.StocktakeShort, acc.StocktakeOver, acc.StocktakeZero,
                includeCost ? Fmt(acc.StocktakeNetValue) : null,
                includeCost ? acc.StocktakeUnknown : null,
                acc.Adjustments, acc.Losses,
                includeCost ? Fmt(acc.LossKnown) : null,
                includeCost ? acc.LossUnknown : null,
                acc.PriceChanges, acc.PriceBatches, acc.LabelsQueued,
                acc.LabelsPrinted, acc.LabelsPrintedQty,
                acc.Collections, includeFinancial ? Fmt(acc.CollectionsNet) : null,
                acc.SupplierPayments, includeFinancial ? Fmt(acc.SupplierPaymentsNet) : null,
                acc.Expenses, includeFinancial ? Fmt(acc.ExpensesNet) : null,
                acc.OtherIncome, includeFinancial ? Fmt(acc.OtherIncomeNet) : null,
                acc.SalaryDocs, includeSalary ? Fmt(acc.SalaryNet) : null,
                acc.Shifts, acc.ShiftVariances,
                includeFinancial ? Fmt(acc.ShiftVarianceNet) : null,
                includeFinancial ? Fmt(acc.ShiftShortage) : null,
                includeFinancial ? Fmt(acc.ShiftSurplus) : null,
                acc.Forgotten, acc.ClosedNoCount, acc.Merges, acc.Denied, acc.AuditExceptions,
                [
                    new R16ActionDto("sales", "فواتير البيع", $"/reports/sales-detail?{period}{storeFilter}{actorFilter}"),
                    new R16ActionDto("returns", "مرتجعات البيع", $"/reports/sales-returns?{period}{storeFilter}{actorFilter}"),
                    new R16ActionDto("discounts", "الخصومات والتجاوزات", $"/reports/discounts-overrides?{period}{storeFilter}{actorFilter}"),
                    new R16ActionDto("audit", "استثناءات التدقيق", $"/reports/audit-exceptions?{period}{actorFilter}"),
                ]);
        }

        EmployeeActivityTotalsDto Totals(IReadOnlyList<ActorAcc> list)
        {
            var t = new ActorAcc();
            foreach (var row in list) t.Add(row);
            return new EmployeeActivityTotalsDto(
                list.Count,
                includeIdentity ? list.Count(x => LinkOf(x) == "linked") : 0,
                includeIdentity ? list.Count(x => LinkOf(x) == "unlinked") : 0,
                includeIdentity ? list.Count(x => LinkOf(x) == "unassigned") : 0,
                t.SalesInvoices, t.SalesLines, Fmt(t.Gross), Fmt(t.Discount),
                Fmt(t.ProductNet), Fmt(t.Service), Fmt(t.InvoiceTotal),
                t.Returns, t.ReturnLines, Fmt(t.ReturnsCommercial), t.ReturnsUnknown,
                includeFinancial ? Fmt(t.ReturnRefund) : null,
                t.ReturnsOthers, t.ReturnsNoInvoice,
                Fmt(t.ProductNet - t.ReturnsCommercial),
                t.DiscountInvoices, t.OverrideLines, Fmt(t.OverrideDelta),
                t.OverLimitKnown ? t.OverLimit : null,
                t.HeldCreated, t.HeldStill,
                t.PurchasePosted, includePurchaseMoney ? Fmt(t.PurchaseValue) : null,
                t.PurchaseHeldNow, includePurchaseMoney ? Fmt(t.PurchaseHeldValue) : null,
                t.PurchaseReturns, t.PurchaseReturnsUnresolved,
                t.Stocktake, t.StocktakeShort, t.StocktakeOver,
                includeCost ? Fmt(t.StocktakeNetValue) : null,
                includeCost ? t.StocktakeUnknown : null,
                t.Adjustments, t.Losses,
                includeCost ? Fmt(t.LossKnown) : null,
                includeCost ? t.LossUnknown : null,
                t.PriceChanges, t.LabelsQueued, t.LabelsPrinted,
                t.Collections, includeFinancial ? Fmt(t.CollectionsNet) : null,
                t.SupplierPayments, includeFinancial ? Fmt(t.SupplierPaymentsNet) : null,
                t.Expenses, includeFinancial ? Fmt(t.ExpensesNet) : null,
                t.SalaryDocs, includeSalary ? Fmt(t.SalaryNet) : null,
                t.Shifts, t.ShiftVariances,
                includeFinancial ? Fmt(t.ShiftVarianceNet) : null,
                t.Forgotten, t.ClosedNoCount, t.Merges, t.Denied, t.AuditExceptions,
                undatedCash, otherCurrencyCash);
        }

        var storeName = storeId.HasValue
            ? await db.StoreLocations.AsNoTracking().Where(x => x.Id == storeId.Value)
                .Select(x => x.NameAr).SingleOrDefaultAsync(ct) : null;
        var basis = "البيع المرحّل بتاريخ الترحيل، والمرتجع بتاريخ إنشائه، والشراء المرحّل بتاريخ فاتورة المورد، "
            + "والمعلّق منفصل عن المرحّل، والنقدية بتاريخ العمل وبالجنيه فقط، والجرد/الفقد بالتكلفة الموثقة والمجهول معلن. "
            + "حد الخصم هو الحد الحالي للحساب لا حد وقت البيع. الربط بالموظف من ربط الحساب فقط، وغير المربوط وغير المسجل ظاهرين ولا يُستنتجوا."
            + (storeId.HasValue ? " مع فلتر مخزن لا تُحسب تغييرات السعر/الملصقات/الدمج/التدقيق لأنها بلا مخزن." : "");
        var response = new EmployeeActivityResponse(
            from, to, pharmacyCalendar.TimeZoneId, today,
            basis + (storeName is null ? "" : $" المخزن: {storeName}."),
            pageRows.Select(ToRow).ToArray(), request.Page, request.PageSize, totalCount,
            Totals(sorted), Totals(pageRows),
            includeIdentity, includeCost, includeFinancial, includeSalary, clock.UtcNow);
        if (snapshot is not null) await snapshot.CommitAsync(ct);
        return response;
    }

    private static IOrderedEnumerable<ActorAcc> Order(
        List<ActorAcc> rows, Func<ActorAcc, decimal> key, bool descending) =>
        descending ? rows.OrderByDescending(key) : rows.OrderBy(key);

    /// <summary>Known signed cost per stock movement from verified cost
    /// events only; unknown stays unknown, never zero.</summary>
    private async Task<Dictionary<Guid, (decimal SignedKnown, bool Unknown, int Events)>>
        KnownCostByMovementAsync(Guid[] movementIds, CancellationToken ct)
    {
        if (movementIds.Length == 0) return [];
        var costs = await db.InventoryCostMovements.AsNoTracking()
            .Where(x => x.StockMovementId != null && movementIds.Contains(x.StockMovementId.Value))
            .Select(x => new { x.StockMovementId, x.Status, x.Amount })
            .ToListAsync(ct);
        return costs.GroupBy(x => x.StockMovementId!.Value).ToDictionary(g => g.Key, g => (
            g.Where(x => x.Status is InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero)
                .Sum(x => x.Amount ?? 0m),
            g.Any(x => x.Status is not (InventoryCostStatus.Verified or InventoryCostStatus.VerifiedZero)),
            g.Count()));
    }

    /// <summary>R9 cumulative commercial allocation for return lines.</summary>
    private async Task<Dictionary<Guid, decimal?>> ReturnCommercialAsync(
        Guid[] periodReturnLineIds, CancellationToken ct)
    {
        var result = new Dictionary<Guid, decimal?>();
        if (periodReturnLineIds.Length == 0) return result;
        var periodLines = await db.SaleReturnLines.AsNoTracking()
            .Where(x => periodReturnLineIds.Contains(x.Id))
            .Select(x => new { x.Id, x.OriginalSaleLineId }).ToListAsync(ct);
        var originalIds = periodLines.Where(x => x.OriginalSaleLineId.HasValue)
            .Select(x => x.OriginalSaleLineId!.Value).Distinct().ToArray();
        foreach (var line in periodLines.Where(x => x.OriginalSaleLineId is null))
            result[line.Id] = null;
        if (originalIds.Length == 0) return result;
        var originals = await db.SaleLines.AsNoTracking()
            .Where(x => originalIds.Contains(x.Id))
            .Select(x => new { x.Id, x.LineTotal, x.ExactQuantityNumerator, x.ExactQuantityDenominator })
            .ToDictionaryAsync(x => x.Id, ct);
        var allReturns = await (from line in db.SaleReturnLines.AsNoTracking()
                                join doc in db.SaleReturns.AsNoTracking()
                                    on line.SaleReturnId equals doc.Id
                                where line.OriginalSaleLineId != null
                                    && originalIds.Contains(line.OriginalSaleLineId.Value)
                                    && doc.Status == SaleReturnStatus.Posted
                                orderby doc.CreatedAtUtc, doc.DocumentNumber, line.Id
                                select new
                                {
                                    line.Id, line.OriginalSaleLineId,
                                    line.ExactQuantityNumerator, line.ExactQuantityDenominator,
                                }).Take(50_001).ToListAsync(ct);
        R16Bounded(allReturns.Count, "سطور مرتجعات البيع التراكمية");
        var wanted = periodReturnLineIds.ToHashSet();
        foreach (var group in allReturns.GroupBy(x => x.OriginalSaleLineId!.Value))
        {
            if (!originals.TryGetValue(group.Key, out var original)) continue;
            var originalQty = ExactQty(original.ExactQuantityNumerator, original.ExactQuantityDenominator, null);
            if (originalQty is null || originalQty.Value.IsZero) continue;
            var cumulativeQty = ExactRational.Zero; var previousValue = 0m;
            foreach (var line in group)
            {
                var qty = ExactQty(line.ExactQuantityNumerator, line.ExactQuantityDenominator, null)
                    ?? ExactRational.Zero;
                cumulativeQty = cumulativeQty.Add(qty);
                var ratio = cumulativeQty.Divide(originalQty.Value);
                var cumulativeValue = ratio.TryToDecimal(out var r)
                    ? Math.Round(original.LineTotal * r, 4) : previousValue;
                if (wanted.Contains(line.Id)) result[line.Id] = cumulativeValue - previousValue;
                previousValue = cumulativeValue;
            }
        }
        foreach (var id in periodReturnLineIds) result.TryAdd(id, null);
        return result;
    }
}
