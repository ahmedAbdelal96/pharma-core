using PharmaCore.Api.Modules.Inventory.Entities;

namespace PharmaCore.Api.Modules.Inventory.Interfaces;

public sealed record InventoryReportingQuery(string? Search, Guid? StoreId, string? Status, DateOnly? ExpiringBefore, DateOnly? ExpiringAfter, string? SortBy, string? SortDirection, int Page, int PageSize);
public sealed record InventoryReportingPosition(Guid ProductId, string ProductNameAr, Guid StoreId, string StoreNameAr, Guid UnitId, string UnitNameAr, string? QuantityText, string? ExactNumerator, string? ExactDenominator, DateOnly? ExpiryDate, string BatchStatus, string StockStatus, string EvidenceSource, bool Sellable, string? NonSellableReason);
public sealed record InventoryReportingPage(IReadOnlyList<InventoryReportingPosition> Items, int Page, int PageSize, int TotalCount, int AvailableCount, int SellableCount, int EstablishedZeroCount, int NotEstablishedCount);
public enum InventoryReportGroupDimension { Product, Store, Unit, ExpiryStatus }
public sealed record InventoryGroupedQuery(InventoryReportingQuery Scope, InventoryReportGroupDimension Dimension, int Page, int PageSize);
public sealed record InventoryGroupedRow(string Key, string Label, int PositionCount, int AvailablePositionCount, int SellablePositionCount,
    int EstablishedZeroCount, int UnestablishedCount, string? PhysicalQuantityText, string? SellableQuantityText,
    bool QuantityIsExact, bool SellableQuantityIsExact, bool HasMixedUnits, string? UnitNameAr = null);
public sealed record InventoryGroupedResult(InventoryReportGroupDimension Dimension, IReadOnlyList<InventoryGroupedRow> Items, int Page,
    int PageSize, int TotalGroupCount, int FilteredPositionCount, int AvailablePositionCount, int SellablePositionCount,
    int EstablishedZeroCount, int UnestablishedCount);
public sealed record InventoryGroupDetailsQuery(InventoryGroupedQuery GroupQuery, string GroupKey, int Page, int PageSize);
public sealed record InventoryCostValuation(decimal KnownPhysicalValue, decimal KnownSellableValue, int PositionCount, int FullyKnownCostPositions, int PartialCostPositions, int UnknownCostPositions);
public sealed record InventoryCostPeriodActivity(decimal ReleasedCost, decimal SalesReturnReversal, int UnresolvedCostMovements);
public sealed record InventoryCostLayerQuery(string? Search, Guid? StoreId, InventoryCostStatus? Status, int Page, int PageSize, DateOnly? AsOfBusinessDate = null, string? SortBy = null, string? SortDirection = null, Guid? ProductId = null);
public sealed record InventoryCostLayerRow(Guid CostLayerId, Guid ProductId, string ProductNameAr, Guid StoreId, string StoreNameAr, Guid UnitId, string UnitNameAr, string RemainingQuantityNumerator, string RemainingQuantityDenominator, DateOnly? ExpiryDate, string CostStatus, decimal? RemainingValue, DateTimeOffset EffectiveAtUtc, string SourceDocumentId, string? SourceLineId, bool? Sellable, string? NonSellableReason);
public sealed record InventoryCostLayerPage(IReadOnlyList<InventoryCostLayerRow> Items, int Page, int PageSize, int TotalCount, decimal KnownValue, int KnownLayerCount, int UnknownLayerCount, bool HistoricalAvailable = true, DateTimeOffset? TrackingStartedAtUtc = null);
public sealed record InventoryLossQuery(DateTimeOffset FromUtc, DateTimeOffset UntilUtc, Guid? StoreId, InventoryLossReason? Reason, int Page, int PageSize, string? Search = null, Guid? ProductId = null, string? SortBy = null, string? SortDirection = null);
public sealed record InventoryLossRow(Guid MovementId, DateTimeOffset EffectiveAtUtc, Guid ProductId, string ProductNameAr, Guid StoreId, string StoreNameAr, Guid UnitId, string UnitNameAr, string QuantityNumerator, string QuantityDenominator, InventoryLossReason Reason, string SourceModule, string SourceDocumentId, string? SourceLineId, string CostStatus, decimal? KnownLossValue, Guid? ActorUserId = null, DateOnly? ExpiryDate = null, string? BatchReference = null);
public sealed record InventoryLossReport(IReadOnlyList<InventoryLossRow> Items, int Page, int PageSize, int TotalCount, decimal KnownLossValue, int KnownCostCount, int UnknownCostCount);

