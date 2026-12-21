namespace PharmaCore.Api.Modules.CashFinancial.Entities;

public sealed class AccountMovement
{
    public Guid Id { get; set; }
    public Guid AccountId { get; set; }
    public FinancialMovementType MovementType { get; set; }
    public decimal Amount { get; set; }
    public string AmountText { get; set; } = string.Empty;
    public string SourceModule { get; set; } = string.Empty;
    public string SourceDocumentId { get; set; } = string.Empty;
    public string? SourceLineId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string? OperatorReference { get; set; }
    public string? Reason { get; set; }
    public DateOnly? BusinessDate { get; set; }
    public string? ClassificationCode { get; set; }
    public Guid? ReversesMovementId { get; set; }
    public Guid? TransferGroupId { get; set; }
    public ExternalReconciliationStatus ExternalReconciliationStatus { get; set; }
    public Guid? ActorUserId { get; set; }
    public Guid? CashierShiftId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public FinancialAccount Account { get; set; } = null!;
}
