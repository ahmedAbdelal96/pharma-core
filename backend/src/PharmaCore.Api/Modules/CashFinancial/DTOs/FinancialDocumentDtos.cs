using System.ComponentModel.DataAnnotations;
using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.CashFinancial.Entities;

namespace PharmaCore.Api.Modules.CashFinancial.DTOs;

public sealed record FinancialCategoryResponse(Guid Id, FinancialCategoryKind Kind, string Code, string NameAr, bool IsActive, bool IsSystem, bool IsOperatingResult, int SortOrder);
public sealed class CreateFinancialCategoryRequest
{
    [Required] public FinancialCategoryKind Kind { get; set; }
    [Required, StringLength(80)] public string Code { get; set; } = string.Empty;
    [Required, StringLength(120)] public string NameAr { get; set; } = string.Empty;
    public bool IsOperatingResult { get; set; }
    public int SortOrder { get; set; }
}
public sealed class UpdateFinancialCategoryRequest
{
    [Required, StringLength(120)] public string NameAr { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public bool IsOperatingResult { get; set; }
    public int SortOrder { get; set; }
}
public sealed class QueryFinancialCategoriesRequest
{
    public FinancialCategoryKind? Kind { get; set; }
    public bool? IsActive { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
}

public sealed record FinancialDocumentResponse(Guid Id, string DocumentNumber, FinancialDocumentKind Kind, Guid CategoryId, string CategoryNameAr, Guid AccountId, string AccountName, DateOnly BusinessDate, string AmountText, string Description, string? Beneficiary, Guid? EmployeeId, string? SupportingDocumentReference, FinancialDocumentStatus Status, Guid? MovementId, Guid? ReversalMovementId, string IdempotencyKey, Guid CreatedByUserId, Guid? PostedByUserId, DateTimeOffset CreatedAtUtc, DateTimeOffset? PostedAtUtc, string? ReversalReason);
public sealed class CreateFinancialDocumentRequest
{
    [Required] public FinancialDocumentKind Kind { get; set; }
    [Required] public Guid CategoryId { get; set; }
    [Required] public Guid AccountId { get; set; }
    [Required] public DateOnly BusinessDate { get; set; }
    [Required, StringLength(40)] public string AmountText { get; set; } = string.Empty;
    [Required, StringLength(1000)] public string Description { get; set; } = string.Empty;
    [StringLength(200)] public string? Beneficiary { get; set; }
    public Guid? EmployeeId { get; set; }
    [StringLength(240)] public string? SupportingDocumentReference { get; set; }
    [Required, StringLength(500)] public string IdempotencyKey { get; set; } = string.Empty;
}
public sealed class QueryFinancialDocumentsRequest
{
    public FinancialDocumentKind? Kind { get; set; }
    public FinancialDocumentStatus? Status { get; set; }
    public Guid? CategoryId { get; set; }
    public Guid? AccountId { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public string? Search { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 25;
    public PageRequest ToPageRequest() => new(Page, PageSize);
}
public sealed class UpdateFinancialDocumentRequest
{
    [Required] public Guid CategoryId { get; set; }
    [Required] public Guid AccountId { get; set; }
    [Required] public DateOnly BusinessDate { get; set; }
    [Required, StringLength(40)] public string AmountText { get; set; } = string.Empty;
    [Required, StringLength(1000)] public string Description { get; set; } = string.Empty;
    [StringLength(200)] public string? Beneficiary { get; set; }
    public Guid? EmployeeId { get; set; }
    [StringLength(240)] public string? SupportingDocumentReference { get; set; }
}
public sealed record ReverseFinancialDocumentRequest(string Reason, string IdempotencyKey);

public sealed record RecurringExpenseResponse(Guid Id, string Name, Guid CategoryId, string CategoryNameAr, Guid? SuggestedAccountId, string? ExpectedAmountText, RecurringExpenseCadence Cadence, int DueDay, DateOnly StartsOn, DateOnly? EndsOn, bool IsActive);
public sealed class CreateRecurringExpenseRequest
{
    [Required, StringLength(120)] public string Name { get; set; } = string.Empty;
    [Required] public Guid CategoryId { get; set; }
    public Guid? SuggestedAccountId { get; set; }
    [StringLength(40)] public string? ExpectedAmountText { get; set; }
    [Required] public RecurringExpenseCadence Cadence { get; set; }
    [Range(1, 31)] public int DueDay { get; set; }
    [Required] public DateOnly StartsOn { get; set; }
    public DateOnly? EndsOn { get; set; }
}
public sealed record RecurringExpenseOccurrenceResponse(Guid Id, Guid DefinitionId, string DefinitionName, string PeriodKey, DateOnly DueDate, RecurringExpenseOccurrenceStatus Status, Guid? FinancialDocumentId, string? ExpectedAmountText);
public sealed record CreateRecurringExpenseDraftRequest(Guid AccountId, string? AmountText = null);
