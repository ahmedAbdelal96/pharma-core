namespace PharmaCore.Api.Modules.Inventory.Entities;

/// <summary>
/// One product counted and posted immediately inside a count session. A later
/// recount creates a new posted item; the earlier item stays as history.
/// Quantities are exact rationals in the product reference (largest) unit.
/// </summary>
public sealed class StockCountItem
{
    public Guid Id { get; set; }
    public Guid StockCountSessionId { get; set; }
    public Guid CatalogProductId { get; set; }
    public StockCountItemStatus Status { get; set; } = StockCountItemStatus.Posted;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string RequestFingerprint { get; set; } = string.Empty;
    public string ExpectedFingerprint { get; set; } = string.Empty;
    public string BeforeExactNumerator { get; set; } = "0";
    public string BeforeExactDenominator { get; set; } = "1";
    public string AfterExactNumerator { get; set; } = "0";
    public string AfterExactDenominator { get; set; } = "1";
    public string PackagingSnapshotJson { get; set; } = "{}";
    public Guid CountedByUserId { get; set; }
    public DateTimeOffset CountedAtUtc { get; set; }
    public StockCountSession StockCountSession { get; set; } = null!;
    public ICollection<StockCountItemLine> Lines { get; set; } = [];
}

public sealed class StockCountItemLine
{
    public Guid Id { get; set; }
    public Guid StockCountItemId { get; set; }
    public Guid? SourceStockIdentityId { get; set; }
    public Guid? TargetStockIdentityId { get; set; }
    public DateOnly? BeforeExpiryDate { get; set; }
    public DateOnly? AfterExpiryDate { get; set; }
    public string? BatchReference { get; set; }
    public string BeforeExactNumerator { get; set; } = "0";
    public string BeforeExactDenominator { get; set; } = "1";
    public string AfterExactNumerator { get; set; } = "0";
    public string AfterExactDenominator { get; set; } = "1";
    // Natural mixed-unit components exactly as entered, e.g.
    // [{"unitDefinitionId":"...","unitNameAr":"علبة","quantityText":"3"}]
    public string ComponentsJson { get; set; } = "[]";
    public StockCountItem StockCountItem { get; set; } = null!;
}

/// <summary>Products in scope of a full count, captured when it starts.</summary>
public sealed class StockCountScopeProduct
{
    public Guid Id { get; set; }
    public Guid StockCountSessionId { get; set; }
    public Guid CatalogProductId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public StockCountSession StockCountSession { get; set; } = null!;
}
