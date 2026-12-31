namespace PharmaCore.Api.Modules.Reports.DTOs;

/// <summary>R12 product reports. Money/quantity are invariant decimal text;
/// null means masked by permission or genuinely unknown — never a hidden
/// zero. Item code (e.g. 7758) is never the scannable barcode; supplier code
/// appears only when the pack's supplier is known (dictionary §12).</summary>
public sealed record R12UnitQuantityDto(Guid UnitId, string UnitNameAr, string QuantityText);

public sealed record Product360Request(
    Guid ProductId, DateOnly? From, DateOnly? To, Guid? StoreId);

public sealed record Product360IdentifierDto(
    string Kind, string KindLabelAr, string Value, string ReviewState, string Provenance);

public sealed record Product360PackagingLevelDto(
    Guid UnitId, string UnitNameAr, string? UnitNameEn, int LevelOrder,
    string UnitsPerReferenceUnitText, bool Sellable, bool Purchasable);

public sealed record Product360PriceDto(
    Guid PriceId, Guid UnitId, string UnitNameAr, string PriceText, string PriceKind,
    string PriceKindLabelAr, string? ExactPriceText, string? PayableExamplesText,
    string? WarningAr, DateTimeOffset EffectiveFromUtc, Guid? CreatedByUserId, string? CreatedByName);

public sealed record Product360StockRowDto(
    Guid StockIdentityId, Guid StoreId, string StoreNameAr, Guid UnitId, string UnitNameAr,
    string? QuantityText, string StockStatus, string StockStatusLabelAr,
    DateOnly? ExpiryDate, int? DaysRemaining, string ExpiryBucket, string ExpiryBucketLabelAr,
    string? BatchReference, string BatchStatus, bool Sellable, string? NonSellableReasonAr,
    string? SupplierCode, string? SupplierNameAr,
    string? KnownCostValueText, string? CostStatus, string? CostStatusLabelAr);

public sealed record Product360StockTotalsDto(
    IReadOnlyList<R12UnitQuantityDto> PhysicalQuantities,
    IReadOnlyList<R12UnitQuantityDto> SellableQuantities,
    int PositionCount, int SellablePositionCount, int UnknownQuantityPositions,
    int ExpiredCount, int NearExpiryCount, int UnknownExpiryCount, int ValidCount,
    string? KnownPhysicalValueText, string? KnownSellableValueText,
    int? FullyKnownCostPositions, int? PartialCostPositions, int? UnknownCostPositions);

public sealed record Product360SalesUnitDto(
    Guid UnitId, string UnitNameAr, string QuantityText, int LineCount, int InvoiceCount,
    string GrossText, string DiscountText, string NetText,
    string? KnownCostText, int? KnownCostLines, int? UnknownCostLines,
    string? KnownProfitText, string? ProfitCoveragePercentText,
    string ReturnQuantityText, int ReturnLineCount, string ReturnCommercialKnownText,
    int ReturnUnknownLines, string? ReturnCostReversalKnownText, int? ReturnCostUnknownLines,
    string NetAfterReturnsKnownText);

public sealed record Product360SalesTotalsDto(
    int LineCount, int InvoiceCount, string GrossText, string DiscountText, string NetText,
    string? KnownCostText, int? KnownCostLines, int? UnknownCostLines,
    string? KnownProfitText, string? ProfitCoveragePercentText,
    int ReturnLineCount, string ReturnCommercialKnownText, int ReturnUnknownLines,
    string NetAfterReturnsKnownText, DateTimeOffset? LastSaleAtUtc);

public sealed record Product360DocumentDto(
    string Kind, string KindLabelAr, Guid DocumentId, string DocumentNumber,
    DateTimeOffset OccurredAtUtc, string? DetailAr, string? AmountText, string LinkPath);

public sealed record Product360MovementSummaryDto(
    string MovementType, string MovementTypeLabelAr, Guid UnitId, string UnitNameAr,
    int Count, string QuantityText, DateTimeOffset? LastAtUtc);

public sealed record Product360StocktakeDto(
    Guid ItemId, Guid SessionId, DateTimeOffset CountedAtUtc, string Status,
    string BeforeText, string AfterText, string VarianceText,
    Guid? CountedByUserId, string? CountedByName, string LinkPath);

public sealed record Product360ShortageDto(
    Guid Id, Guid StoreId, string StoreNameAr, Guid UnitId, string UnitNameAr,
    string RequestedText, string Status, string StatusLabelAr, string Source,
    DateTimeOffset CreatedAtUtc, string? PreferredSupplierNameAr);

public sealed record Product360OnOrderDto(
    Guid UnitId, string UnitNameAr, string OrderedText, string ReceivedText,
    string RemainingText, int OpenOrderCount);

public sealed record Product360SupplierTermsDto(
    Guid? SupplierId, string? SupplierNameAr, string? SupplierCode,
    string? SupplierProductCode, string? LastPublicPriceText,
    string? LastDiscountPercentText, string? LastBuyPriceText,
    DateTimeOffset? LastTermsAtUtc, bool IsActive);

public sealed record Product360AlternativeDto(
    Guid ProductId, string NameAr, string? NameEn, string IngredientText,
    string? DosageFormLabelAr, string LinkPath);

public sealed record Product360LabelDto(
    Guid Id, Guid UnitId, string UnitNameAr, string PriceTextSnapshot,
    string? BarcodeValueSnapshot, string? ItemCodeSnapshot, string? SupplierCodeSnapshot,
    int Quantity, string Status, string StatusLabelAr, string Source,
    DateTimeOffset CreatedAtUtc, DateTimeOffset? PrintedAtUtc, DateTimeOffset? CancelledAtUtc);

