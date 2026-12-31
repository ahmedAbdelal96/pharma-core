using System.Globalization;
using PharmaCore.Api.Common.Exceptions;
using PharmaCore.Api.Modules.Reports.DTOs;
using PharmaCore.Api.Modules.SuppliersPurchases.Interfaces;

namespace PharmaCore.Api.Modules.Reports.Services;

/// <summary>R11 suppliers/purchases. Screen, print, CSV, XLSX and PDF consume
/// these same DTO rows; balance/limit, cost, supplier identity, contact,
/// account and employee sides are masked (null, never zero) without their
/// permission in rows, totals and exports alike.</summary>
public sealed partial class ReportsService
{
    private static bool CanSupplierBalance(ISet<string> permissions) =>
        permissions.Contains("purchases.financial.view");
    private static bool CanSupplierContact(ISet<string> permissions) =>
        permissions.Contains("purchases.financial.view");
    private static bool CanPurchaseCost(ISet<string> permissions) =>
        permissions.Contains("reports.cost.view") || permissions.Contains("purchases.financial.view");
    private static bool CanSupplierIdentity(ISet<string> permissions) =>
        permissions.Contains("suppliers.view");
    private static bool CanSupplierAccount(ISet<string> permissions) =>
        permissions.Contains("reports.financial.view") && permissions.Contains("cash.summary.view");

    private static string SupplierDirectionLabelAr(string direction) => direction switch
    {
        "dueTo" => "علينا للمورد",
        "dueFrom" => "لنا عند المورد",
        _ => "خالص",
    };

    private static string SupplierLimitLabelAr(string state) => state switch
    {
        "open" => "بدون حد (مفتوح)",
        "over" => "عدّى الحد",
        "near" => "قرب من الحد (80% أو أكتر)",
        _ => "داخل الحد",
    };

    private static string SupplierLifecycleLabelAr(string lifecycle) => lifecycle switch
    {
        "Active" => "نشط",
        "Inactive" => "غير نشط",
        "Blocked" => "محظور",
        _ => lifecycle,
    };

    private static string PurchaseStatusLabelAr(string status) => status switch
    {
        "Posted" => "مرحلة",
        "Held" => "معلقة",
        "PostingFailed" => "فشل ترحيلها",
        "Draft" => "مسودة",
        "Review" => "قيد المراجعة",
        "Approved" => "معتمدة",
        "Receiving" => "قيد الاستلام",
        "Rejected" => "مرفوضة",
        "Cancelled" => "ملغية",
        _ => status,
    };

    private static string PaymentModeLabelAr(string? mode) => mode switch
    {
        "Cash" => "كاش",
        "Partial" => "جزئي",
        "Credit" => "آجل",
        null or "" => "غير مسجلة",
        _ => mode,
    };

    private static string OrderStatusLabelAr(string status) => status switch
    {
        "Draft" => "مسودة",
        "Open" => "مفتوحة",
        "PartiallyReceived" => "استلمت جزئيًا",
        "Completed" => "اكتملت",
        "Cancelled" => "ملغية",
        "ClosedShort" => "اتقفلت ناقصة",
        _ => status,
    };

    private static string ReturnFinancialLabelAr(string status) => status switch
    {
        "SupplierCreditPosted" => "الرصيد الدائن اترحل للمورد",
        "FinancialReviewRequired" => "محتاج مراجعة مالية",
        "FinancialPostingPending" => "الترحيل المالي لسه ما اكتملش",
        _ => status,
    };

    private static string? Money6(decimal? value, bool include) =>
        include && value.HasValue ? value.Value.ToString("0.######", CultureInfo.InvariantCulture) : null;

    private static R11UnitQuantityDto[] Quantities(IReadOnlyList<R11UnitQuantity> rows)
        => rows.Select(x => new R11UnitQuantityDto(x.UnitId, x.UnitNameAr, x.QuantityText)).ToArray();

    private void GuardSupplierBalanceFilters(ISet<string> permissions, string? direction, string? limitState, string? sortBy)
    {
        if (CanSupplierBalance(permissions)) return;
        var balanceSort = sortBy?.ToLowerInvariant() is "balance" or "dueto" or "duefrom"
            or "utilization" or "oldestage" or "periodpayments" or "credit";
        if (!string.IsNullOrWhiteSpace(direction) && direction != "all"
            || !string.IsNullOrWhiteSpace(limitState) && limitState != "all" || balanceSort)
            throw new ApplicationBlockedException(
                "فلتر أو ترتيب رصيد وحد المورد يحتاج صلاحية البيانات المالية للمشتريات.",
                ["REPORT_PERMISSION_REQUIRED"]);
    }

    private void GuardSupplierIdentityFilter(ISet<string> permissions, Guid? supplierId)
    {
        if (supplierId.HasValue && !CanSupplierIdentity(permissions))
            throw new ApplicationBlockedException(
                "فلتر المورد يحتاج صلاحية عرض الموردين.", ["REPORT_PERMISSION_REQUIRED"]);
    }

    private void GuardCostSort(ISet<string> permissions, string? sortBy, params string[] costSorts)
    {
        if (!CanPurchaseCost(permissions) && sortBy is not null
            && costSorts.Contains(sortBy.Trim().ToLowerInvariant()))
            throw new ApplicationBlockedException(
                "ترتيب التكلفة والسعر يحتاج صلاحية عرض التكلفة.", ["REPORT_PERMISSION_REQUIRED"]);
    }

    // ---------- Suppliers report ----------

