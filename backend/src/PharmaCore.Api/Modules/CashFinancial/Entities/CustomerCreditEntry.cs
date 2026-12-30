namespace PharmaCore.Api.Modules.CashFinancial.Entities;

/// <summary>
/// Money the pharmacy owes a customer (overpayment, advance deposit, or a
/// return that could not reduce a receivable). RemainingAmount is consumed
/// FIFO when the customer later pays from balance; the original entry and its
/// source remain auditable instead of being folded into a receivable.
/// </summary>
public sealed class CustomerCreditEntry
{
    public Guid Id { get; set; }
    public Guid CustomerId { get; set; }
    public decimal OriginalAmount { get; set; }
    public decimal RemainingAmount { get; set; }
    public string OriginalAmountText { get; set; } = string.Empty;
    public string RemainingAmountText { get; set; } = string.Empty;
    public string SourceModule { get; set; } = string.Empty;
    public string SourceDocumentId { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public Guid? AccountMovementId { get; set; }
    public Guid? ActorUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class CustomerCreditConsumption
{
    public Guid Id { get; set; }
    public Guid CustomerCreditEntryId { get; set; }
    public decimal Amount { get; set; }
    public string AmountText { get; set; } = string.Empty;
    public string SourceModule { get; set; } = string.Empty;
    public string SourceDocumentId { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public Guid? ActorUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public CustomerCreditEntry CustomerCreditEntry { get; set; } = null!;
}
