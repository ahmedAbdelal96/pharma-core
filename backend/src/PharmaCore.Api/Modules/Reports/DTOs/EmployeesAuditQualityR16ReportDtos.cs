namespace PharmaCore.Api.Modules.Reports.DTOs;

/// <summary>R16 employee activity, audit exceptions and data quality
/// (metric dictionary §16). One backend definition per number, Africa/Cairo
/// business dates, posted/held/reversal basis labelled in Arabic. Money is
/// invariant decimal text; null means masked by permission or genuinely
/// unknown — never a hidden zero. An actor is a linked employee only through
/// Employee.UserAccountId, an unlinked user otherwise, and unassigned when no
/// actor was recorded; identity is never inferred. Screen, print, CSV, XLSX
/// and PDF consume these same DTO rows.</summary>
public sealed record R16ActionDto(string Kind, string LabelAr, string Path);

// ---------- Employee / user activity ----------

public sealed record EmployeeActivityRequest(
    DateOnly? From, DateOnly? To, Guid? StoreId, Guid? EmployeeUserId,
    string? LinkStatus, string? Search,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record EmployeeActivityRowDto(
    string ActorKey, Guid? ActorUserId, Guid? EmployeeId,
    string? DisplayName, string? Username, string? EmployeeNameAr, string? EmployeeCode,
    string LinkStatus, string LinkStatusLabelAr,
    string? AccountStatus, string? EmploymentStatus,
    DateTimeOffset? LastActivityUtc,
    int SalesInvoiceCount, int SalesLineCount,
    string GrossProductText, string DiscountText, string ProductNetText,
    string ServiceIncomeText, string InvoiceTotalText,
    int ReturnCount, int ReturnLineCount,
    string ReturnsCommercialKnownText, int ReturnsUnknownLineCount,
    string? ReturnRefundText, int ReturnsOthersCount, int ReturnsWithoutInvoiceCount,
    int DiscountInvoiceCount, int OverrideLineCount, string OverrideDeltaText,
    string? MaxInvoiceDiscountPercentText,
    string? CurrentLimitPercentText, string? CurrentLimitAmountText,
    int? InvoicesOverCurrentLimit,
    int HeldSalesCreatedCount, int HeldSalesStillHeldCount,
    int HeldSalesCompletedCount, int HeldSalesCancelledCount,
    int PurchasePostedCount, string? PurchasePostedValueText,
    int PurchaseHeldNowCount, string? PurchaseHeldNowValueText,
    int PurchaseReturnPostedCount, int PurchaseReturnUnresolvedCount,
    int StocktakeItemCount, int StocktakeShortageCount, int StocktakeOverageCount,
    int StocktakeZeroCount, string? StocktakeKnownNetVarianceValueText,
    int? StocktakeUnknownValueCount,
    int AdjustmentMovementCount, int LossMovementCount,
    string? KnownLossValueText, int? UnknownLossCount,
    int PriceChangeCount, int PriceBulkBatchCount,
    int LabelQueuedCount, int LabelPrintedCount, int LabelPrintedQuantity,
    int CollectionsCount, string? CollectionsNetText,
    int SupplierPaymentsCount, string? SupplierPaymentsNetText,
    int ExpensesPostedCount, string? ExpensesNetText,
    int OtherIncomePostedCount, string? OtherIncomeNetText,
    int SalaryDocumentsCount, string? SalaryDocumentsText,
    int ShiftCount, int ShiftVarianceCount, string? ShiftVarianceNetText,
    string? ShiftShortageText, string? ShiftSurplusText,
    int ForgottenShiftCount, int ClosedWithoutCountCount,
    int DuplicateMergeCount, int DeniedCount, int AuditExceptionCount,
    IReadOnlyList<R16ActionDto> Actions);

public sealed record EmployeeActivityTotalsDto(
    int ActorCount, int LinkedCount, int UnlinkedCount, int UnassignedCount,
    int SalesInvoiceCount, int SalesLineCount,
    string GrossProductText, string DiscountText, string ProductNetText,
    string ServiceIncomeText, string InvoiceTotalText,
    int ReturnCount, int ReturnLineCount,
    string ReturnsCommercialKnownText, int ReturnsUnknownLineCount,
    string? ReturnRefundText, int ReturnsOthersCount, int ReturnsWithoutInvoiceCount,
    string NetProductAfterReturnsKnownText,
    int DiscountInvoiceCount, int OverrideLineCount, string OverrideDeltaText,
    int? InvoicesOverCurrentLimit,
    int HeldSalesCreatedCount, int HeldSalesStillHeldCount,
    int PurchasePostedCount, string? PurchasePostedValueText,
    int PurchaseHeldNowCount, string? PurchaseHeldNowValueText,
    int PurchaseReturnPostedCount, int PurchaseReturnUnresolvedCount,
    int StocktakeItemCount, int StocktakeShortageCount, int StocktakeOverageCount,
    string? StocktakeKnownNetVarianceValueText, int? StocktakeUnknownValueCount,
    int AdjustmentMovementCount, int LossMovementCount,
    string? KnownLossValueText, int? UnknownLossCount,
    int PriceChangeCount, int LabelQueuedCount, int LabelPrintedCount,
    int CollectionsCount, string? CollectionsNetText,
    int SupplierPaymentsCount, string? SupplierPaymentsNetText,
    int ExpensesPostedCount, string? ExpensesNetText,
    int SalaryDocumentsCount, string? SalaryDocumentsText,
    int ShiftCount, int ShiftVarianceCount, string? ShiftVarianceNetText,
    int ForgottenShiftCount, int ClosedWithoutCountCount,
    int DuplicateMergeCount, int DeniedCount, int AuditExceptionCount,
    int UndatedCashMovementCount, int OtherCurrencyCashMovementCount);

public sealed record EmployeeActivityResponse(
    DateOnly From, DateOnly To, string TimeZoneId, DateOnly BusinessDate,
    string BasisLabelAr,
    IReadOnlyList<EmployeeActivityRowDto> Items, int Page, int PageSize, int TotalCount,
    EmployeeActivityTotalsDto Totals, EmployeeActivityTotalsDto PageTotals,
    bool IncludeIdentity, bool IncludeCost, bool IncludeFinancial, bool IncludeSalary,
    DateTimeOffset GeneratedAtUtc);

// ---------- Audit exceptions ----------

public sealed record AuditExceptionsRequest(
    DateOnly? From, DateOnly? To, Guid? EmployeeUserId,
    string? Module, string? Action, string? Result, string? ResourceType,
    bool? ExceptionsOnly, string? Search,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record AuditExceptionRowDto(
    Guid Id, DateTimeOffset OccurredAtUtc, string BusinessDate,
    Guid? ActorUserId, Guid? EmployeeId, string? ActorName, string? EmployeeNameAr,
    string LinkStatus, string LinkStatusLabelAr,
    string EventType, string Module, string ModuleLabelAr,
    string Action, string ActionLabelAr,
    string Result, string ResultLabelAr, bool IsException, bool IsSensitive,
    string? ResourceType, string? ResourceId, string? Reason,
    string? BeforeSummaryAr, string? AfterSummaryAr, string? ChangeSummaryAr,
    IReadOnlyList<R16ActionDto> Actions);

public sealed record AuditSummaryBucketDto(string Key, string LabelAr, int Count);

public sealed record AuditExceptionsTotalsDto(
    int EventCount, int ExceptionCount, int DeniedCount, int ConflictCount,
    int FailedCount, int SensitiveCount, int ActorCount, int UnassignedCount);

public sealed record AuditExceptionsResponse(
    DateOnly From, DateOnly To, string TimeZoneId, DateOnly BusinessDate,
    string BasisLabelAr,
    IReadOnlyList<AuditExceptionRowDto> Items, int Page, int PageSize, int TotalCount,
    AuditExceptionsTotalsDto Totals,
    IReadOnlyList<AuditSummaryBucketDto> ByActor,
    IReadOnlyList<AuditSummaryBucketDto> ByAction,
    IReadOnlyList<AuditSummaryBucketDto> ByModule,
    IReadOnlyList<AuditSummaryBucketDto> ByResult,
    bool IncludeIdentity, DateTimeOffset GeneratedAtUtc);

// ---------- Duplicates / data quality / migration ----------

public sealed record DataQualityRequest(
    DateOnly? From, DateOnly? To,
    string? Section, string? EntityType, string? Status, string? Search,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record DataQualityRowDto(
    string RowKey, string Section, string SectionLabelAr,
    string EntityType, string EntityTypeLabelAr,
    string Status, string StatusLabelAr, string Severity, string SeverityLabelAr,
    string TitleAr, string DetailAr,
    Guid? LeftId, string? LeftName, string? LeftCode,
    Guid? RightId, string? RightName, string? RightCode,
    int? Score, IReadOnlyList<string> SignalsAr,
    long? Count, long? Denominator, string? PercentText,
    DateTimeOffset? OccurredAtUtc, string? ActorName,
    IReadOnlyList<R16ActionDto> Actions);

public sealed record DataQualityTotalsDto(
    int RowCount, int DuplicateCandidateCount, int DuplicateBlockedLegacyCount,
    int DuplicateMergedCount, int CatalogIssueCount, int CatalogCriticalCount,
    int CatalogProductCount, long MigrationEvidenceCount,
    long MigrationNeedsReviewCount, long MigrationUnknownCount,
    int LegacySalesEvidenceCount, int LegacyPurchaseEvidenceCount,
    int LegacyFinancialEvidenceCount, bool HasCurrentBaseline,
    string? LatestRefreshStatus, DateTimeOffset? LastSuccessfulRefreshUtc);

public sealed record DataQualityResponse(
    DateOnly From, DateOnly To, string TimeZoneId, DateOnly BusinessDate,
    string BasisLabelAr,
    IReadOnlyList<DataQualityRowDto> Items, int Page, int PageSize, int TotalCount,
    DataQualityTotalsDto Totals,
    bool IncludeProductIdentity, bool IncludeCustomerIdentity,
    bool IncludeSupplierIdentity, bool IncludeMigration, bool IncludeEmployeeIdentity,
    DateTimeOffset GeneratedAtUtc);