    public async Task<SuppliersReportResponse> SuppliersReportAsync(
        SuppliersReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        GuardSupplierBalanceFilters(permissions, request.Direction, request.LimitState, request.SortBy);
        if (request.SortBy?.ToLowerInvariant() == "periodpurchases" && !CanPurchaseCost(permissions))
            throw new ApplicationBlockedException(
                "ترتيب قيمة المشتريات يحتاج صلاحية عرض التكلفة.", ["REPORT_PERMISSION_REQUIRED"]);
        var (from, to) = R9Period(request.From, request.To);
        var result = await R11Reader.ReadSuppliersReportAsync(new SuppliersReportQuery(
            from, to, NormalizeSearch(request.Search), request.Status, request.Direction,
            request.LimitState, request.SortBy, request.SortDirection,
            request.Page, request.PageSize), ct);
        var contact = CanSupplierContact(permissions);
        var balance = CanSupplierBalance(permissions);
        var cost = CanPurchaseCost(permissions);
        var t = result.Totals;
        return new(from, to, pharmacyCalendar.TimeZoneId, to,
            result.Items.Select(row => new SupplierReportRowDto(
                row.Id, row.Code, row.NameAr, row.NameEn, row.Lifecycle,
                SupplierLifecycleLabelAr(row.Lifecycle),
                contact ? row.Phone : null, contact ? row.Mobile : null,
                contact ? row.Telephone : null, contact ? row.Address : null, row.CreatedAtUtc,
                Money(row.SignedBalance, balance), Money(row.DueToSupplier, balance),
                Money(row.DueFromSupplier, balance),
                balance ? row.Direction : null,
                balance ? SupplierDirectionLabelAr(row.Direction) : null,
                Money(row.MaxPayableLimit, balance), balance ? row.LimitState : null,
                balance ? SupplierLimitLabelAr(row.LimitState) : null,
                Money(row.UtilizationPercent, balance),
                balance ? row.OldestBalanceAgeDays : null, balance ? row.OldestBalanceDate : null,
                row.LastPurchaseAtUtc, balance ? row.LastPaymentAtUtc : null,
                balance ? row.LastRefundAtUtc : null, row.LastReturnAtUtc, row.LastActivityAtUtc,
                row.PeriodInvoiceCount, Money(row.PeriodPurchasesValue, cost),
                Money(row.PeriodPaidOnInvoices, balance),
                row.PeriodReceiptCount, Money(row.PeriodReceivedValueKnown, cost),
                row.PeriodReceivedUnknownLines,
                Money(row.PeriodPaymentsGross, balance), Money(row.PeriodPaymentReversals, balance),
                Money(row.PeriodPaymentsNet, balance), Money(row.PeriodRefunds, balance),
                row.PeriodReturnCount, Money(row.PeriodReturnCredit, balance),
                row.PeriodUnresolvedReturns, Quantities(row.PeriodBonusQuantities),
                Money(row.PeriodBonusValueKnown, cost), row.PeriodBonusUnknownLines)).ToArray(),
            result.Page, result.PageSize, result.TotalCount,
            new(t.SupplierCount, t.ActiveCount, t.InactiveCount, t.BlockedCount,
                balance ? t.DueToCount : null, balance ? t.DueFromCount : null,
                balance ? t.SettledCount : null,
                Money(t.DueToTotal, balance), Money(t.DueFromTotal, balance), Money(t.NetTotal, balance),
                balance ? t.OverLimitCount : null, balance ? t.NearLimitCount : null,
                balance ? t.OpenLimitCount : null, balance ? t.WithLimitCount : null,
                t.PeriodInvoiceCount, Money(t.PeriodPurchasesValue, cost),
                Money(t.PeriodPaidOnInvoices, balance),
                t.PeriodReceiptCount, Money(t.PeriodReceivedValueKnown, cost),
                t.PeriodReceivedUnknownLines,
                Money(t.PeriodPaymentsGross, balance), Money(t.PeriodPaymentReversals, balance),
                Money(t.PeriodPaymentsNet, balance), Money(t.PeriodRefunds, balance),
                t.PeriodReturnCount, Money(t.PeriodReturnCredit, balance),
                t.PeriodUnresolvedReturns, Quantities(t.PeriodBonusQuantities),
                Money(t.PeriodBonusValueKnown, cost), t.PeriodBonusUnknownLines,
                t.UndatedPaymentCount, Money(t.UndatedPaymentsNet, balance)),
            balance ? result.TopCreditors.Select(x => new SupplierTopEntryDto(x.Id, x.NameAr, x.Code, Fmt(x.Amount))).ToArray() : null,
            cost ? result.TopSuppliers.Select(x => new SupplierTopEntryDto(x.Id, x.NameAr, x.Code, Fmt(x.Amount))).ToArray() : null,
            contact, balance, cost, clock.UtcNow);
    }

    // ---------- Statement ----------

    public async Task<SupplierStatementResponse> SupplierStatementAsync(
        SupplierStatementRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        if (request.SortBy?.ToLowerInvariant() is "effect" or "runningbalance"
            && !CanSupplierBalance(permissions))
            throw new ApplicationBlockedException(
                "ترتيب أثر الحركة أو الرصيد الجاري يحتاج صلاحية البيانات المالية للمشتريات.",
                ["REPORT_PERMISSION_REQUIRED"]);
        var (from, to) = R9Period(request.From, request.To);
        var result = await R11Reader.ReadSupplierStatementAsync(new SupplierStatementQuery(
            request.SupplierId, from, to, request.Kind, NormalizeSearch(request.Search),
            request.SortBy, request.SortDirection, request.Page, request.PageSize), ct);
        var contact = CanSupplierContact(permissions);
        var balance = CanSupplierBalance(permissions);
        var account = CanSupplierAccount(permissions);
        var employee = CanEmployee(permissions);
        return new(from, to, pharmacyCalendar.TimeZoneId,
            result.SupplierId, result.SupplierCode, result.SupplierNameAr,
            SupplierLifecycleLabelAr(result.Lifecycle),
            contact ? result.Phone : null, contact ? result.Mobile : null,
            Money(result.MaxPayableLimit, balance),
            balance ? SupplierLimitLabelAr(result.LimitState) : null,
            Money(result.OpeningBalance, balance), Money(result.PeriodEffect, balance),
            Money(result.ClosingBalance, balance),
            balance ? SupplierDirectionLabelAr(result.ClosingBalance > 0m ? "dueTo"
                : result.ClosingBalance < 0m ? "dueFrom" : "settled") : null,
            Money(result.PeriodIncrease, balance), Money(result.PeriodDecrease, balance),
            result.PeriodEventCount,
            result.Items.Select(row =>
            {
                var isCashMovement = row.Kind is "payment" or "refund" or "reversal";
                return new SupplierStatementRowDto(
                    row.Id, row.Kind, row.LabelAr, row.OccurredAtUtc, row.BusinessDate, row.IsUndated,
                    row.DocumentId, row.DocumentNumber,
                    Money(row.DocumentTotal, balance), Money(row.Effect, balance),
                    Money(row.RunningBalance, balance),
                    balance ? SupplierDirectionLabelAr(row.RunningBalance > 0m ? "dueTo"
                        : row.RunningBalance < 0m ? "dueFrom" : "settled") : null,
                    isCashMovement && !account ? null : row.Method,
                    isCashMovement
                        ? account ? PaymentMethodLabelAr(row.Method) : null
                        : row.Method is null ? null : PaymentModeLabelAr(row.Method),
                    account ? row.AccountName : null,
                    employee ? row.EmployeeUserId : null, employee ? row.EmployeeName : null,
                    balance ? row.DetailAr : null);
            }).ToArray(),
            result.Page, result.PageSize, result.TotalCount,
            contact, balance, account, employee, clock.UtcNow);
    }

    // ---------- Aging ----------

    public async Task<SupplierAgingResponse> SupplierAgingAsync(
        SupplierAgingRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        GuardSupplierBalanceFilters(permissions, request.Direction, null, request.SortBy);
        var asOf = request.AsOf ?? pharmacyCalendar.GetBusinessDate(clock.UtcNow);
        var result = await R11Reader.ReadSupplierAgingAsync(new SupplierAgingQuery(
            asOf, NormalizeSearch(request.Search), request.Status, request.Direction,
            request.SortBy, request.SortDirection, request.Page, request.PageSize), ct);
        var balance = CanSupplierBalance(permissions);
        return new(asOf, pharmacyCalendar.TimeZoneId,
            result.Buckets.Select(bucket => new SupplierAgingBucketDto(
                bucket.Key, bucket.LabelAr, Money(bucket.DueToAmount, balance),
                balance ? bucket.DueToSupplierCount : null,
                Money(bucket.DueFromAmount, balance),
                balance ? bucket.DueFromSupplierCount : null)).ToArray(),
            Money(result.DueToTotal, balance), balance ? result.DueToSupplierCount : null,
            Money(result.DueFromTotal, balance), balance ? result.DueFromSupplierCount : null,
            Money(result.NetTotal, balance),
            result.Items.Select(row => new SupplierAgingRowDto(
                row.Id, row.Code, row.NameAr, SupplierLifecycleLabelAr(row.Lifecycle),
                balance ? row.Direction : null,
                balance ? SupplierDirectionLabelAr(row.Direction) : null,
                Money(row.SignedBalance, balance), Money(row.DueToSupplier, balance),
                Money(row.DueFromSupplier, balance),
                row.DueToBuckets.Select(x => Money(x, balance)).ToArray(),
                row.DueFromBuckets.Select(x => Money(x, balance)).ToArray(),
                balance ? row.OldestBalanceAgeDays : null,
                balance ? row.OldestBalanceDate : null)).ToArray(),
            result.Page, result.PageSize, result.TotalCount, balance, clock.UtcNow);
    }

