namespace PharmaCore.Api.Modules.Sales.Entities;

public sealed class SaleDocument
{
    public Guid Id { get; set; }
    public long DocumentNumber { get; set; }
    public Guid StoreLocationId { get; set; }
    public Guid? CustomerId { get; set; }
    public SaleDocumentStatus Status { get; set; } = SaleDocumentStatus.Posted;
    public string Currency { get; set; } = "EGP";
    public decimal Total { get; set; }
    public string TotalText { get; set; } = string.Empty;
    public decimal Subtotal { get; set; }
    public string SubtotalText { get; set; } = string.Empty;
    public decimal LineDiscountTotal { get; set; }
    public string LineDiscountTotalText { get; set; } = "0";
    public decimal InvoiceDiscountAmount { get; set; }
    public string InvoiceDiscountAmountText { get; set; } = "0";
    public string? InvoiceDiscountReason { get; set; }
    public decimal AdditionalChargeTotal { get; set; }
    public string AdditionalChargeTotalText { get; set; } = "0";
    public string? AdditionalChargesJson { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string RequestFingerprint { get; set; } = string.Empty;
    public Guid? ActorUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? PostedAtUtc { get; set; }
    public string? Notes { get; set; }
    public string? CashReceivedText { get; set; }
    public string CashChangeText { get; set; } = "0";
    public string ReceiptSnapshotJson { get; set; } = "{}";
    public ICollection<SaleLine> Lines { get; set; } = [];
    public ICollection<SalePaymentAllocation> Payments { get; set; } = [];
}

public sealed class SaleLine
{
    public Guid Id { get; set; }
    public Guid SaleDocumentId { get; set; }
    public int LineNumber { get; set; }
    public Guid CatalogProductId { get; set; }
    public Guid UnitDefinitionId { get; set; }
    public Guid StockIdentityId { get; set; }
    public Guid PriceId { get; set; }
    public string ProductNameArSnapshot { get; set; } = string.Empty;
    public string UnitNameArSnapshot { get; set; } = string.Empty;
    public string QuantityText { get; set; } = string.Empty;
    public string ExactQuantityNumerator { get; set; } = string.Empty;
    public string ExactQuantityDenominator { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public string UnitPriceText { get; set; } = string.Empty;
    public decimal OriginalUnitPrice { get; set; }
    public string OriginalUnitPriceText { get; set; } = string.Empty;
    public decimal GrossAmount { get; set; }
    public string GrossAmountText { get; set; } = string.Empty;
    public decimal LineDiscountAmount { get; set; }
    public string LineDiscountAmountText { get; set; } = "0";
    public decimal AllocatedInvoiceDiscountAmount { get; set; }
    public string AllocatedInvoiceDiscountAmountText { get; set; } = "0";
    public string? DiscountReason { get; set; }
    public string? PriceOverrideReason { get; set; }
    public bool IsPriceOverride { get; set; }
    public decimal LineTotal { get; set; }
    public string LineTotalText { get; set; } = string.Empty;
    public Guid PackagingDefinitionId { get; set; }
    public int PackagingVersionNumber { get; set; }
    public Guid? InventoryMovementId { get; set; }
    public PharmaCore.Api.Modules.Inventory.Entities.InventoryCostStatus CostStatus { get; set; } = PharmaCore.Api.Modules.Inventory.Entities.InventoryCostStatus.Unknown;
    public decimal? CostAmount { get; set; }
    public SaleDocument SaleDocument { get; set; } = null!;
    public ICollection<SaleLineStockAllocation> StockAllocations { get; set; } = [];
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum SalesDiscountKind { Fixed, Percentage }

public sealed class SalePaymentAllocation
{
    public Guid Id { get; set; }
    public Guid SaleDocumentId { get; set; }
    public int AllocationIndex { get; set; }
    public string Method { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string AmountText { get; set; } = string.Empty;
    public Guid? AccountId { get; set; }
    public string? OperatorReference { get; set; }
    public decimal FeeAmount { get; set; }
    public string FeeAmountText { get; set; } = "0";
    public decimal CustomerFeeAmount { get; set; }
    public string CustomerFeeAmountText { get; set; } = "0";
    public decimal PharmacyFeeAmount { get; set; }
    public string PharmacyFeeAmountText { get; set; } = "0";
    public string FeePolicySnapshot { get; set; } = "None";
    public string? FeeOverrideReason { get; set; }
    public SaleDocument SaleDocument { get; set; } = null!;
}

public sealed class SaleReturn
{
    public Guid Id { get; set; }
    public long DocumentNumber { get; set; }
    public Guid? OriginalSaleId { get; set; }
    public Guid? CustomerId { get; set; }
    public Guid? StoreLocationId { get; set; }
    public string? RefundMethod { get; set; }
    public decimal TotalRefundAmount { get; set; }
    public SaleReturnStatus Status { get; set; } = SaleReturnStatus.Posted;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string RequestFingerprint { get; set; } = string.Empty;
    public Guid? ActorUserId { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public ICollection<SaleReturnLine> Lines { get; set; } = [];
}

public sealed class SaleReturnLine
{
    public Guid Id { get; set; }
    public Guid SaleReturnId { get; set; }
    public Guid? OriginalSaleLineId { get; set; }
    public Guid? CatalogProductId { get; set; }
    public Guid? UnitDefinitionId { get; set; }
    public Guid? StockIdentityId { get; set; }
    public decimal? RefundUnitPrice { get; set; }
    public string QuantityText { get; set; } = string.Empty;
    public string ExactQuantityNumerator { get; set; } = string.Empty;
    public string ExactQuantityDenominator { get; set; } = string.Empty;
    public ReturnDisposition Disposition { get; set; }
    public Guid? InventoryMovementId { get; set; }
    public string? RefundAmountText { get; set; }
    public bool NoRefund { get; set; }
    public Guid? FinancialMovementId { get; set; }
    public SaleReturn SaleReturn { get; set; } = null!;
}

public sealed class SalePrintAttempt
{
    public Guid Id { get; set; }
    public Guid SaleDocumentId { get; set; }
    public string Outcome { get; set; } = string.Empty;
    public string? ClientReference { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class SaleCheckoutAttempt
{
    public Guid Id { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string RequestFingerprint { get; set; } = string.Empty;
    public Guid StoreLocationId { get; set; }
    public Guid ActorUserId { get; set; }
    public SaleCheckoutAttemptStatus Status { get; set; } = SaleCheckoutAttemptStatus.Pending;
    public Guid? SaleDocumentId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset LastObservedAtUtc { get; set; }
    public DateTimeOffset? ResolvedAtUtc { get; set; }
    public string? ResolutionReason { get; set; }
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum SaleDocumentStatus { Posted, Failed, Conflict, Cancelled }

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum SaleReturnStatus { Posted, Rejected }

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum SaleCheckoutAttemptStatus { Pending, Posted, Rejected, Abandoned }

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum ReturnDisposition { Available, Quarantine, Rejected }