public interface IInventoryReportingReader
{
    Task<InventoryReportingPage> ReadAvailabilityAsync(InventoryReportingQuery query, CancellationToken cancellationToken = default);
    Task<InventoryGroupedResult> ReadGroupsAsync(InventoryGroupedQuery query, CancellationToken cancellationToken = default);
    Task<InventoryReportingPage> ReadGroupDetailsAsync(InventoryGroupDetailsQuery query, CancellationToken cancellationToken = default);
    Task<InventoryCostValuation> ReadCostValuationAsync(Guid? storeId, CancellationToken cancellationToken = default);
    Task<InventoryCostPeriodActivity> ReadCostPeriodActivityAsync(DateTimeOffset fromUtc, DateTimeOffset untilUtc, Guid? storeId, CancellationToken cancellationToken = default);
    Task<InventoryCostLayerPage> ReadCostLayersAsync(InventoryCostLayerQuery query, CancellationToken cancellationToken = default);
    Task<InventoryLossReport> ReadLossesAsync(InventoryLossQuery query, CancellationToken cancellationToken = default);
    Task<InventoryExpiryPage> ReadExpiryAsync(InventoryExpiryQuery query, CancellationToken cancellationToken = default);
}

/// <summary>Expiry bucket for the dedicated expiry report. Unknown means expiry-tracked stock with no verified expiry date.</summary>
public enum InventoryExpiryBucket { All, Expired, NearExpiry, UnknownExpiry, Valid }

/// <summary>
/// Dedicated expiry-report scope. The horizon is expressed either as HorizonDays from the pharmacy
/// business date or as an explicit inclusive ExpiryFrom/ExpiryTo range (owner rule: period from/to).
/// Cost fields are projected only when IncludeCost is true; the caller owns the cost permission check.
/// </summary>
public sealed record InventoryExpiryQuery(
    string? Search, Guid? StoreId, InventoryExpiryBucket Bucket, int? HorizonDays,
    DateOnly? ExpiryFrom, DateOnly? ExpiryTo, bool IncludeZero, bool IncludeCost,
    string? SortBy, string? SortDirection, int Page, int PageSize);

public sealed record InventoryExpiryPosition(
    Guid StockIdentityId, Guid ProductId, string ProductNameAr, string? ProductNameEn,
    Guid StoreId, string StoreNameAr, Guid UnitId, string UnitNameAr,
    string? QuantityText, string? ExactNumerator, string? ExactDenominator,
    DateOnly? ExpiryDate, int? DaysRemaining, string Bucket,
    string? BatchReference, string BatchStatus, string StockStatus,
    bool Sellable, string? NonSellableReason,
    string? CostStatus, string? KnownCostValueText);

public sealed record InventoryExpirySummary(
    int TotalCount, int ExpiredCount, int NearExpiryCount, int UnknownExpiryCount, int ValidCount,
    string? KnownCostValueText, int KnownCostCount, int PartialCostCount, int UnknownCostCount);

public sealed record InventoryExpiryPage(
    IReadOnlyList<InventoryExpiryPosition> Items, int Page, int PageSize,
    DateOnly BusinessDate, DateOnly HorizonEndDate, InventoryExpirySummary Summary);