    // ---------- Purchases analysis ----------

    public async Task<PurchasesAnalysisResponse> PurchasesAnalysisAsync(
        PurchasesAnalysisRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        GuardSupplierIdentityFilter(permissions, request.SupplierId);
        if (request.EmployeeUserId.HasValue && !CanEmployee(permissions))
            throw new ApplicationBlockedException(
                "فلتر الموظف يحتاج صلاحية عرض الموظفين.", ["REPORT_PERMISSION_REQUIRED"]);
        GuardCostSort(permissions, request.SortBy, "value", "receivedvalue");
        if (request.SortBy?.ToLowerInvariant() == "paid" && !CanSupplierBalance(permissions))
            throw new ApplicationBlockedException(
                "ترتيب المدفوع يحتاج صلاحية البيانات المالية للمشتريات.", ["REPORT_PERMISSION_REQUIRED"]);
        var (from, to) = R9Period(request.From, request.To);
        var result = await R11Reader.ReadPurchasesAnalysisAsync(new PurchasesAnalysisQuery(
            from, to, request.SupplierId, request.ProductId, request.EmployeeUserId,
            request.StoreId, request.Status, request.PaymentMode, request.GroupBy,
            NormalizeSearch(request.Search), request.SortBy, request.SortDirection,
            request.Page, request.PageSize), ct);
        var supplier = CanSupplierIdentity(permissions);
        var employee = CanEmployee(permissions);
        var cost = CanPurchaseCost(permissions);
        var balance = CanSupplierBalance(permissions);
        var t = result.Totals;
        string GroupLabel(PurchaseAnalysisRow row) =>
            result.GroupBy == "supplier" && !supplier ? "محجوب بالصلاحية"
            : result.GroupBy == "employee" && !employee ? "محجوب بالصلاحية"
            : result.GroupBy == "status" ? PurchaseStatusLabelAr(row.LabelAr)
            : result.GroupBy == "payment" ? PaymentModeLabelAr(row.LabelAr)
            : row.LabelAr;
        return new(from, to, pharmacyCalendar.TimeZoneId, result.GroupBy, result.ValueLabelAr,
            result.Items.Select(row => new PurchaseAnalysisRowDto(
                row.Key, row.PurchaseId, GroupLabel(row), row.InvoiceNumber,
                row.SupplierInvoiceNumber,
                supplier ? row.SupplierId : null,
                row.SupplierId is null ? null : supplier ? row.SupplierNameAr : "محجوب بالصلاحية",
                supplier ? row.SupplierCode : null,
                row.StoreId, row.StoreNameAr,
                employee ? row.EmployeeUserId : null, employee ? row.EmployeeName : null,
                row.InvoiceDate, row.PostedAtUtc, row.Status, PurchaseStatusLabelAr(row.Status),
                row.PaymentMode, row.PaymentMode is null ? null : PaymentModeLabelAr(row.PaymentMode),
                row.InvoiceCount, row.LineCount,
                Money(row.ListValueKnown, cost), row.ListUnknownLines,
                Money(row.LineDiscountKnown, cost),
                Money(row.DocumentDiscount, cost), Money(row.Charges, cost),
                Money(row.Value, cost), Money(row.PaidAmount, balance),
                Money(row.PayableRemaining, balance), row.ReceiptCount,
                Money(row.ReceivedValueKnown, cost), row.ReceivedUnknownLines,
                Quantities(row.ReceivedQuantities), Quantities(row.BonusQuantities),
                Money(row.BonusValueKnown, cost), row.BonusUnknownLines, row.AgeDays)).ToArray(),
            result.Page, result.PageSize, result.TotalCount,
            new(t.InvoiceCount, t.LineCount, Money(t.ListValueKnown, cost), t.ListUnknownLines,
                Money(t.LineDiscountKnown, cost), Money(t.DiscountPercentKnown, cost),
                Money(t.DocumentDiscount, cost), Money(t.Charges, cost), Money(t.Value, cost),
                Money(t.PaidAmount, balance), Money(t.PayableRemaining, balance),
                t.ReceiptCount, Money(t.ReceivedValueKnown, cost), t.ReceivedUnknownLines,
                Quantities(t.ReceivedQuantities), Quantities(t.BonusQuantities),
                Money(t.BonusValueKnown, cost), t.BonusUnknownLines,
                t.CashCount, Money(t.CashValue, cost), t.CreditCount, Money(t.CreditValue, cost),
                t.PartialCount, Money(t.PartialValue, cost)),
            new(result.Held.HeldCount, Money(result.Held.HeldValue, cost),
                result.Held.OldestHeldAgeDays, result.Held.PostingFailedCount,
                result.Held.OldestFailedAgeDays),
            supplier, employee, cost, balance, clock.UtcNow);
    }

    // ---------- Purchase orders ----------

    public async Task<PurchaseOrdersReportResponse> PurchaseOrdersReportAsync(
        PurchaseOrdersReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        GuardSupplierIdentityFilter(permissions, request.SupplierId);
        GuardCostSort(permissions, request.SortBy, "expectedvalue", "fulfillment");
        var (from, to) = R9Period(request.From, request.To);
        var result = await R11Reader.ReadPurchaseOrdersReportAsync(new PurchaseOrdersReportQuery(
            from, to, request.SupplierId, request.StoreId, request.Status,
            NormalizeSearch(request.Search), request.SortBy, request.SortDirection,
            request.Page, request.PageSize), ct);
        var supplier = CanSupplierIdentity(permissions);
        var cost = CanPurchaseCost(permissions);
        var t = result.Totals;
        return new(from, to, pharmacyCalendar.TimeZoneId,
            result.Items.Select(row => new PurchaseOrderReportRowDto(
                row.Id, row.OrderNumber, supplier ? row.SupplierId : null,
                supplier ? row.SupplierNameAr : "محجوب بالصلاحية",
                supplier ? row.SupplierCode : null,
                row.StoreId, row.StoreNameAr, row.Status, OrderStatusLabelAr(row.Status),
                row.CreatedAtUtc, row.SentAtUtc, row.ClosedAtUtc, row.AgeDays,
                row.LineCount, row.CompletedLineCount,
                Money(row.ExpectedValueKnown, cost), row.ExpectedUnknownLines,
                Money(row.ReceivedExpectedValueKnown, cost),
                Money(row.RemainingExpectedValueKnown, cost),
                Money(row.FulfillmentPercent, cost), row.CloseReason,
                row.Lines.Select(line => new PurchaseOrderReportLineDto(
                    line.Id, line.LineNumber, line.ProductId, line.ProductNameAr,
                    line.UnitId, line.UnitNameAr, line.OrderedText, line.ReservedText,
                    line.ReceivedText, line.RemainingText,
                    Money6(line.ExpectedPublicPrice, cost),
                    Money(line.ExpectedDiscountPercent, cost),
                    Money(line.ExpectedValue, cost), Money(line.ReceivedExpectedValue, cost),
                    Money(line.RemainingExpectedValue, cost),
                    line.SupplierProductCode)).ToArray())).ToArray(),
            result.Page, result.PageSize, result.TotalCount,
            new(t.OrderCount, t.DraftCount, t.OpenCount, t.PartialCount,
                t.CompletedCount, t.CancelledCount, t.ClosedShortCount,
                Money(t.ExpectedValueKnown, cost), t.ExpectedUnknownLines,
                Money(t.ReceivedExpectedValueKnown, cost),
                Money(t.RemainingExpectedValueKnown, cost),
                Money(t.FulfillmentPercent, cost)),
            result.BySupplier.Select(row => new PurchaseOrderSupplierFulfillmentDto(
                supplier ? row.SupplierId : null,
                supplier ? row.SupplierNameAr : "محجوب بالصلاحية",
                supplier ? row.SupplierCode : null, row.OrderCount,
                Money(row.ExpectedValueKnown, cost),
                Money(row.ReceivedExpectedValueKnown, cost),
                Money(row.FulfillmentPercent, cost))).ToArray(),
            supplier, cost, clock.UtcNow);
    }