public sealed record Product360AuditDto(
    Guid Id, string EventType, string Action, string Result, string? Reason,
    Guid? ActorUserId, string? ActorName, DateTimeOffset OccurredAtUtc);

public sealed record Product360Response(
    DateOnly From, DateOnly To, string TimeZoneId, DateOnly BusinessDate, int ExpiryHorizonDays,
    Guid ProductId, string NameAr, string? NameEn, string Lifecycle, string LifecycleLabelAr,
    bool IsExpiryTracked, string? ItemCode, bool ItemCodeAmbiguous,
    IReadOnlyList<Product360IdentifierDto> Identifiers,
    string? LegacySourceId, DateTimeOffset CreatedAtUtc, DateTimeOffset UpdatedAtUtc,
    int? PackagingVersionNumber, string? PackagingStatusLabelAr,
    IReadOnlyList<Product360PackagingLevelDto> PackagingLevels,
    IReadOnlyList<Product360PriceDto> CurrentPrices,
    IReadOnlyList<Product360StockRowDto> Stock, Product360StockTotalsDto StockTotals,
    IReadOnlyList<Product360SalesUnitDto> SalesByUnit, Product360SalesTotalsDto SalesTotals,
    PurchasesAnalysisResponse? Purchases, PriceComparisonResponse? SupplierTermsHistory,
    IReadOnlyList<Product360SupplierTermsDto> SupplierLastTerms,
    IReadOnlyList<Product360ShortageDto> Shortages,
    IReadOnlyList<Product360OnOrderDto> OnOrder,
    IReadOnlyList<Product360MovementSummaryDto> MovementsSummary,
    IReadOnlyList<Product360StocktakeDto> Stocktakes,
    string AlternativeDataStatus, string AlternativeDataStatusLabelAr,
    IReadOnlyList<string> DocumentedIngredients,
    IReadOnlyList<Product360AlternativeDto> Alternatives,
    IReadOnlyList<PriceChangeRowDto> RecentPriceChanges,
    IReadOnlyList<Product360LabelDto> RecentLabels,
    int PendingLabelCount, int PrintedLabelCount, int CancelledLabelCount,
    IReadOnlyList<Product360AuditDto> RecentAudit,
    IReadOnlyList<Product360DocumentDto> RecentDocuments,
    bool IncludeCost, bool IncludeSupplier, bool IncludeEmployee,
    DateTimeOffset GeneratedAtUtc);

public sealed record CatalogQualityRequest(
    string? Search, string? Issue, string? Severity, string? Lifecycle,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record CatalogQualityRowDto(
    Guid ProductId, string ProductNameAr, string? ProductNameEn,
    string Lifecycle, string LifecycleLabelAr, string? ItemCode, string? Barcode,
    string Issue, string IssueLabelAr, string Severity, string SeverityLabelAr,
    string DetailAr, string ActionLabelAr, string ActionPath,
    DateTimeOffset ProductUpdatedAtUtc);

public sealed record CatalogQualityIssueTotalDto(
    string Issue, string IssueLabelAr, string Severity, string SeverityLabelAr, int Count);

public sealed record CatalogQualityTotalsDto(
    int IssueCount, int ProductCount, int CriticalCount, int WarningCount, int InfoCount,
    IReadOnlyList<CatalogQualityIssueTotalDto> ByIssue);

public sealed record CatalogQualityResponse(
    string TimeZoneId, DateOnly BusinessDate,
    IReadOnlyList<CatalogQualityRowDto> Items, int Page, int PageSize, int TotalCount,
    CatalogQualityTotalsDto Totals, DateTimeOffset GeneratedAtUtc);

public sealed record PriceChangesRequest(
    DateOnly? From, DateOnly? To, Guid? ProductId, Guid? UnitId, string? Kind,
    string? Source, string? Search, string? SortBy, string? SortDirection,
    int Page = 1, int PageSize = 25);

public sealed record PriceChangeRowDto(
    Guid PriceId, Guid ProductId, string ProductNameAr, string? ProductNameEn,
    string? ItemCode, Guid UnitId, string UnitNameAr,
    string? OldPriceText, string NewPriceText, string? ChangeText, string? ChangePercentText,
    string PriceKind, string PriceKindLabelAr, string? ExactPriceText,
    string? PayableExamplesText, string? WarningAr,
    string Status, string StatusLabelAr,
    DateTimeOffset EffectiveFromUtc, DateTimeOffset? EffectiveToUtc,
    Guid? ActorUserId, string? ActorName,
    string Source, string SourceLabelAr, Guid? BulkBatchId, string? BulkReason,
    int PendingLabels, int PrintedLabels, int CancelledLabels);

public sealed record PriceChangesTotalsDto(
    int ChangeCount, int ProductCount, int BaseCount, int DerivedCount, int ManualFixedCount,
    int BulkCount, int IncreaseCount, int DecreaseCount, int FirstPriceCount,
    int PendingLabels, int PrintedLabels, int CancelledLabels);

public sealed record PriceChangesResponse(
    DateOnly From, DateOnly To, string TimeZoneId,
    IReadOnlyList<PriceChangeRowDto> Items, int Page, int PageSize, int TotalCount,
    PriceChangesTotalsDto Totals, bool IncludeEmployee, DateTimeOffset GeneratedAtUtc);
