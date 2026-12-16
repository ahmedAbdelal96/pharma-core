namespace PharmaCore.Api.Modules.SuppliersPurchases.Entities;

public sealed class GoodsReceipt
{
    public Guid Id { get; set; }
    public Guid PurchaseDocumentId { get; set; }
    public required string IdempotencyKey { get; set; }
    public GoodsReceiptStatus Status { get; set; } = GoodsReceiptStatus.Draft;
    public string? LastPostingError { get; set; }
    public string FinancialStatus { get; set; } = "FinancialPostingPending";
    public Guid? CashDrawerAccountId { get; set; }
    public string? PaymentAmountText { get; set; }
    public DateTimeOffset? PostedAtUtc { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public PurchaseDocument PurchaseDocument { get; set; } = null!;
    public ICollection<GoodsReceiptLine> Lines { get; set; } = [];
}
