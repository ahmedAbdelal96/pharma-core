using System.ComponentModel.DataAnnotations;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.Inventory.Entities;

namespace PharmaCore.Api.Modules.Inventory.DTOs;

public sealed class QueryStoreLocationsRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public string? Search { get; set; }
    public StoreLocationLifecycle? Lifecycle { get; set; }

    public PageRequest ToPageRequest() => new(Page, PageSize);
}

public sealed class CreateStoreLocationDraftRequest
{
    [Required, StringLength(50)]
    public string Code { get; set; } = string.Empty;

    [Required, StringLength(160)]
    public string NameAr { get; set; } = string.Empty;

    [StringLength(160)]
    public string? NameEn { get; set; }

    [StringLength(100)]
    public string? LegacySourceSystem { get; set; }

    [StringLength(100)]
    public string? LegacySourceTable { get; set; }

    [StringLength(100)]
    public string? LegacySourceId { get; set; }

    [StringLength(50)]
    public string? LegacyActiveRaw { get; set; }
}

public sealed class QueryStockIdentitiesRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public Guid? ProductId { get; set; }
    public Guid? StoreLocationId { get; set; }
    public BatchIdentityStatus? BatchIdentityStatus { get; set; }
    public string? ExpiryFilter { get; set; }
    public int? ExpiringWithinDays { get; set; }

    public PageRequest ToPageRequest() => new(Page, PageSize);
}

public sealed class CreateStockIdentityRequest
{
    [Required]
    public Guid CatalogProductId { get; set; }

    [Required]
    public Guid StoreLocationId { get; set; }

    [Required]
    public Guid UnitDefinitionId { get; set; }

    [StringLength(30)]
    public string Provenance { get; set; } = "MODERN";

    public DateOnly? ExpiryDate { get; set; }
    public BatchIdentityStatus BatchIdentityStatus { get; set; } = BatchIdentityStatus.NotSupplied;

    [StringLength(120)]
    public string? BatchReference { get; set; }

    public long? LegacyCounterId { get; set; }

    [StringLength(100)]
    public string? LegacySourceSystem { get; set; }

    [StringLength(100)]
    public string? LegacySourceTable { get; set; }

    [StringLength(100)]
    public string? LegacySourceId { get; set; }
}

public sealed class QueryOpeningBaselinesRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public Guid? StockIdentityId { get; set; }
    public OpeningBaselineStatus? Status { get; set; }
    public ReconciliationStatus? ReconciliationStatus { get; set; }

    public PageRequest ToPageRequest() => new(Page, PageSize);
}

public sealed class CreateOpeningBaselineRequest
{
    [Required]
    public Guid StockIdentityId { get; set; }

    [Required]
    public Guid UnitDefinitionId { get; set; }

    public OpeningSourceType SourceType { get; set; }

    [Required, StringLength(120)]
    public string RawQuantityText { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string MappingVersion { get; set; } = string.Empty;

    [Required, StringLength(500)]
    public string IdempotencyKey { get; set; } = string.Empty;

    [StringLength(100)]
    public string? SourceSystem { get; set; }

    [StringLength(100)]
    public string? SourceTable { get; set; }

    [StringLength(120)]
    public string? SourceRecordId { get; set; }

    [StringLength(200)]
    public string? SourceSnapshotReference { get; set; }

    public DateTimeOffset? SourceSnapshotAtUtc { get; set; }

    [StringLength(500)]
    public string? Reason { get; set; }

}

public sealed class PostStockMovementRequest
{
    [Required]
    public Guid StockIdentityId { get; set; }

    [Required]
    public Guid UnitDefinitionId { get; set; }

    public StockMovementType MovementType { get; set; }

    [Required, StringLength(120)]
    public string QuantityText { get; set; } = string.Empty;

    [Required, StringLength(50)]
    public string SourceModule { get; set; } = string.Empty;

    [Required, StringLength(120)]
    public string SourceDocumentId { get; set; } = string.Empty;

    [StringLength(120)]
    public string? SourceLineId { get; set; }

    [Range(1, int.MaxValue)]
    public int PostingVersion { get; set; } = 1;

