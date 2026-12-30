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
    public bool RequireCashierShift { get; set; }
    public PaymentFeeMode PaymentFeeMode { get; set; }
    public decimal PaymentFeeValue { get; set; }
    public decimal? PaymentFeeMinimum { get; set; }
    public decimal? PaymentFeeMaximum { get; set; }
    public PaymentFeeBearer PaymentFeeBearer { get; set; }
    public bool AllowCustomerFee { get; set; }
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
    Wallet,
    BankAccount,
    CardSettlement,
    Other,
    Safe,
    VodafoneCash
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum PaymentFeeMode { None, Fixed, Percentage }

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum PaymentFeeBearer { Pharmacy, Customer }

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum FinancialMovementType
{
    SaleTender,
    PaymentProcessingFee,
    CustomerCollection,
    SaleRefund,
    SupplierPurchase,
    SupplierPayment,
    SupplierReturn,
    SupplierRefund,
    CashDeposit,
    CashWithdrawal,
    OwnerContribution,
    OwnerWithdrawal,
    Expense,
    OtherIncome,
    InternalTransfer,
    Adjustment,
    OpeningBalance,
    Reversal
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum ExternalReconciliationStatus
{
    NotApplicable,
    OperatorAttested,
    ExternallyReconciled,
    Exception
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum FinancialOpeningBalanceTargetType { CashAccount, Customer, Supplier }
[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum FinancialOpeningBalanceStatus { PendingApproval, Approved, Rejected }

public sealed class FinancialOpeningBalance
{
    public Guid Id { get; set; }
    public FinancialOpeningBalanceTargetType TargetType { get; set; }
    public Guid TargetId { get; set; }
    public decimal Amount { get; set; }
    public string AmountText { get; set; } = string.Empty;
    public DateOnly EffectiveDate { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string SourceEvidenceIdsJson { get; set; } = "[]";
    public FinancialOpeningBalanceStatus Status { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public Guid CreatedByUserId { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? ApprovedAtUtc { get; set; }
    public Guid? PostedMovementId { get; set; }
    public string? ReviewNote { get; set; }
}

public sealed class CashBalanceReconciliation
{
    public Guid Id { get; set; }
    public Guid AccountId { get; set; }
    public DateOnly BusinessDate { get; set; }
    public decimal BookBalance { get; set; }
    public string BookBalanceText { get; set; } = string.Empty;
    public decimal CountedBalance { get; set; }
    public string CountedBalanceText { get; set; } = string.Empty;
    public decimal Variance { get; set; }
    public string VarianceText { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public Guid ActorUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
