namespace PharmaCore.Api.Modules.CashFinancial.Entities;

public sealed class SupplierPayable
{
    public Guid Id { get; set; }
    public Guid SupplierId { get; set; }
    public string SourceDocumentId { get; set; } = string.Empty;
    public decimal OriginalAmount { get; set; }
    // Positive means due to the supplier; negative means return credit due to the pharmacy.
    public decimal OutstandingAmount { get; set; }
    public string OriginalAmountText { get; set; } = string.Empty;
    public string OutstandingAmountText { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public DateOnly BusinessDate { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class SupplierPaymentAllocation
{
    public Guid Id { get; set; }
    public Guid AccountMovementId { get; set; }
    public Guid SupplierPayableId { get; set; }
    public decimal Amount { get; set; }
    public string AmountText { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class SupplierPayableAdjustment
{
    public Guid Id { get; set; }
    public Guid SupplierPayableId { get; set; }
    public string SourceDocumentId { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string AmountText { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
}
