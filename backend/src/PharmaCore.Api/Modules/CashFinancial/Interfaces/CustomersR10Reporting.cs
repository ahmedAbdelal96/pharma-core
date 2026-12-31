namespace PharmaCore.Api.Modules.CashFinancial.Interfaces;

/// <summary>
/// R10 customer reports. One balance definition everywhere (metric dictionary
/// §8/§10): per customer, signed balance = outstanding receivables − remaining
/// customer credit, netted inside the customer first; عليه is the positive
/// part, له the magnitude of the negative part. A customer's credit never
/// hides another customer's debt. Balances are as of the period end
/// (Africa/Cairo business date) computed from the same posted events the
/// statement lists, so dashboard (as of today) = customers report = aging =
/// statement closing for the same as-of date.
/// </summary>
public sealed record CustomersReportQuery(
    DateOnly From, DateOnly To, string? Search, string? Status, string? Direction,
    string? LimitState, string? Activity, string? SortBy, string? SortDirection,
    int Page, int PageSize, bool IncludeContactInSearch = true);

public sealed record CustomerReportRow(
    Guid Id, string Code, string NameAr, string? NameEn, bool IsActive, bool CreditEligible,
    string? Phone, string? Mobile, string? Address, DateTimeOffset CreatedAtUtc,
    decimal SignedBalance, decimal DueFrom, decimal DueTo, string Direction,
    decimal? CreditLimit, string LimitState, decimal? UtilizationPercent,
    int? OldestBalanceAgeDays, DateOnly? OldestBalanceDate,
    DateTimeOffset? LastPurchaseAtUtc, DateTimeOffset? LastCollectionAtUtc,
    DateTimeOffset? LastDepositAtUtc, DateTimeOffset? LastReturnAtUtc,
    DateTimeOffset? LastActivityAtUtc,
    int PeriodInvoiceCount, decimal PeriodSales, decimal? PeriodAverageInvoice,
    decimal PeriodReturnsCommercial, int PeriodUnknownReturnLines, decimal PeriodDiscounts,
    decimal PeriodCollections, decimal PeriodDeposits, decimal PeriodCreditCreated,
    decimal PeriodCreditConsumption,
    bool IsNew, bool IsDormant, int? DaysSinceLastPurchase);

public sealed record CustomersReportTotals(
    int CustomerCount, int ActiveCount, int InactiveCount,
    int DueFromCount, int DueToCount, int SettledCount,
    decimal DueFromTotal, decimal DueToTotal, decimal NetTotal,
    int OverLimitCount, int NearLimitCount, int OpenLimitCount, int WithLimitCount,
    int NewCount, int DormantCount,
    int PeriodInvoiceCount, decimal PeriodSales, decimal PeriodReturnsCommercial,
    int PeriodUnknownReturnLines, decimal PeriodDiscounts,
    decimal PeriodCollections, decimal PeriodDeposits, decimal PeriodCreditCreated,
    decimal PeriodCreditConsumption);

public sealed record CustomerTopEntry(Guid Id, string NameAr, string Code, decimal Amount);

public sealed record CustomersReportResult(
    IReadOnlyList<CustomerReportRow> Items, int Page, int PageSize, int TotalCount,
    CustomersReportTotals Totals,
    IReadOnlyList<CustomerTopEntry> TopDebtors, IReadOnlyList<CustomerTopEntry> TopBuyers);

public sealed record CustomerStatementQuery(
    Guid CustomerId, DateOnly From, DateOnly To, string? Kind, string? Search,
    string? SortBy, string? SortDirection, int Page, int PageSize);

public sealed record CustomerStatementRow(
    string Id, string Kind, string LabelAr, DateTimeOffset OccurredAtUtc,
    DateOnly? BusinessDate, bool IsUndated,
    Guid? DocumentId, long? DocumentNumber, decimal? DocumentTotal,
    decimal Effect, decimal RunningBalance,
    string? Method, string? AccountName, Guid? EmployeeUserId, string? EmployeeName,
    string? DetailAr);

