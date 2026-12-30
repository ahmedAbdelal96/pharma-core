namespace PharmaCore.Api.Modules.SuppliersPurchases.Entities;

public sealed class PurchaseDocument
{
    public Guid Id { get; set; }
    public Guid SupplierId { get; set; }
    public Guid StoreLocationId { get; set; }
    public required string InvoiceNumber { get; set; }
    public string? SupplierInvoiceNumber { get; set; }
    public string PaymentMode { get; set; } = "Credit";
    public decimal PaidAmount { get; set; }
    public DateOnly InvoiceDate { get; set; }
    public PurchaseDocumentStatus Status { get; set; } = PurchaseDocumentStatus.Draft;
    public decimal Subtotal { get; set; }
    public decimal DiscountTotal { get; set; }
    public decimal ChargesTotal { get; set; }
    public decimal GrandTotal { get; set; }
    public string? Notes { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string? LastPostingError { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public Guid? UpdatedByUserId { get; set; }
    public Guid? HeldByUserId { get; set; }
    public DateTimeOffset? HeldAtUtc { get; set; }
    public Guid? PostedByUserId { get; set; }
    public DateTimeOffset? PostedAtUtc { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public Supplier Supplier { get; set; } = null!;
    public ICollection<PurchaseLine> Lines { get; set; } = [];
    public ICollection<GoodsReceipt> Receipts { get; set; } = [];
    public ICollection<PurchaseReturnDocument> Returns { get; set; } = [];
}