    // ---------- Purchase returns ----------

    public async Task<PurchaseReturnsReportResponse> PurchaseReturnsReportAsync(
        PurchaseReturnsReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        GuardSupplierIdentityFilter(permissions, request.SupplierId);
        GuardCostSort(permissions, request.SortBy, "costrelieved");
        if (request.SortBy?.ToLowerInvariant() == "credit" && !CanSupplierBalance(permissions))
            throw new ApplicationBlockedException(
                "ترتيب الرصيد الدائن يحتاج صلاحية البيانات المالية للمشتريات.",
                ["REPORT_PERMISSION_REQUIRED"]);
        var (from, to) = R9Period(request.From, request.To);
        var result = await R11Reader.ReadPurchaseReturnsReportAsync(new PurchaseReturnsReportQuery(
            from, to, request.SupplierId, request.ProductId, request.StoreId,
            request.Status, request.FinancialState, NormalizeSearch(request.Search),
            request.SortBy, request.SortDirection, request.Page, request.PageSize), ct);
        var supplier = CanSupplierIdentity(permissions);
        var employee = CanEmployee(permissions);
        var cost = CanPurchaseCost(permissions);
        var balance = CanSupplierBalance(permissions);
        var t = result.Totals;
        return new(from, to, pharmacyCalendar.TimeZoneId,
            result.Items.Select(row => new PurchaseReturnReportRowDto(
                row.Id, row.PurchaseId, row.InvoiceNumber, supplier ? row.SupplierId : null,
                supplier ? row.SupplierNameAr : "محجوب بالصلاحية",
                supplier ? row.SupplierCode : null,
                row.StoreId, row.StoreNameAr, row.Status, PurchaseStatusLabelAr(row.Status),
                row.FinancialStatus, ReturnFinancialLabelAr(row.FinancialStatus),
                row.FinancialUnresolved, row.Reason, row.CreatedAtUtc, row.PostedAtUtc,
                employee ? row.EmployeeUserId : null, employee ? row.EmployeeName : null,
                Quantities(row.Quantities), Money(row.CostRelievedKnown, cost),
                row.CostUnknownLines, Money(row.SupplierCredit, balance),
                Money(row.AttributedCashRefund, balance),
                row.Lines.Select(line => new PurchaseReturnReportLineDto(
                    line.Id, line.ProductId, line.ProductNameAr, line.UnitId, line.UnitNameAr,
                    line.QuantityText, Money6(line.OriginalPublicPrice, cost),
                    Money(line.OriginalDiscountPercent, cost),
                    Money6(line.OriginalUnitCost, cost), line.OriginalBonusQuantityText,
                    Money(line.CostRelievedKnown, cost), line.CostUnknown)).ToArray())).ToArray(),
            result.Page, result.PageSize, result.TotalCount,
            new(t.ReturnCount, t.PostedCount, t.UnresolvedCount, Quantities(t.Quantities),
                Money(t.CostRelievedKnown, cost), t.CostUnknownLines,
                Money(t.SupplierCredit, balance), Money(t.AttributedCashRefund, balance)),
            supplier, employee, cost, balance, clock.UtcNow);
    }

    // ---------- Price comparison ----------

    public async Task<PriceComparisonResponse> PriceComparisonAsync(
        PriceComparisonRequest request, ISet<string> permissions, CancellationToken ct)
    {
        R9PageSize(request.PageSize);
        GuardSupplierIdentityFilter(permissions, request.SupplierId);
        GuardCostSort(permissions, request.SortBy, "effectivecost", "discountpercent", "publicprice");
        var (from, to) = R9Period(request.From, request.To);
        var result = await R11Reader.ReadPriceComparisonAsync(new PriceComparisonQuery(
            from, to, request.SupplierId, request.ProductId, request.UnitId,
            NormalizeSearch(request.Search), request.SortBy, request.SortDirection,
            request.Page, request.PageSize), ct);
        var supplier = CanSupplierIdentity(permissions);
        var cost = CanPurchaseCost(permissions);
        return new(from, to, pharmacyCalendar.TimeZoneId,
            result.Items.Select(row => new PriceComparisonRowDto(
                row.PurchaseLineId, row.PurchaseId, row.InvoiceNumber, row.InvoiceDate,
                row.PostedAtUtc, supplier ? row.SupplierId : null,
                supplier ? row.SupplierNameAr : "محجوب بالصلاحية",
                supplier ? row.SupplierCode : null,
                row.ProductId, row.ProductNameAr, row.UnitId, row.UnitNameAr,
                row.PackagingDefinitionId, row.PackagingVersionNumber,
                row.QuantityText, row.BonusQuantityText,
                Money6(row.PublicPrice, cost), Money(row.DiscountPercent, cost),
                Money6(row.DiscountAmountPerUnit, cost), Money6(row.NetUnitCost, cost),
                Money6(row.EffectiveUnitCost, cost), Money(row.BonusPercent, cost),
                row.IsLastForGroup, row.IsBestForGroup,
                Money6(row.SupplierLastPublicPrice, cost),
                Money(row.SupplierLastDiscountPercent, cost),
                Money6(row.SupplierLastBuyPrice, cost),
                row.SupplierLastTermsAtUtc)).ToArray(),
            result.Page, result.PageSize, result.TotalCount,
            result.Groups.Select(group => new PriceComparisonGroupDto(
                group.ProductId, group.ProductNameAr, group.UnitId, group.UnitNameAr,
                group.PackagingDefinitionId, group.PackagingVersionNumber,
                group.LineCount, group.SupplierCount,
                Money6(group.LastEffectiveUnitCost, cost), group.LastInvoiceDate,
                supplier ? group.LastSupplierNameAr : null,
                Money6(group.BestEffectiveUnitCost, cost),
                supplier ? group.BestSupplierNameAr : null, group.BestInvoiceDate)).ToArray(),
            result.GroupCount, result.UnknownPriceLines, result.UnknownDiscountLines,
            supplier, cost, clock.UtcNow);
    }

    // ---------- Options ----------

    public async Task<IReadOnlyList<ReportSupplierOptionDto>> SupplierOptionsAsync(
        string? search, Guid? selectedId, int limit, CancellationToken ct)
        => (await R11Reader.ReadSupplierOptionsAsync(NormalizeSearch(search), selectedId, limit, ct))
            .Select(x => new ReportSupplierOptionDto(x.Id, x.Code, x.NameAr, x.Lifecycle)).ToArray();

