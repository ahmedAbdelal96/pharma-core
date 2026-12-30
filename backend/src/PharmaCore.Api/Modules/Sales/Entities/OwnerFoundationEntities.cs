namespace PharmaCore.Api.Modules.Sales.Entities;

/// <summary>One FEFO stock slice consumed by a posted sale line.</summary>
public sealed class SaleLineStockAllocation
{
    public Guid Id { get; set; }
    public Guid SaleLineId { get; set; }
    public Guid StockIdentityId { get; set; }
    public Guid? InventoryMovementId { get; set; }
    public string QuantityText { get; set; } = string.Empty;
    public string ExactQuantityNumerator { get; set; } = string.Empty;
    public string ExactQuantityDenominator { get; set; } = string.Empty;
    public string? ExpiryDateText { get; set; }
    public string? BatchReference { get; set; }
    public decimal? CostAmount { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public SaleLine SaleLine { get; set; } = null!;
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum HeldSaleStatus { Held, Completed, Cancelled }

/// <summary>
/// A sale parked by the operator. It deliberately has no stock, receivable or
/// account-movement effect until checkout completes it.
/// </summary>
public sealed class HeldSale
{
    public Guid Id { get; set; }
    public Guid StoreLocationId { get; set; }
    public Guid? CustomerId { get; set; }
    public HeldSaleStatus Status { get; set; } = HeldSaleStatus.Held;
    public string PaymentMethod { get; set; } = "CashDrawer";
    public string? Notes { get; set; }
    public string? InvoiceDiscountKind { get; set; }
    public string? InvoiceDiscountValueText { get; set; }
    public string? InvoiceDiscountReason { get; set; }
    public string AdditionalChargesJson { get; set; } = "[]";
    /// <summary>Split tender allocations (method, exact amount text, chosen
    /// digital account, operator reference) exactly as the operator left
    /// them, so reopening/completing restores where the money was headed.</summary>
    public string PaymentAllocationsJson { get; set; } = "[]";
    public string IdempotencyKey { get; set; } = string.Empty;
    public Guid CreatedByUserId { get; set; }
    public Guid UpdatedByUserId { get; set; }
    public Guid? CompletedSaleDocumentId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
    public DateTimeOffset? CancelledAtUtc { get; set; }
    public ICollection<HeldSaleLine> Lines { get; set; } = [];
}

public sealed class HeldSaleLine
{
    public Guid Id { get; set; }
    public Guid HeldSaleId { get; set; }
    public int LineNumber { get; set; }
    public Guid CatalogProductId { get; set; }
    public Guid UnitDefinitionId { get; set; }
    public Guid? StockIdentityId { get; set; }
    public Guid? PriceId { get; set; }
    public string ProductNameArSnapshot { get; set; } = string.Empty;
    public string UnitNameArSnapshot { get; set; } = string.Empty;
    public string QuantityText { get; set; } = string.Empty;
    public string? UnitPriceText { get; set; }
    public string? DiscountKind { get; set; }
    public string? DiscountValueText { get; set; }
    public string? DiscountReason { get; set; }
    public string? PriceOverrideReason { get; set; }
    public HeldSale HeldSale { get; set; } = null!;
}
