namespace PharmaCore.Api.Modules.CashFinancial.Entities;

public sealed class CustomerReceivableAdjustment
{
    public Guid Id { get; set; }
    public Guid CustomerReceivableId { get; set; }
    public decimal Amount { get; set; }
    public string AmountText { get; set; } = string.Empty;
    public string SourceModule { get; set; } = string.Empty;
    public string SourceDocumentId { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }
    public CustomerReceivable CustomerReceivable { get; set; } = null!;
}
