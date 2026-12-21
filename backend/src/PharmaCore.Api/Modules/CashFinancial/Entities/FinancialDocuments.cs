namespace PharmaCore.Api.Modules.CashFinancial.Entities;

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum FinancialCategoryKind { Expense, OtherIncome }
[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum FinancialDocumentKind { Expense, OtherIncome }
[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum FinancialDocumentStatus { Draft, Posted, Reversed }

public sealed class FinancialCategory
{
    public Guid Id { get; set; }
    public FinancialCategoryKind Kind { get; set; }
    public string Code { get; set; } = string.Empty;
    public string NameAr { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public bool IsSystem { get; set; }
    public bool IsOperatingResult { get; set; }
    public int SortOrder { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class FinancialDocument
{
    public Guid Id { get; set; }
    public string DocumentNumber { get; set; } = string.Empty;
    public FinancialDocumentKind Kind { get; set; }
    public Guid CategoryId { get; set; }
    public Guid AccountId { get; set; }
    public DateOnly BusinessDate { get; set; }
    public decimal Amount { get; set; }
    public string AmountText { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Beneficiary { get; set; }
    public Guid? EmployeeId { get; set; }
    public string? SupportingDocumentReference { get; set; }
    public FinancialDocumentStatus Status { get; set; } = FinancialDocumentStatus.Draft;
    public Guid? MovementId { get; set; }
    public Guid? ReversalMovementId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string? ReversalIdempotencyKey { get; set; }
    public Guid CreatedByUserId { get; set; }
    public Guid? PostedByUserId { get; set; }
    public Guid? ReversedByUserId { get; set; }
    public string? ReversalReason { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? PostedAtUtc { get; set; }
    public DateTimeOffset? ReversedAtUtc { get; set; }
}

[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum RecurringExpenseCadence { Monthly, Weekly }
[System.Text.Json.Serialization.JsonConverter(typeof(System.Text.Json.Serialization.JsonStringEnumConverter))]
public enum RecurringExpenseOccurrenceStatus { Due, DraftCreated }

public sealed class RecurringExpenseDefinition
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid CategoryId { get; set; }
    public Guid? SuggestedAccountId { get; set; }
    public decimal? ExpectedAmount { get; set; }
    public string? ExpectedAmountText { get; set; }
    public RecurringExpenseCadence Cadence { get; set; }
    public int DueDay { get; set; }
    public DateOnly StartsOn { get; set; }
    public DateOnly? EndsOn { get; set; }
    public bool IsActive { get; set; } = true;
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}

public sealed class RecurringExpenseOccurrence
{
    public Guid Id { get; set; }
    public Guid DefinitionId { get; set; }
    public string PeriodKey { get; set; } = string.Empty;
    public DateOnly DueDate { get; set; }
    public RecurringExpenseOccurrenceStatus Status { get; set; }
    public Guid? FinancialDocumentId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
