namespace PharmaCore.Api.Modules.Reports.DTOs;

/// <summary>R10 customer reports. Money is invariant decimal text; null means
/// masked by permission or genuinely unknown — never a hidden zero. Balance
/// basis: عليه/له netted per customer as of the period end (dictionary §10).</summary>
public sealed record CustomersReportRequest(
    DateOnly? From, DateOnly? To, string? Search, string? Status, string? Direction,
    string? LimitState, string? Activity, string? SortBy, string? SortDirection,
    int Page = 1, int PageSize = 25);

public sealed record CustomerReportRowDto(
    Guid Id, string Code, string NameAr, string? NameEn, bool IsActive, bool CreditEligible,
    string? Phone, string? Mobile, string? Address, DateTimeOffset CreatedAtUtc,
    string? SignedBalanceText, string? DueFromText, string? DueToText, string? Direction,
    string? DirectionLabelAr, string? CreditLimitText, string? LimitState, string? LimitStateLabelAr,
    string? UtilizationPercentText, int? OldestBalanceAgeDays, DateOnly? OldestBalanceDate,
    DateTimeOffset? LastPurchaseAtUtc, DateTimeOffset? LastCollectionAtUtc,
    DateTimeOffset? LastDepositAtUtc, DateTimeOffset? LastReturnAtUtc,
    DateTimeOffset? LastActivityAtUtc,
    int PeriodInvoiceCount, string PeriodSalesText, string? PeriodAverageInvoiceText,
    string PeriodReturnsCommercialText, int PeriodUnknownReturnLines, string PeriodDiscountsText,
    string? PeriodCollectionsText, string? PeriodDepositsText, string? PeriodCreditCreatedText,
    string? PeriodCreditConsumptionText,
    bool IsNew, bool IsDormant, int? DaysSinceLastPurchase);

public sealed record CustomersReportTotalsDto(
    int CustomerCount, int ActiveCount, int InactiveCount,
    int? DueFromCount, int? DueToCount, int? SettledCount,
    string? DueFromTotalText, string? DueToTotalText, string? NetTotalText,
    int? OverLimitCount, int? NearLimitCount, int? OpenLimitCount, int? WithLimitCount,
    int NewCount, int DormantCount,
    int PeriodInvoiceCount, string PeriodSalesText, string PeriodReturnsCommercialText,
    int PeriodUnknownReturnLines, string PeriodDiscountsText,
    string? PeriodCollectionsText, string? PeriodDepositsText, string? PeriodCreditCreatedText,
    string? PeriodCreditConsumptionText);

public sealed record CustomerTopEntryDto(Guid Id, string NameAr, string Code, string AmountText);

public sealed record CustomersReportResponse(
    DateOnly From, DateOnly To, string TimeZoneId, DateOnly BalanceAsOf,
    IReadOnlyList<CustomerReportRowDto> Items, int Page, int PageSize, int TotalCount,
    CustomersReportTotalsDto Totals,
    IReadOnlyList<CustomerTopEntryDto>? TopDebtors, IReadOnlyList<CustomerTopEntryDto> TopBuyers,
    bool IncludeContact, bool IncludeBalance, bool IncludeCollections,
    DateTimeOffset GeneratedAtUtc);

public sealed record CustomerStatementRequest(
    Guid CustomerId, DateOnly? From, DateOnly? To, string? Kind, string? Search,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record CustomerStatementRowDto(
    string Id, string Kind, string LabelAr, DateTimeOffset OccurredAtUtc,
    DateOnly? BusinessDate, bool IsUndated,
    Guid? DocumentId, long? DocumentNumber, string? DocumentTotalText,
    string? EffectText, string? RunningBalanceText, string? RunningDirectionLabelAr,
    string? Method, string? MethodLabelAr, string? AccountName,
    Guid? EmployeeUserId, string? EmployeeName, string? DetailAr);

public sealed record CustomerStatementResponse(
    DateOnly From, DateOnly To, string TimeZoneId,
    Guid CustomerId, string CustomerCode, string CustomerNameAr, bool IsActive,
    string? Phone, string? Mobile, string? CreditLimitText, string? LimitStateLabelAr,
    string? OpeningBalanceText, string? PeriodEffectText, string? ClosingBalanceText,
    string? ClosingDirectionLabelAr, string? PeriodDebitText, string? PeriodCreditText,
    int PeriodEventCount,
    IReadOnlyList<CustomerStatementRowDto> Items, int Page, int PageSize, int TotalCount,
    bool IncludeContact, bool IncludeBalance, bool IncludeCollections, bool IncludeEmployee,
    DateTimeOffset GeneratedAtUtc);

public sealed record CustomerAgingRequest(
    DateOnly? AsOf, string? Search, string? Status, string? Direction,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record CustomerAgingBucketDto(
    string Key, string LabelAr, string? DueFromAmountText, int? DueFromCustomerCount,
    string? DueToAmountText, int? DueToCustomerCount);

public sealed record CustomerAgingRowDto(
    Guid Id, string Code, string NameAr, bool IsActive, string? Direction, string? DirectionLabelAr,
    string? SignedBalanceText, string? DueFromText, string? DueToText,
    IReadOnlyList<string?> DueFromBucketsText, IReadOnlyList<string?> DueToBucketsText,
    int? OldestBalanceAgeDays, DateOnly? OldestBalanceDate);

public sealed record CustomerAgingResponse(
    DateOnly AsOf, string TimeZoneId, IReadOnlyList<CustomerAgingBucketDto> Buckets,
    string? DueFromTotalText, int? DueFromCustomerCount,
    string? DueToTotalText, int? DueToCustomerCount, string? NetTotalText,
    IReadOnlyList<CustomerAgingRowDto> Items, int Page, int PageSize, int TotalCount,
    bool IncludeBalance, DateTimeOffset GeneratedAtUtc);

public sealed record CustomerCollectionsRequest(
    DateOnly? From, DateOnly? To, Guid? CustomerId, Guid? EmployeeUserId, Guid? AccountId,
    string? Method, string? Kind, string? Search, bool IncludeUndated,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record CustomerCollectionRowDto(
    Guid MovementId, string Kind, string LabelAr, DateTimeOffset OccurredAtUtc,
    DateOnly? BusinessDate, bool IsUndated,
    Guid CustomerId, string CustomerNameAr, string CustomerCode,
    string? AmountText, string? AllocatedAmountText, string? CreditCreatedAmountText,
    string Method, string MethodLabelAr, Guid AccountId, string AccountName,
    Guid? EmployeeUserId, string? EmployeeName, string? OperatorReference);

public sealed record CustomerCollectionsGroupDto(
    string Key, string LabelAr, int Count, string? GrossAmountText,
    string? ReversalAmountText, string? NetAmountText);

public sealed record CustomerCollectionsTotalsDto(
    int CollectionCount, int DepositCount, int ReversalCount,
    string? GrossCollectionsText, string? ReversalsText, string? NetCollectionsText,
    string? DepositsText, string? CreditCreatedText,
    int UndatedCount, string? UndatedAmountText);

public sealed record CustomerCollectionsResponse(
    DateOnly From, DateOnly To, string TimeZoneId,
    IReadOnlyList<CustomerCollectionRowDto> Items, int Page, int PageSize, int TotalCount,
    CustomerCollectionsTotalsDto Totals,
    IReadOnlyList<CustomerCollectionsGroupDto> ByMethod,
    IReadOnlyList<CustomerCollectionsGroupDto> ByAccount,
    IReadOnlyList<CustomerCollectionsGroupDto> ByEmployee,
    bool IncludeCollections, bool IncludeEmployee, DateTimeOffset GeneratedAtUtc);
