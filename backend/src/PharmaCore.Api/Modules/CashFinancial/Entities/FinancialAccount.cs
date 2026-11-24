namespace PharmaCore.Api.Modules.CashFinancial.Entities;

public sealed class FinancialAccount
{
    public Guid Id { get; set; }
    public Guid StoreLocationId { get; set; }
    public FinancialAccountType Type { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? ExternalReferenceMasked { get; set; }
    public string Currency { get; set; } = "EGP";
    public bool IsActive { get; set; } = true;
    public bool IsDefault { get; set; }
    public Guid? AssignedUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public Guid? CreatedByUserId { get; set; }
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum FinancialAccountType
{
    CashDrawer,
    InstaPay,
    Wallet
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum FinancialMovementType
{
    SaleTender,
    CustomerCollection,
    SaleRefund,
    InternalTransfer,
    Adjustment
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum ExternalReconciliationStatus
{
    NotApplicable,
    OperatorAttested,
    ExternallyReconciled,
    Exception
}