public sealed record CustomerStatementResult(
    Guid CustomerId, string CustomerCode, string CustomerNameAr, bool IsActive,
    string? Phone, string? Mobile, decimal? CreditLimit, string LimitState,
    decimal OpeningBalance, decimal PeriodEffect, decimal ClosingBalance,
    decimal PeriodDebit, decimal PeriodCredit, int PeriodEventCount,
    IReadOnlyList<CustomerStatementRow> Items, int Page, int PageSize, int TotalCount);

public sealed record CustomerAgingQuery(
    DateOnly AsOf, string? Search, string? Status, string? Direction,
    string? SortBy, string? SortDirection, int Page, int PageSize);

public sealed record CustomerAgingBucket(
    string Key, string LabelAr, decimal DueFromAmount, int DueFromCustomerCount,
    decimal DueToAmount, int DueToCustomerCount);

public sealed record CustomerAgingRow(
    Guid Id, string Code, string NameAr, bool IsActive, string Direction,
    decimal SignedBalance, decimal DueFrom, decimal DueTo,
    IReadOnlyList<decimal> DueFromBuckets, IReadOnlyList<decimal> DueToBuckets,
    int? OldestBalanceAgeDays, DateOnly? OldestBalanceDate);

public sealed record CustomerAgingResult(
    DateOnly AsOf, IReadOnlyList<CustomerAgingBucket> Buckets,
    decimal DueFromTotal, int DueFromCustomerCount,
    decimal DueToTotal, int DueToCustomerCount, decimal NetTotal,
    IReadOnlyList<CustomerAgingRow> Items, int Page, int PageSize, int TotalCount);

public sealed record CustomerCollectionsQuery(
    DateOnly From, DateOnly To, Guid? CustomerId, Guid? EmployeeUserId, Guid? AccountId,
    string? Method, string? Kind, string? Search, bool IncludeUndated,
    string? SortBy, string? SortDirection, int Page, int PageSize);

public sealed record CustomerCollectionRow(
    Guid MovementId, string Kind, string LabelAr, DateTimeOffset OccurredAtUtc,
    DateOnly? BusinessDate, bool IsUndated,
    Guid CustomerId, string CustomerNameAr, string CustomerCode,
    decimal Amount, decimal AllocatedAmount, decimal CreditCreatedAmount,
    string Method, Guid AccountId, string AccountName,
    Guid? EmployeeUserId, string? EmployeeName, string? OperatorReference);

public sealed record CustomerCollectionsGroup(
    string Key, string LabelAr, int Count, decimal GrossAmount,
    decimal ReversalAmount, decimal NetAmount);

public sealed record CustomerCollectionsTotals(
    int CollectionCount, int DepositCount, int ReversalCount,
    decimal GrossCollections, decimal Reversals, decimal NetCollections,
    decimal Deposits, decimal CreditCreated,
    int UndatedCount, decimal UndatedAmount);

public sealed record CustomerCollectionsResult(
    IReadOnlyList<CustomerCollectionRow> Items, int Page, int PageSize, int TotalCount,
    CustomerCollectionsTotals Totals,
    IReadOnlyList<CustomerCollectionsGroup> ByMethod,
    IReadOnlyList<CustomerCollectionsGroup> ByAccount,
    IReadOnlyList<CustomerCollectionsGroup> ByEmployee);

public interface ICustomerReportingReader
{
    Task<CustomersReportResult> ReadCustomersReportAsync(CustomersReportQuery query, CancellationToken cancellationToken = default);
    Task<CustomerStatementResult> ReadCustomerStatementAsync(CustomerStatementQuery query, CancellationToken cancellationToken = default);
    Task<CustomerAgingResult> ReadCustomerAgingAsync(CustomerAgingQuery query, CancellationToken cancellationToken = default);
    Task<CustomerCollectionsResult> ReadCustomerCollectionsAsync(CustomerCollectionsQuery query, CancellationToken cancellationToken = default);
}
