namespace PharmaCore.Api.Modules.CashFinancial.Entities;

public sealed class CustomerCollectionAllocation
{
    public Guid Id { get; set; }
    public Guid AccountMovementId { get; set; }
    public Guid CustomerReceivableId { get; set; }
    public decimal Amount { get; set; }
    public string AmountText { get; set; } = string.Empty;
    public DateTimeOffset CreatedAtUtc { get; set; }

    public AccountMovement AccountMovement { get; set; } = null!;
    public CustomerReceivable CustomerReceivable { get; set; } = null!;
}
