using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Inventory.Entities;

namespace PharmaCore.Api.Modules.Inventory.DTOs;

public sealed record StoreLocationResponse(
    Guid Id,
    string Code,
    string NameAr,
    string? NameEn,
    StoreLocationLifecycle Lifecycle,
    string? LegacySourceSystem,
    string? LegacySourceTable,
    string? LegacySourceId,
    string? LegacyActiveRaw,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    uint ConcurrencyToken);

public sealed record StockIdentityResponse(
    Guid Id,
    Guid CatalogProductId,
    Guid StoreLocationId,
    Guid UnitDefinitionId,
    DateOnly? ExpiryDate,
    BatchIdentityStatus BatchIdentityStatus,
    string? BatchReference,
    long? LegacyCounterId,
    string Provenance,
    string? SourceIdentityKey,
    string? LegacySourceSystem,
    string? LegacySourceTable,
    string? LegacySourceId,
    InventoryStockStatus StockStatus,
    string? Quantity,
    string EvidenceSource,
    DateTimeOffset? AsOfUtc,
    uint ConcurrencyToken,
    string? ExactQuantityNumerator = null,
    string? ExactQuantityDenominator = null);

public sealed record OpeningBaselineResponse(
    Guid Id,
    Guid StockIdentityId,
    Guid UnitDefinitionId,
    OpeningSourceType SourceType,
    OpeningBaselineStatus Status,
    ReconciliationStatus ReconciliationStatus,
    string RawQuantityText,
    string? NormalizedQuantity,
    string? SourceSystem,
    string? SourceTable,
    string? SourceRecordId,
    string? SourceSnapshotReference,
    DateTimeOffset? SourceSnapshotAtUtc,
    string MappingVersion,
    string IdempotencyKey,
    IReadOnlyList<string> DecisionCodes,
    string? Reason,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    DateTimeOffset? ApprovedAtUtc,
    uint ConcurrencyToken,
    string? ExactQuantityNumerator = null,
    string? ExactQuantityDenominator = null);

public sealed record StockMovementResponse(
    Guid Id,
    Guid StockIdentityId,
    Guid CatalogProductId,
    Guid StoreLocationId,
    Guid UnitDefinitionId,
    string Quantity,
    StockMovementType MovementType,
    StockMovementState State,
    string SourceModule,
    string SourceDocumentId,
    string? SourceLineId,
    int PostingVersion,
    string IdempotencyKey,
    string? Reason,
    string? CorrelationId,
    DateTimeOffset EffectiveAtUtc,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset? PostedAtUtc,
    string? ExactQuantityNumerator = null,
    string? ExactQuantityDenominator = null,
    Guid? PackagingDefinitionId = null,
    int? PackagingVersionNumber = null,
    string? ConversionOutcome = null,
    Guid? ReversalOfMovementId = null);

public sealed record StockCountLineResponse(
    Guid Id,
    Guid StockIdentityId,
    string CountedQuantityText,
    string? CountedQuantity,
    string? ExpectedQuantity,
    string? VarianceQuantity,
    string? ReviewState,
    string? ExactCountedQuantityNumerator = null,
    string? ExactCountedQuantityDenominator = null,
    string? ExactExpectedQuantityNumerator = null,
    string? ExactExpectedQuantityDenominator = null,
    string? ExactVarianceQuantityNumerator = null,
    string? ExactVarianceQuantityDenominator = null);

public sealed record StockCountSessionResponse(
    Guid Id,
    Guid StoreLocationId,
    StockCountSessionStatus Status,
    string? ScopeReference,
    DateTimeOffset? ExpectedAsOfUtc,
    string? Reason,
    IReadOnlyList<StockCountLineResponse> Lines,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    uint ConcurrencyToken,
    int LineCount = 0,
    int LinesPage = 1,
    int LinesPageSize = 25,
    int LinesTotalPages = 0);

public sealed record InventoryReconciliationResponse(
    int DraftBaselines,
    int BlockedBaselines,
    int ApprovedBaselines,
    int PostedMovements,
    int PendingCountSessions,
    IReadOnlyList<string> DecisionCodes,
    string Status,
    string Message);

public sealed record InventoryDecisionGateResponse(
    string Code,
    string Status,
    string Message);