    public async Task<IReadOnlyList<ReportProductOptionDto>> ProductOptionsAsync(
        string? search, Guid? selectedId, int limit, CancellationToken ct)
        => (await R11Reader.ReadProductOptionsAsync(NormalizeSearch(search), selectedId, limit, ct))
            .Select(x => new ReportProductOptionDto(x.Id, x.NameAr, x.NameEn)).ToArray();

    public async Task<IReadOnlyList<ReportUnitOptionDto>> UnitOptionsAsync(
        string? search, Guid? selectedId, int limit, CancellationToken ct)
        => (await R11Reader.ReadUnitOptionsAsync(NormalizeSearch(search), selectedId, limit, ct))
            .Select(x => new ReportUnitOptionDto(x.Id, x.NameAr)).ToArray();

    // ---------- Exports: same rows, full filtered result, cap rejected ----------

    private static string QtyCell(IReadOnlyList<R11UnitQuantityDto> quantities)
        => quantities.Count == 0 ? "" : string.Join(" · ",
            quantities.Select(x => $"{x.QuantityText} {x.UnitNameAr}"));

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        SuppliersExportRowsAsync(SuppliersReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        SuppliersReportResponse? first = null;
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await SuppliersReportAsync(request with { Page = page, PageSize = 1000 }, permissions, ct);
            first ??= result;
            return ((IReadOnlyList<SupplierReportRowDto>)result.Items, result.TotalCount);
        }, ct);
        var headers = new[]
        {
            "كود المورد", "المورد", "الحالة", "الهاتف", "الموبايل", "العنوان",
            "علينا للمورد", "لنا عند المورد", "الصافي بإشارة", "اتجاه الرصيد",
            "الحد الأقصى", "حالة الحد", "نسبة استخدام الحد %", "عمر أقدم رصيد بالأيام",
            "آخر شراء", "آخر دفعة", "آخر رد نقدي", "آخر مرتجع",
            "فواتير الفترة", "قيمة مشتريات الفترة بتاريخ الفاتورة", "مدفوع مسجل على فواتير الفترة",
            "استلامات الفترة", "قيمة المستلم المعروفة", "سطور استلام تكلفتها غير محسومة",
            "دفعات الفترة قبل العكس", "عكس دفعات الفترة", "دفعات الفترة صافية بعد العكس",
            "ردود نقدية في الفترة", "مرتجعات الفترة", "رصيد دائن من مرتجعات الفترة",
            "مرتجعات ماليتها غير محسومة", "بونص مستلم في الفترة بالوحدة",
            "قيمة البونص بالتكلفة الفعلية الموزعة", "سطور بونص قيمتها غير محسومة",
        };
        string[] Cells(SupplierReportRowDto row) =>
        [
            row.Code, row.NameAr, row.LifecycleLabelAr,
            Cell(row.Phone), Cell(row.Mobile), Cell(row.Address),
            Cell(row.DueToSupplierText), Cell(row.DueFromSupplierText),
            Cell(row.SignedBalanceText), Cell(row.DirectionLabelAr),
            Cell(row.MaxPayableLimitText), Cell(row.LimitStateLabelAr),
            Cell(row.UtilizationPercentText),
            row.OldestBalanceAgeDays?.ToString(CultureInfo.InvariantCulture) ?? Cell(null),
            DateCell(row.LastPurchaseAtUtc), DateCell(row.LastPaymentAtUtc),
            DateCell(row.LastRefundAtUtc), DateCell(row.LastReturnAtUtc),
            row.PeriodInvoiceCount.ToString(CultureInfo.InvariantCulture),
            Cell(row.PeriodPurchasesValueText), Cell(row.PeriodPaidOnInvoicesText),
            row.PeriodReceiptCount.ToString(CultureInfo.InvariantCulture),
            Cell(row.PeriodReceivedValueKnownText),
            row.PeriodReceivedUnknownLines.ToString(CultureInfo.InvariantCulture),
            Cell(row.PeriodPaymentsGrossText), Cell(row.PeriodPaymentReversalsText),
            Cell(row.PeriodPaymentsNetText), Cell(row.PeriodRefundsText),
            row.PeriodReturnCount.ToString(CultureInfo.InvariantCulture),
            Cell(row.PeriodReturnCreditText),
            row.PeriodUnresolvedReturns.ToString(CultureInfo.InvariantCulture),
            QtyCell(row.PeriodBonusQuantities), Cell(row.PeriodBonusValueKnownText),
            row.PeriodBonusUnknownLines.ToString(CultureInfo.InvariantCulture),
        ];
        var t = first!.Totals;
        var totals = new[]
        {
            "إجمالي النتائج المطابقة", $"{t.SupplierCount} مورد", "", "", "", "",
            Cell(t.DueToTotalText), Cell(t.DueFromTotalText), Cell(t.NetTotalText), "",
            "", "", "", "", "", "", "", "",
            t.PeriodInvoiceCount.ToString(CultureInfo.InvariantCulture),
            Cell(t.PeriodPurchasesValueText), Cell(t.PeriodPaidOnInvoicesText),
            t.PeriodReceiptCount.ToString(CultureInfo.InvariantCulture),
            Cell(t.PeriodReceivedValueKnownText),
            t.PeriodReceivedUnknownLines.ToString(CultureInfo.InvariantCulture),
            Cell(t.PeriodPaymentsGrossText), Cell(t.PeriodPaymentReversalsText),
            Cell(t.PeriodPaymentsNetText), Cell(t.PeriodRefundsText),
            t.PeriodReturnCount.ToString(CultureInfo.InvariantCulture),
            Cell(t.PeriodReturnCreditText),
            t.PeriodUnresolvedReturns.ToString(CultureInfo.InvariantCulture),
            QtyCell(t.PeriodBonusQuantities), Cell(t.PeriodBonusValueKnownText),
            t.PeriodBonusUnknownLines.ToString(CultureInfo.InvariantCulture),
        };
        return (headers, rows.Select(Cells).ToList(), totals,
            $"من {first.From:yyyy-MM-dd} إلى {first.To:yyyy-MM-dd} · الرصيد كما في نهاية {first.BalanceAsOf:yyyy-MM-dd}",
            FilterSummary(("الحالة", request.Status), ("اتجاه الرصيد", request.Direction),
                ("حالة الحد", request.LimitState), ("بحث", request.Search),
                ("الترتيب", $"{request.SortBy ?? "lastActivity"} {request.SortDirection ?? "desc"}")),
            total);
    }

    public async Task<string> ExportSuppliersReportCsvAsync(SuppliersReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await SuppliersExportRowsAsync(request, permissions, ct);
        return R9Csv("الموردون وأرصدتهم", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportSuppliersReportPdfAsync(SuppliersReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await SuppliersExportRowsAsync(request, permissions, ct);
        return R9Pdf("الموردون وأرصدتهم", period, filters, total, headers, rows, totals,
            $"علينا {totals[6]} ج.م · لنا {totals[7]} ج.م · الصافي {totals[8]} ج.م");
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        SupplierStatementExportRowsAsync(SupplierStatementRequest request, ISet<string> permissions, CancellationToken ct)
    {
        SupplierStatementResponse? first = null;
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await SupplierStatementAsync(request with { Page = page, PageSize = 1000 }, permissions, ct);
            first ??= result;
            return ((IReadOnlyList<SupplierStatementRowDto>)result.Items, result.TotalCount);
        }, ct);
        var headers = new[]
        {
            "وقت الحركة UTC", "يوم العمل", "نوع الحركة", "رقم المستند", "قيمة المستند",
            "أثر الحركة على علينا", "الرصيد الجاري بإشارة", "اتجاه الرصيد",
            "الطريقة", "الحساب", "الموظف", "التفاصيل",
        };
        string[] Cells(SupplierStatementRowDto row) =>
        [
            row.OccurredAtUtc.ToString("O", CultureInfo.InvariantCulture),
            row.IsUndated ? "بدون تاريخ عمل مثبت" : row.BusinessDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "",
            row.LabelAr, row.DocumentNumber ?? "",
            Cell(row.DocumentTotalText), Cell(row.EffectText), Cell(row.RunningBalanceText),
            Cell(row.RunningDirectionLabelAr), row.MethodLabelAr ?? "",
            Cell(row.AccountName), Cell(row.EmployeeName), Cell(row.DetailAr),
        ];
        var totals = new[]
        {
            "أول الفترة / آخر الفترة", "", $"{first!.SupplierNameAr} ({first.SupplierCode})", "", "",
            Cell(first.PeriodEffectText), Cell(first.ClosingBalanceText),
            Cell(first.ClosingDirectionLabelAr), "", "", "",
            $"رصيد أول الفترة {Cell(first.OpeningBalanceText)} · حركات الفترة {first.PeriodEventCount}",
        };
        return (headers, rows.Select(Cells).ToList(), totals,
            $"من {first.From:yyyy-MM-dd} إلى {first.To:yyyy-MM-dd}",
            FilterSummary(("المورد", first.SupplierNameAr), ("نوع الحركة", request.Kind),
                ("بحث", request.Search),
                ("الترتيب", $"{request.SortBy ?? "occurred"} {request.SortDirection ?? "desc"} · الرصيد الجاري محسوب زمنيًا تصاعديًا")),
            total);
    }

    public async Task<string> ExportSupplierStatementCsvAsync(SupplierStatementRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await SupplierStatementExportRowsAsync(request, permissions, ct);
        return R9Csv("كشف حساب مورد", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportSupplierStatementPdfAsync(SupplierStatementRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await SupplierStatementExportRowsAsync(request, permissions, ct);
        return R9Pdf("كشف حساب مورد", period, filters, total, headers, rows, totals,
            $"أثر حركات الفترة {totals[5]} · رصيد آخر الفترة {totals[6]} ج.م");
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        SupplierAgingExportRowsAsync(SupplierAgingRequest request, ISet<string> permissions, CancellationToken ct)
    {
        SupplierAgingResponse? first = null;
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await SupplierAgingAsync(request with { Page = page, PageSize = 1000 }, permissions, ct);
            first ??= result;
            return ((IReadOnlyList<SupplierAgingRowDto>)result.Items, result.TotalCount);
        }, ct);
        var bucketLabels = first!.Buckets.Select(x => x.LabelAr).ToArray();
        var headers = new[] { "كود المورد", "المورد", "اتجاه الرصيد", "علينا", "لنا عند المورد", "الصافي بإشارة", "عمر أقدم رصيد بالأيام" }
            .Concat(bucketLabels.Select(x => $"علينا {x}"))
            .Concat(bucketLabels.Select(x => $"لنا {x}")).ToArray();
        string[] Cells(SupplierAgingRowDto row) => new[]
            {
                row.Code, row.NameAr, Cell(row.DirectionLabelAr), Cell(row.DueToSupplierText),
                Cell(row.DueFromSupplierText), Cell(row.SignedBalanceText),
                row.OldestBalanceAgeDays?.ToString(CultureInfo.InvariantCulture) ?? Cell(null),
            }.Concat(row.DueToBucketsText.Select(Cell))
             .Concat(row.DueFromBucketsText.Select(Cell)).ToArray();
        var totals = new[]
            {
                "إجمالي النتائج المطابقة", "", "", Cell(first.DueToTotalText),
                Cell(first.DueFromTotalText), Cell(first.NetTotalText), "",
            }.Concat(first.Buckets.Select(x => Cell(x.DueToAmountText)))
             .Concat(first.Buckets.Select(x => Cell(x.DueFromAmountText))).ToArray();
        return (headers, rows.Select(Cells).ToList(), totals,
            $"كما في {first.AsOf:yyyy-MM-dd} · العمر من تاريخ الفاتورة/ترحيل الرصيد، مش تاريخ استحقاق",
            FilterSummary(("الحالة", request.Status), ("اتجاه الرصيد", request.Direction),
                ("بحث", request.Search),
                ("الترتيب", $"{request.SortBy ?? "oldestAge"} {request.SortDirection ?? "desc"}")),
            total);
    }

    public async Task<string> ExportSupplierAgingCsvAsync(SupplierAgingRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await SupplierAgingExportRowsAsync(request, permissions, ct);
        return R9Csv("أعمار أرصدة الموردين", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportSupplierAgingPdfAsync(SupplierAgingRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await SupplierAgingExportRowsAsync(request, permissions, ct);
        return R9Pdf("أعمار أرصدة الموردين", period, filters, total, headers, rows, totals,
            $"علينا {totals[3]} ج.م · لنا {totals[4]} ج.م · الصافي {totals[5]} ج.م");
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        PurchasesAnalysisExportRowsAsync(PurchasesAnalysisRequest request, ISet<string> permissions, CancellationToken ct)
    {
        PurchasesAnalysisResponse? first = null;
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await PurchasesAnalysisAsync(request with { Page = page, PageSize = 1000 }, permissions, ct);
            first ??= result;
            return ((IReadOnlyList<PurchaseAnalysisRowDto>)result.Items, result.TotalCount);
        }, ct);
        var headers = new[]
        {
            "البيان", "رقم الفاتورة", "فاتورة المورد", "المورد", "المخزن", "الموظف",
            "تاريخ الفاتورة", "الحالة", "طريقة الدفع", "عدد الفواتير", "عدد السطور",
            "قيمة سعر الجمهور المعروفة", "سطور سعرها غير محسوم", "خصم السطور المعروف",
            "خصم الفاتورة", "مصاريف/شحن", "القيمة", "مدفوع مسجل", "المتبقي الحالي على المستحقات",
            "استلامات", "قيمة المستلم المعروفة", "سطور استلام تكلفتها غير محسومة",
            "كمية مستلمة بالوحدة", "بونص مستلم بالوحدة",
            "قيمة البونص بالتكلفة الفعلية الموزعة", "سطور بونص قيمتها غير محسومة", "العمر بالأيام",
        };
        string[] Cells(PurchaseAnalysisRowDto row) =>
        [
            row.LabelAr, row.InvoiceNumber ?? "", row.SupplierInvoiceNumber ?? "",
            row.SupplierNameAr ?? "", row.StoreNameAr ?? "", Cell(row.EmployeeName),
            row.InvoiceDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "",
            row.StatusLabelAr, row.PaymentModeLabelAr ?? "",
            row.InvoiceCount.ToString(CultureInfo.InvariantCulture),
            row.LineCount.ToString(CultureInfo.InvariantCulture),
            Cell(row.ListValueKnownText), row.ListUnknownLines.ToString(CultureInfo.InvariantCulture),
            Cell(row.LineDiscountKnownText), Cell(row.DocumentDiscountText), Cell(row.ChargesText),
            Cell(row.ValueText), Cell(row.PaidAmountText), Cell(row.PayableRemainingText),
            row.ReceiptCount.ToString(CultureInfo.InvariantCulture),
            Cell(row.ReceivedValueKnownText),
            row.ReceivedUnknownLines.ToString(CultureInfo.InvariantCulture),
            QtyCell(row.ReceivedQuantities), QtyCell(row.BonusQuantities),
            Cell(row.BonusValueKnownText), row.BonusUnknownLines.ToString(CultureInfo.InvariantCulture),
            row.AgeDays?.ToString(CultureInfo.InvariantCulture) ?? "",
        ];
        var t = first!.Totals;
        var totals = new[]
        {
            $"إجمالي النتائج المطابقة — {first.ValueLabelAr}", "", "", "", "", "", "", "", "",
            t.InvoiceCount.ToString(CultureInfo.InvariantCulture),
            t.LineCount.ToString(CultureInfo.InvariantCulture),
            Cell(t.ListValueKnownText), t.ListUnknownLines.ToString(CultureInfo.InvariantCulture),
            Cell(t.LineDiscountKnownText), Cell(t.DocumentDiscountText), Cell(t.ChargesText),
            Cell(t.ValueText), Cell(t.PaidAmountText), Cell(t.PayableRemainingText),
            t.ReceiptCount.ToString(CultureInfo.InvariantCulture),
            Cell(t.ReceivedValueKnownText), t.ReceivedUnknownLines.ToString(CultureInfo.InvariantCulture),
            QtyCell(t.ReceivedQuantities), QtyCell(t.BonusQuantities),
            Cell(t.BonusValueKnownText), t.BonusUnknownLines.ToString(CultureInfo.InvariantCulture),
            $"معلقة الآن {first.Held.HeldCount} بقيمة {Cell(first.Held.HeldValueText)} · فشل ترحيلها {first.Held.PostingFailedCount} — لا تدخل المرحلة",
        };
        return (headers, rows.Select(Cells).ToList(), totals,
            $"من {first.From:yyyy-MM-dd} إلى {first.To:yyyy-MM-dd} بتاريخ فاتورة المورد",
            FilterSummary(("التجميع", first.GroupBy), ("المورد", request.SupplierId),
                ("الصنف", request.ProductId), ("الموظف", request.EmployeeUserId),
                ("المخزن", request.StoreId), ("الحالة", request.Status ?? "Posted"),
                ("طريقة الدفع", request.PaymentMode), ("بحث", request.Search),
                ("الترتيب", $"{request.SortBy ?? "invoiceDate"} {request.SortDirection ?? "desc"}")),
            total);
    }

    public async Task<string> ExportPurchasesAnalysisCsvAsync(PurchasesAnalysisRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await PurchasesAnalysisExportRowsAsync(request, permissions, ct);
        return R9Csv("تحليل المشتريات", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportPurchasesAnalysisPdfAsync(PurchasesAnalysisRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await PurchasesAnalysisExportRowsAsync(request, permissions, ct);
        return R9Pdf("تحليل المشتريات", period, filters, total, headers, rows, totals,
            $"القيمة {totals[16]} ج.م · مدفوع مسجل {totals[17]} ج.م");
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        PurchaseOrdersExportRowsAsync(PurchaseOrdersReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        PurchaseOrdersReportResponse? first = null;
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await PurchaseOrdersReportAsync(request with { Page = page, PageSize = 1000 }, permissions, ct);
            first ??= result;
            return ((IReadOnlyList<PurchaseOrderReportRowDto>)result.Items, result.TotalCount);
        }, ct);
        var headers = new[]
        {
            "رقم الطلبية", "المورد", "المخزن", "الحالة", "اتعملت", "العمر بالأيام",
            "سطور", "سطور اكتملت", "القيمة المتوقعة المعروفة", "سطور متوقعها غير محسوم",
            "قيمة المستلم المتوقعة", "قيمة المتبقي المتوقعة", "نسبة التنفيذ بالقيمة المتوقعة %",
            "تفاصيل السطور بالوحدة", "سبب الإلغاء/القفل الناقص",
        };
        string[] Cells(PurchaseOrderReportRowDto row) =>
        [
            row.OrderNumber, row.SupplierNameAr, row.StoreNameAr, row.StatusLabelAr,
            row.CreatedAtUtc.ToString("O", CultureInfo.InvariantCulture),
            row.AgeDays.ToString(CultureInfo.InvariantCulture),
            row.LineCount.ToString(CultureInfo.InvariantCulture),
            row.CompletedLineCount.ToString(CultureInfo.InvariantCulture),
            Cell(row.ExpectedValueKnownText), row.ExpectedUnknownLines.ToString(CultureInfo.InvariantCulture),
            Cell(row.ReceivedExpectedValueKnownText), Cell(row.RemainingExpectedValueKnownText),
            Cell(row.FulfillmentPercentText),
            string.Join(" · ", row.Lines.Select(line =>
                $"{line.ProductNameAr}: مطلوب {line.OrderedText} {line.UnitNameAr}، محجوز {line.ReservedText}، مستلم {line.ReceivedText}، متبقي {line.RemainingText}")),
            row.CloseReason ?? "",
        ];
        var t = first!.Totals;
        var totals = new[]
        {
            "إجمالي النتائج المطابقة", $"{t.OrderCount} طلبية", "",
            $"مفتوحة {t.OpenCount} · جزئية {t.PartialCount} · مكتملة {t.CompletedCount} · ملغية {t.CancelledCount} · اتقفلت ناقصة {t.ClosedShortCount}",
            "", "", "", "",
            Cell(t.ExpectedValueKnownText), t.ExpectedUnknownLines.ToString(CultureInfo.InvariantCulture),
            Cell(t.ReceivedExpectedValueKnownText), Cell(t.RemainingExpectedValueKnownText),
            Cell(t.FulfillmentPercentText), "", "",
        };
        return (headers, rows.Select(Cells).ToList(), totals,
            $"من {first.From:yyyy-MM-dd} إلى {first.To:yyyy-MM-dd} بتاريخ إنشاء الطلبية",
            FilterSummary(("المورد", request.SupplierId), ("المخزن", request.StoreId),
                ("الحالة", request.Status), ("بحث", request.Search),
                ("الترتيب", $"{request.SortBy ?? "created"} {request.SortDirection ?? "desc"}")),
            total);
    }

    public async Task<string> ExportPurchaseOrdersCsvAsync(PurchaseOrdersReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await PurchaseOrdersExportRowsAsync(request, permissions, ct);
        return R9Csv("طلبيات الشراء وتنفيذ الموردين", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportPurchaseOrdersPdfAsync(PurchaseOrdersReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await PurchaseOrdersExportRowsAsync(request, permissions, ct);
        return R9Pdf("طلبيات الشراء وتنفيذ الموردين", period, filters, total, headers, rows, totals,
            $"المتوقع المعروف {totals[8]} ج.م · نسبة التنفيذ {totals[12]}%");
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        PurchaseReturnsExportRowsAsync(PurchaseReturnsReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        PurchaseReturnsReportResponse? first = null;
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await PurchaseReturnsReportAsync(request with { Page = page, PageSize = 1000 }, permissions, ct);
            first ??= result;
            return ((IReadOnlyList<PurchaseReturnReportRowDto>)result.Items, result.TotalCount);
        }, ct);
        var headers = new[]
        {
            "فاتورة الشراء الأصلية", "المورد", "المخزن", "الحالة", "الحالة المالية",
            "اترحل", "الموظف", "سبب المرتجع", "كمية المرتجع بالوحدة",
            "تكلفة مخزون اتحررت معروفة", "سطور تكلفتها غير محسومة",
            "رصيد دائن للمورد", "رد نقدي موزع على المرتجع FIFO", "شروط الشراء الأصلية",
        };
        string[] Cells(PurchaseReturnReportRowDto row) =>
        [
            row.InvoiceNumber, row.SupplierNameAr, row.StoreNameAr, row.StatusLabelAr,
            row.FinancialStatusLabelAr,
            DateCell(row.PostedAtUtc ?? row.CreatedAtUtc), Cell(row.EmployeeName),
            row.Reason ?? "", QtyCell(row.Quantities),
            Cell(row.CostRelievedKnownText), row.CostUnknownLines.ToString(CultureInfo.InvariantCulture),
            Cell(row.SupplierCreditText), Cell(row.AttributedCashRefundText),
            string.Join(" · ", row.Lines.Select(line =>
                $"{line.ProductNameAr}: {line.QuantityText} {line.UnitNameAr}، جمهور {Cell(line.OriginalPublicPriceText)}، خصم {Cell(line.OriginalDiscountPercentText)}%، تكلفة وحدة {Cell(line.OriginalUnitCostText)}، بونص أصلي {line.OriginalBonusQuantityText ?? "0"}")),
        ];
        var t = first!.Totals;
        var totals = new[]
        {
            "إجمالي النتائج المطابقة", $"{t.ReturnCount} مرتجع", "",
            $"مرحلة {t.PostedCount}", $"ماليتها غير محسومة {t.UnresolvedCount}",
            "", "", "", QtyCell(t.Quantities),
            Cell(t.CostRelievedKnownText), t.CostUnknownLines.ToString(CultureInfo.InvariantCulture),
            Cell(t.SupplierCreditText), Cell(t.AttributedCashRefundText), "",
        };
        return (headers, rows.Select(Cells).ToList(), totals,
            $"من {first.From:yyyy-MM-dd} إلى {first.To:yyyy-MM-dd} بتاريخ ترحيل المرتجع",
            FilterSummary(("المورد", request.SupplierId), ("الصنف", request.ProductId),
                ("المخزن", request.StoreId), ("الحالة", request.Status ?? "Posted"),
                ("الحالة المالية", request.FinancialState), ("بحث", request.Search),
                ("الترتيب", $"{request.SortBy ?? "posted"} {request.SortDirection ?? "desc"}")),
            total);
    }

    public async Task<string> ExportPurchaseReturnsCsvAsync(PurchaseReturnsReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await PurchaseReturnsExportRowsAsync(request, permissions, ct);
        return R9Csv("مرتجعات المشتريات", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportPurchaseReturnsPdfAsync(PurchaseReturnsReportRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await PurchaseReturnsExportRowsAsync(request, permissions, ct);
        return R9Pdf("مرتجعات المشتريات", period, filters, total, headers, rows, totals,
            $"رصيد دائن للمورد {totals[11]} ج.م · رد نقدي موزع FIFO {totals[12]} ج.م");
    }

    private async Task<(string[] Headers, List<string[]> Rows, string[] Totals, string Period, string Filters, int Total)>
        PriceComparisonExportRowsAsync(PriceComparisonRequest request, ISet<string> permissions, CancellationToken ct)
    {
        PriceComparisonResponse? first = null;
        var (rows, total) = await ReadAllR9Async(async page =>
        {
            var result = await PriceComparisonAsync(request with { Page = page, PageSize = 1000 }, permissions, ct);
            first ??= result;
            return ((IReadOnlyList<PriceComparisonRowDto>)result.Items, result.TotalCount);
        }, ct);
        var headers = new[]
        {
            "الصنف", "الوحدة", "إصدار العبوة", "المورد", "رقم الفاتورة", "تاريخ الفاتورة",
            "كمية مدفوعة", "بونص", "سعر الجمهور", "خصم %", "خصم الوحدة",
            "تكلفة الوحدة الصافية", "التكلفة الفعلية للوحدة شامل البونص والمصاريف",
            "بونص % من المدفوع", "آخر سعر للمجموعة", "أحسن تكلفة فعلية للمجموعة",
            "آخر سعر جمهور عند المورد", "آخر خصم عند المورد %", "آخر سعر شراء عند المورد",
            "آخر شروط مسجلة عند المورد",
        };
        string[] Cells(PriceComparisonRowDto row) =>
        [
            row.ProductNameAr, row.UnitNameAr,
            row.PackagingVersionNumber?.ToString(CultureInfo.InvariantCulture) ?? "بدون عبوة موثقة",
            row.SupplierNameAr, row.InvoiceNumber,
            row.InvoiceDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            row.QuantityText, row.BonusQuantityText,
            Cell(row.PublicPriceText), Cell(row.DiscountPercentText),
            Cell(row.DiscountAmountPerUnitText), Cell(row.NetUnitCostText),
            Cell(row.EffectiveUnitCostText), Cell(row.BonusPercentText),
            row.IsLastForGroup ? "نعم" : "لا", row.IsBestForGroup ? "نعم" : "لا",
            Cell(row.SupplierLastPublicPriceText), Cell(row.SupplierLastDiscountPercentText),
            Cell(row.SupplierLastBuyPriceText), DateCell(row.SupplierLastTermsAtUtc),
        ];
        var totals = new[]
        {
            "إجمالي النتائج المطابقة", $"{first!.GroupCount} مجموعة صنف ووحدة وعبوة", "", "", "", "",
            "", "", "", "", "", "", "", "", "", "",
            $"سطور سعر جمهورها غير محسوم {first.UnknownPriceLines}",
            $"سطور خصمها غير محسوم {first.UnknownDiscountLines}", "", "",
        };
        return (headers, rows.Select(Cells).ToList(), totals,
            $"من {first.From:yyyy-MM-dd} إلى {first.To:yyyy-MM-dd} بتاريخ فاتورة المورد · المقارنة داخل نفس الصنف والوحدة والعبوة فقط",
            FilterSummary(("المورد", request.SupplierId), ("الصنف", request.ProductId),
                ("الوحدة", request.UnitId), ("بحث", request.Search),
                ("الترتيب", $"{request.SortBy ?? "invoiceDate"} {request.SortDirection ?? "desc"}")),
            total);
    }

    public async Task<string> ExportPriceComparisonCsvAsync(PriceComparisonRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await PriceComparisonExportRowsAsync(request, permissions, ct);
        return R9Csv("مقارنة أسعار وخصومات الموردين", period, filters, total, headers, rows, totals);
    }

    public async Task<byte[]> ExportPriceComparisonPdfAsync(PriceComparisonRequest request, ISet<string> permissions, CancellationToken ct)
    {
        var (headers, rows, totals, period, filters, total) = await PriceComparisonExportRowsAsync(request, permissions, ct);
        return R9Pdf("مقارنة أسعار وخصومات الموردين", period, filters, total, headers, rows, totals,
            $"{firstGroupCount(totals)} · لا مقارنة بين وحدات مختلفة");
        static string firstGroupCount(string[] totals) => totals[1];
    }
}