    [Required, StringLength(500)]
    public string IdempotencyKey { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Reason { get; set; }

    public ReturnStockDisposition ReturnDisposition { get; set; } = ReturnStockDisposition.Available;

    public InventoryLossReason? LossReason { get; set; }

    public Guid? OriginalMovementId { get; set; }

    [StringLength(120)]
    public string? OriginalSourceLineId { get; set; }

    // Set only by typed module integrations. The public inventory movement API never
    // accepts these trust-boundary fields from a cashier.
    public Guid? ExpectedCatalogProductId { get; set; }
    public Guid? ExpectedStoreLocationId { get; set; }
    public Guid? ExpectedPackagingDefinitionId { get; set; }
    public int? ExpectedPackagingVersionNumber { get; set; }
    public Guid? ExpectedUnitDefinitionId { get; set; }
    // Expiry/batch expectations are only enforced when the *Specified flag
    // is set, so "expected no expiry" stays distinguishable from "unknown".
    public DateOnly? ExpectedExpiryDate { get; set; }
    public bool ExpectedExpirySpecified { get; set; }
    public string? ExpectedBatchReference { get; set; }
    public bool ExpectedBatchSpecified { get; set; }
    public BatchIdentityStatus? ExpectedBatchIdentityStatus { get; set; }
    // Typed-integration only: a customer return of an item known to be from
    // this pharmacy without its original sale invoice. The public movement
    // API rejects this flag; only PostSalesReturnWithoutInvoiceAsync sets it.
    public bool AllowReturnWithoutOriginalMovement { get; set; }
}

public sealed class ReverseStockMovementRequest
{
    [Required, StringLength(500)]
    public string Reason { get; set; } = string.Empty;

    [Required, StringLength(500)]
    public string IdempotencyKey { get; set; } = string.Empty;
}

public sealed class PostInventoryTransferRequest
{
    [Required]
    public Guid SourceStockIdentityId { get; set; }

    public Guid? DestinationStockIdentityId { get; set; }

    public Guid? DestinationStoreLocationId { get; set; }

    [Required]
    public Guid UnitDefinitionId { get; set; }

    [Required, StringLength(120)]
    public string QuantityText { get; set; } = string.Empty;

    [Required, StringLength(50)]
    public string SourceModule { get; set; } = string.Empty;

    [Required, StringLength(120)]
    public string SourceDocumentId { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Reason { get; set; }

    [Required, StringLength(500)]
    public string IdempotencyKey { get; set; } = string.Empty;
}

public sealed class QueryStockMovementsRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public Guid? StockIdentityId { get; set; }
    public Guid? CatalogProductId { get; set; }
    public Guid? StoreLocationId { get; set; }
    public Guid? ActorUserId { get; set; }
    /// <summary>بحث حر: اسم الصنف أو الباركود/الكود أو رقم التشغيلة أو سبب الحركة.</summary>
    [StringLength(200)] public string? Search { get; set; }
    public StockMovementType? MovementType { get; set; }
    public StockMovementState? State { get; set; }
    public DateTimeOffset? FromUtc { get; set; }
    public DateTimeOffset? ToUtc { get; set; }

    public PageRequest ToPageRequest() => new(Page, PageSize);
}

public sealed class QueryStockCountSessionsRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public Guid? StoreLocationId { get; set; }
    public StockCountSessionStatus? Status { get; set; }
    public StockCountKind? Kind { get; set; }
    public int LinePage { get; set; } = 1;
    public int LinePageSize { get; set; } = 25;

    public PageRequest ToPageRequest() => new(Page, PageSize);
}

public sealed class QueryStockCountLinesRequest
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;

    public PageRequest ToPageRequest() => new(Page, PageSize);
}

public sealed class CreateStockCountSessionRequest
{
    [Required]
    public Guid StoreLocationId { get; set; }

    /// <summary>Random = a few products; Full = every pharmacy product (scope captured at creation).</summary>
    public StockCountKind Kind { get; set; } = StockCountKind.Random;

    [StringLength(200)]
    public string? ScopeReference { get; set; }

    public DateTimeOffset? ExpectedAsOfUtc { get; set; }

    [StringLength(500)]
    public string? Reason { get; set; }
}

public sealed class AddStockCountLineRequest
{
    [Required]
    public Guid StockIdentityId { get; set; }

    [Required, StringLength(120)]
    public string CountedQuantityText { get; set; } = string.Empty;
}
