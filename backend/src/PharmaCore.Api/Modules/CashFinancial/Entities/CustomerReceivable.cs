namespace PharmaCore.Api.Modules.CashFinancial.Entities;

public sealed class CustomerReceivable
{
    public Guid Id { get; set; }
    public Guid CustomerId { get; set; }
    public string SourceDocumentId { get; set; } = string.Empty;
    public decimal OriginalAmount { get; set; }
    public decimal OutstandingAmount { get; set; }
    public string OriginalAmountText { get; set; } = string.Empty;
    public string OutstandingAmountText { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
