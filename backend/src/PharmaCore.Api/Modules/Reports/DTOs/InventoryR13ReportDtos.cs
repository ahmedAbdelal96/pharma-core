namespace PharmaCore.Api.Modules.Reports.DTOs;

/// <summary>R13 inventory reports: movement card, stocktake variances and
/// shortages, plus the improved expiry / slow-moving / valuation / losses
/// surfaces. Quantities are exact invariant text in one named unit; money is
/// invariant decimal text. Null means masked by permission or genuinely
/// unknown — never a hidden zero (metric dictionary §13).</summary>
public sealed record R13ActionDto(string Kind, string LabelAr, string Path);

public sealed record R13UnitQuantityDto(Guid UnitId, string UnitNameAr, string QuantityText);

// ---------- Movement card ----------

public sealed record StockMovementsRequest(
    DateOnly? From, DateOnly? To, Guid? ProductId, Guid? StoreId, Guid? UnitId,
    string? MovementType, string? Search, string? SortBy, string? SortDirection,
    int Page = 1, int PageSize = 25);

public sealed record StockMovementRowDto(
    Guid MovementId, DateTimeOffset EffectiveAtUtc, string BusinessDate,
    Guid ProductId, string ProductNameAr, string? ProductNameEn, string? ItemCode,
    Guid StoreId, string StoreNameAr,
    Guid StockIdentityId, Guid UnitId, string UnitNameAr,
    DateOnly? ExpiryDate, string? BatchReference, string BatchStatus,
    string MovementType, string MovementTypeLabelAr, bool IsReversal, bool IsCountCorrection,
    string? LossReason, string? LossReasonLabelAr,
    string QuantityText, string Direction, bool AffectsBalance, string? BalanceEffectNoteAr,
    string? RequestedQuantityText, Guid? RequestedUnitId, string? RequestedUnitNameAr,
    string? RunningBalanceText, string? BalanceBeforeText, string? BalanceAfterText,
    string SourceModule, string SourceDocumentId, string? SourceLineId,
    string? SourceLabelAr, string? SourcePath,
    Guid? ActorUserId, string? ActorName, string? Reason,
    string? CostStatus, string? CostStatusLabelAr, string? KnownCostValueText);

public sealed record StockMovementTypeTotalDto(
    string MovementType, string MovementTypeLabelAr, Guid UnitId, string UnitNameAr,
    int Count, string InQuantityText, string OutQuantityText, string NetQuantityText);

public sealed record StockMovementIdentitySummaryDto(
    Guid StockIdentityId, Guid ProductId, string ProductNameAr,
    Guid StoreId, string StoreNameAr, Guid UnitId, string UnitNameAr,
    DateOnly? ExpiryDate, string? BatchReference, string BatchStatus, string StockStatus,
    string OpeningText, string InText, string OutText, string AdjustmentNetText,
    string ReversalNetText, string NonBalanceReturnText, string ClosingText,
    string? CurrentBalanceText, string? UnexplainedDifferenceText, bool ReconcilesToCurrent,
    string? ReferenceQuantityText, string? ReferenceUnitNameAr, string? ReferenceNoteAr,
    int MovementCount);

public sealed record StockMovementsTotalsDto(
    int MovementCount, int ProductCount, int IdentityCount,
    IReadOnlyList<StockMovementTypeTotalDto> ByType,
    IReadOnlyList<R13UnitQuantityDto> NetByUnit,
    int ReversalCount, int CountCorrectionCount, int NonBalanceReturnCount,
    string? KnownCostValueText, int? KnownCostCount, int? UnknownCostCount);

public sealed record StockMovementsResponse(
    DateOnly From, DateOnly To, string TimeZoneId, DateOnly BusinessDate,
    IReadOnlyList<StockMovementRowDto> Items, int Page, int PageSize, int TotalCount,
    StockMovementsTotalsDto Totals,
    IReadOnlyList<StockMovementIdentitySummaryDto> Identities,
    bool IncludeCost, bool IncludeEmployee, DateTimeOffset GeneratedAtUtc);

// ---------- Stocktake variances ----------

