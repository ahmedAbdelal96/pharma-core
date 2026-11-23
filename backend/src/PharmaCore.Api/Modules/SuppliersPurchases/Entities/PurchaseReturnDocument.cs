namespace PharmaCore.Api.Modules.SuppliersPurchases.Entities;

public sealed class PurchaseReturnDocument
{
    public Guid Id { get; set; }
    public Guid PurchaseDocumentId { get; set; }
    public Guid SupplierId { get; set; }
    public Guid StoreLocationId { get; set; }
    public required string IdempotencyKey { get; set; }
    public PurchaseReturnStatus Status { get; set; } = PurchaseReturnStatus.Draft;
    public string? Reason { get; set; }
    public string? LastPostingError { get; set; }
    public string FinancialStatus { get; set; } = "FinancialPostingPending";
    public DateTimeOffset? PostedAtUtc { get; set; }
    public Guid? CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public PurchaseDocument PurchaseDocument { get; set; } = null!;
    public ICollection<PurchaseReturnLine> Lines { get; set; } = [];
}
