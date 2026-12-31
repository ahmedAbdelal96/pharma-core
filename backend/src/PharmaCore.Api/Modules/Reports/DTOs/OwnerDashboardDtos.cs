namespace PharmaCore.Api.Modules.Reports.DTOs;

/// <summary>
/// R8 owner dashboard contract. Every section is null when the caller lacks that
/// section's underlying permissions — hidden, never zeroed. Money is exact decimal
/// text computed once on the server; the frontend never recalculates a KPI.
/// Period is resolved from pharmacy business dates (Africa/Cairo installation).
/// </summary>
public sealed record OwnerDashboardRequest(
    string? Period = "today",
    DateOnly? From = null,
    DateOnly? To = null,
    string? ProductSearch = null,
    string? ProductSortBy = "value",
    string? ProductSortDirection = "desc",
    int ProductPage = 1,
    int ProductPageSize = 10);

public sealed record OwnerDashboardSales(
    int InvoiceCount,
    string GrossInvoiceValueText,
    string ProductLineValueText,
    string ServiceIncomeText,
    string DiscountsText,
    int ReturnsCount,
    string ReturnsValueText,
    int UnresolvedReturnCount,
    string NetSalesText,
    string? NetSalesUnavailableReasonAr);

public sealed record OwnerDashboardCollections(
    string AmountText,
    int CollectionCount,
    int UndatedCollectionCount,
    string UndatedAmountText);

public sealed record OwnerDashboardPurchases(
    int PostedInvoiceCount,
    string PostedInvoiceValueText,
    int PostedReceiptCount);

/// <summary>Null side = caller lacks that side's permission; never shown as zero.</summary>
public sealed record OwnerDashboardHeld(
    int? HeldSalesCount,
    string? HeldSalesKnownValueText,
    int? HeldSalesUnknownValueCount,
    DateTimeOffset? OldestHeldSaleAtUtc,
    int? OldestHeldSaleAgeDays,
    int? HeldPurchasesCount,
    string? HeldPurchasesValueText,
    DateTimeOffset? OldestHeldPurchaseAtUtc,
    int? OldestHeldPurchaseAgeDays,
    int? PostingFailedPurchasesCount);

public sealed record OwnerDashboardCashSlice(
    string Type, string TypeLabelAr, string Currency, bool IsActive, int AccountCount, string BalanceText);

public sealed record OwnerDashboardCash(
    string OperatingEgpBalanceText,
    IReadOnlyList<OwnerDashboardCashSlice> ByType,
    int InactiveAccountsWithBalance,
    string InactiveBalanceText,
    IReadOnlyList<OwnerDashboardCashSlice> NonEgp,
    int PendingOpeningBalances,
    int ReconciliationExceptions);

public sealed record OwnerDashboardPartyBalances(
    string PositiveDirectionText, int PositiveCount,
    string NegativeDirectionText, int NegativeCount,
    string NetText);

public sealed record OwnerDashboardInventory(
    int? ShortagesCount,
    int? AutomaticShortagesCount,
    int? ManualShortagesCount,
    int ExpiredCount,
    int NearExpiryCount,
    int UnknownExpiryCount,
    int ExpiryHorizonDays,
    DateOnly ExpiryHorizonEndDate);

public sealed record OwnerDashboardProductRow(
    Guid ProductId, string ProductNameAr, Guid UnitId, string UnitNameAr,
    string QuantityText, string LineValueText, int InvoiceCount, int SaleLineCount);

public sealed record OwnerDashboardProducts(
    IReadOnlyList<OwnerDashboardProductRow> Items,
    int Page, int PageSize, int TotalCount,
    string FilteredLineValueText, int FilteredInvoiceCount,
    string SortBy, string SortDirection);

public sealed record OwnerDashboardAlertsSummary(int TotalCount, int CriticalCount, int WarningCount);

public sealed record OwnerDashboardResponse(
    string Period,
    string PeriodLabelAr,
    DateOnly From,
    DateOnly To,
    DateOnly BusinessDate,
    string TimeZoneId,
    DateTimeOffset GeneratedAtUtc,
    OwnerDashboardSales? Sales,
    OwnerDashboardCollections? Collections,
    OwnerDashboardPurchases? Purchases,
    OwnerDashboardHeld? Held,
    OwnerDashboardCash? Cash,
    OwnerDashboardPartyBalances? Customers,
    OwnerDashboardPartyBalances? Suppliers,
    OwnerDashboardInventory? Inventory,
    OwnerDashboardProducts? Products,
    OwnerDashboardAlertsSummary? Alerts);
