namespace PharmaCore.Api.Modules.Reports.DTOs;

/// <summary>R15 profitability dimensions, operating result for any period and
/// the profit-to-cash bridge (metric dictionary §15). One backend definition
/// per number: event-period basis (default) equals the operating result and
/// dashboard/R9 for the same period; cohort basis is labelled separately and
/// equals the previous cost-of-sales report. Money is invariant decimal
/// text; null means masked by permission, suppressed for incompleteness, or
/// genuinely unknown — never a hidden zero. Screen, print, CSV, XLSX and PDF
/// consume these same DTO rows.</summary>
public sealed record R15ActionDto(string Kind, string LabelAr, string Path);

// ---------- Profitability ----------

public sealed record ProfitabilityRequest(
    DateOnly? From, DateOnly? To, string? Dimension, string? Basis,
    Guid? StoreId, Guid? CustomerId, Guid? SupplierId, Guid? EmployeeUserId,
    Guid? ProductId, string? PaymentMethod, string? Search,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record ProfitabilityRowDto(
    string Key, string Label, string? SubLabel,
    int InvoiceCount, int SaleLineCount,
    string GrossProductText, string DiscountText, string ProductNetText,
    string? ServiceIncomeText,
    string ReturnsCommercialText, int ReturnsUnknownCount,
    string ProductNetAfterReturnsText,
    string? KnownCogsText, string? ReturnedCogsText, string? NetCogsKnownText,
    int CogsUnknownLineCount, int CogsPartialLineCount, int UnresolvedReturnCostCount,
    string? CoveragePercentText,
    string? GrossProfitText, string? MarginPercentText,
    bool ProfitComplete, IReadOnlyList<string> IncompleteReasonsAr,
    DateTimeOffset? LastActivityUtc, IReadOnlyList<R15ActionDto> Actions);

public sealed record ProfitabilityTotalsDto(
    int InvoiceCount, int SaleLineCount,
    string GrossProductText, string DiscountText, string ProductNetText,
    string ServiceIncomeText, bool ServiceAttributable,
    string ReturnsCommercialText, int ReturnsUnknownCount,
    string ProductNetAfterReturnsText, string NetSalesIncludingServiceText,
    string? KnownCogsText, string? ReturnedCogsText, string? NetCogsKnownText,
    int CogsUnknownLineCount, int CogsPartialLineCount, int UnresolvedReturnCostCount,
    string? CoveragePercentText,
    string? GrossProfitText, string? MarginPercentText,
    bool ProfitComplete, IReadOnlyList<string> IncompleteReasonsAr);

public sealed record ProfitabilityResponse(
    DateOnly From, DateOnly To, string TimeZoneId, DateOnly BusinessDate,
    string Dimension, string DimensionLabelAr, string Basis, string BasisLabelAr,
    IReadOnlyList<ProfitabilityRowDto> Items, int Page, int PageSize, int TotalCount,
    ProfitabilityTotalsDto Totals,
    bool IncludeCost, bool IncludeCustomerIdentity, bool IncludeSupplierIdentity,
    bool IncludeEmployeeIdentity, DateTimeOffset GeneratedAtUtc);

public sealed record ProfitabilityLinesRequest(
    DateOnly? From, DateOnly? To, string? Dimension, string? Basis, string? GroupKey,
    Guid? StoreId, Guid? CustomerId, Guid? SupplierId, Guid? EmployeeUserId,
    Guid? ProductId, string? PaymentMethod, string? Search,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record ProfitabilityLineDto(
    Guid SaleId, long InvoiceNumber, DateTimeOffset PostedAtUtc, DateOnly BusinessDate,
    Guid ProductId, string ProductNameAr, string UnitNameAr, string QuantityText,
    string? CustomerNameAr, string? EmployeeName, string StoreNameAr,
    string GrossText, string DiscountText, string LineDiscountText, string InvoiceDiscountText, string ProductNetText,
    string ReturnsCommercialText, int ReturnsUnknownCount,
    string CostStatus, string CostStatusLabelAr,
    string? KnownCogsText, string? ReturnedCogsText, string? NetCogsKnownText,
    string? GrossProfitText,
    string? SupplierNameAr, string? BatchReference, DateOnly? ExpiryDate,
    string? PurchaseDocumentId, string? CostLayerId,
    IReadOnlyList<R15ActionDto> Actions);

public sealed record ProfitabilityLinesResponse(
    DateOnly From, DateOnly To, string Basis, string BasisLabelAr, string? GroupKey,
    IReadOnlyList<ProfitabilityLineDto> Items, int Page, int PageSize, int TotalCount,
    string ProductNetText, string ReturnsCommercialText, string? NetCogsKnownText,
    bool IncludeCost, DateTimeOffset GeneratedAtUtc);

// ---------- Operating result (any period) ----------

public sealed record OperatingPeriodRequest(
    DateOnly? From, DateOnly? To,
    string? Search, string? SortBy, string? SortDirection,
    int Page = 1, int PageSize = 25);

public sealed record OperatingComponentDto(
    string Key, string LabelAr, string? AmountText, string BasisLabelAr,
    string Classification, string? UnavailableReasonAr, string? DrillPath);

public sealed record OperatingPeriodTotalsDto(
    DateOnly From, DateOnly To, bool IsCompleteCalendarMonth,
    int InvoiceCount, int SaleLineCount,
    string GrossProductText, string DiscountText, string ReturnsCommercialText,
    int ReturnsUnknownCount, string ProductNetText, string ServiceIncomeText,
    string? KnownNetCogsText, string? GrossProfitText, string? MarginPercentText,
    string ClassifiedExpensesText, string PharmacyFeesText, string TotalExpensesText,
    string? SalaryAccruedText, string? SalaryPaidInPeriodText, string? SalaryUnpaidText,
    int SalaryObligationCount,
    string? KnownLossesText, int UnknownLossCostCount,
    string OtherOperatingIncomeText, string? OperatingResultText,
    bool GrossProfitComplete, bool OperatingResultComplete,
    IReadOnlyList<string> IncompleteReasonsAr);

public sealed record OperatingCategoryRowDto(
    Guid CategoryId, string Code, string NameAr, string Kind, string KindLabelAr,
    string NetAmountText, int DocumentCount, int EntryCount,
    IReadOnlyList<R15ActionDto> Actions);

public sealed record OperatingPeriodResponse(
    DateOnly From, DateOnly To, string TimeZoneId, DateOnly BusinessDate,
    string PeriodLabelAr,
    OperatingPeriodTotalsDto Current, OperatingPeriodTotalsDto? Previous,
    string PreviousLabelAr,
    IReadOnlyList<OperatingComponentDto> Components,
    IReadOnlyList<OperatingCategoryRowDto> Categories,
    int Page, int PageSize, int TotalCategoryCount,
    bool IncludeCost, bool IncludeSalaries, DateTimeOffset GeneratedAtUtc);

// ---------- Profit-to-cash bridge ----------

public sealed record ProfitCashBridgeRequest(DateOnly? From, DateOnly? To);

public sealed record BridgeLineDto(
    string Key, string LabelAr, string? AmountText,
    string Classification, string ClassificationLabelAr,
    string ExplanationAr, string? DrillPath);

public sealed record ProfitCashBridgeResponse(
    DateOnly From, DateOnly To, string TimeZoneId, DateOnly BusinessDate,
    string? OperatingResultText, bool OperatingResultComplete,
    IReadOnlyList<string> IncompleteReasonsAr,
    IReadOnlyList<BridgeLineDto> Lines,
    IReadOnlyList<BridgeLineDto> CashFacts,
    string? ExplainedChangeText, string CashOpeningText, string CashClosingText,
    string CashChangeText, string CashChangeLabelAr,
    string? UnexplainedResidualText, bool Reconciles,
    string PositionChangeText, bool PositionMatchesCashflow,
    int UndatedMovementCount, string UndatedNetText,
    bool IncludeOwnerCapital, bool IncludeSalaries, bool IncludeCost,
    DateTimeOffset GeneratedAtUtc);