public sealed record StocktakeVariancesRequest(
    DateOnly? From, DateOnly? To, Guid? ProductId, Guid? StoreId, Guid? SessionId,
    Guid? EmployeeUserId, string? Status, string? Variance, string? Search,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record StocktakeVarianceLineDto(
    Guid LineId, DateOnly? BeforeExpiryDate, DateOnly? AfterExpiryDate, string? BatchReference,
    string ExpectedText, string CountedText, string VarianceText,
    string ComponentsText, string? KnownVarianceValueText, string? VarianceValueStatusLabelAr);

public sealed record StocktakeVarianceRowDto(
    Guid ItemId, Guid SessionId, string SessionKind, string SessionKindLabelAr,
    string SessionStatus, string SessionStatusLabelAr,
    Guid ProductId, string ProductNameAr, string? ItemCode,
    Guid StoreId, string StoreNameAr,
    string ReferenceUnitNameAr, DateTimeOffset CountedAtUtc, string BusinessDate,
    string ExpectedText, string CountedText, string VarianceText, string VarianceKind,
    string? KnownVarianceValueText, string? VarianceValueStatus, string? VarianceValueStatusLabelAr,
    string SalesDuringCountText, int SalesDuringCountMovements,
    IReadOnlyList<StocktakeVarianceLineDto> Lines,
    Guid? CountedByUserId, string? CountedByName, string SessionPath, string MovementCardPath);

public sealed record StocktakeSessionSummaryDto(
    Guid SessionId, string SessionKindLabelAr, string SessionStatus, string SessionStatusLabelAr,
    Guid StoreId, string StoreNameAr, DateTimeOffset CreatedAtUtc, int AgeDays,
    int ScopeProductCount, int CountedProductCount, int UncountedProductCount,
    string? CompletionPercentText, bool IsOpen, string SessionPath);

public sealed record StocktakeVariancesTotalsDto(
    int ItemCount, int ProductCount, int SessionCount,
    int ShortageItemCount, int OverageItemCount, int ZeroVarianceItemCount,
    string ShortageQuantityText, string OverageQuantityText, string NetVarianceText,
    string? KnownShortageValueText, string? KnownOverageValueText, string? KnownNetVarianceValueText,
    int? KnownValueItemCount, int? UnknownValueItemCount,
    string SalesDuringCountText, int UncountedProductCount, int OpenSessionCount);

public sealed record StocktakeVariancesResponse(
    DateOnly From, DateOnly To, string TimeZoneId, DateOnly BusinessDate,
    IReadOnlyList<StocktakeVarianceRowDto> Items, int Page, int PageSize, int TotalCount,
    StocktakeVariancesTotalsDto Totals,
    IReadOnlyList<StocktakeSessionSummaryDto> Sessions,
    bool IncludeCost, bool IncludeEmployee, DateTimeOffset GeneratedAtUtc);

// ---------- Shortages ----------

public sealed record ShortagesReportRequest(
    Guid? ProductId, Guid? StoreId, Guid? SupplierId, string? Category, string? Search,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record ShortageReportRowDto(
    string RowKey, string Category, string CategoryLabelAr,
    Guid ProductId, string ProductNameAr, string? ItemCode,
    Guid StoreId, string StoreNameAr, Guid UnitId, string UnitNameAr,
    string? SellableText, string SellableStatus, string SellableStatusLabelAr,
    string? MinimumText, string? TargetText,
    string? ManualRequestedText, string? ManualRemainingText, string? ManualSourceLabelAr,
    string? SuggestedText, string? SuggestedBasisLabelAr,
    string OnOrderOrderedText, string OnOrderReservedText, string OnOrderReceivedText,
    string OnOrderRemainingText, int OpenOrderCount,
    string? SuggestedAfterOnOrderText,
    DateTimeOffset? LastSaleAtUtc, DateTimeOffset? LastPurchaseAtUtc,
    string? DemandPerDayText, string? CoverageDaysText, string? DemandBasisLabelAr,
    Guid? SupplierId, string? SupplierNameAr, string? SupplierCode,
    string? ExpectedOrderValueText, string? ExpectedOrderValueStatusLabelAr,
    DateTimeOffset? OldestShortageAtUtc, int AgeDays,
    IReadOnlyList<R13ActionDto> Actions);

public sealed record ShortagesReportTotalsDto(
    int RowCount, int AutomaticCount, int ManualCount, int ZeroWithoutMinimumCount,
    int UnknownStockCount, int OutOfStockCount,
    string? KnownExpectedOrderValueText, int KnownExpectedValueCount, int UnknownExpectedValueCount);

public sealed record ShortagesReportResponse(
    string TimeZoneId, DateOnly BusinessDate,
    IReadOnlyList<ShortageReportRowDto> Items, int Page, int PageSize, int TotalCount,
    ShortagesReportTotalsDto Totals,
    bool IncludeCost, bool IncludeSupplier, DateTimeOffset GeneratedAtUtc);
