using PharmaCore.Api.Common.Pagination;
using PharmaCore.Api.Modules.CashFinancial.DTOs;
using PharmaCore.Api.Modules.CashFinancial.Entities;

namespace PharmaCore.Api.Modules.CashFinancial.Interfaces;

public interface IFinancialDocumentsService
{
    Task<FinancialDocumentResponse> PostSalaryExpenseInCurrentTransactionAsync(Guid employeeId, string monthReference, Guid accountId, string amountText, DateOnly businessDate, string idempotencyKey, CancellationToken cancellationToken = default);
    Task<PagedResult<FinancialCategoryResponse>> QueryCategoriesAsync(QueryFinancialCategoriesRequest request, CancellationToken cancellationToken = default);
    Task<FinancialCategoryResponse> CreateCategoryAsync(CreateFinancialCategoryRequest request, CancellationToken cancellationToken = default);
    Task<FinancialCategoryResponse> UpdateCategoryAsync(Guid id, UpdateFinancialCategoryRequest request, CancellationToken cancellationToken = default);
    Task DeleteCategoryAsync(Guid id, CancellationToken cancellationToken = default);
    Task<PagedResult<FinancialDocumentResponse>> QueryDocumentsAsync(QueryFinancialDocumentsRequest request, CancellationToken cancellationToken = default);
    Task<FinancialDocumentResponse> CreateDocumentAsync(CreateFinancialDocumentRequest request, CancellationToken cancellationToken = default);
    Task<FinancialDocumentResponse> UpdateDraftAsync(Guid id, UpdateFinancialDocumentRequest request, CancellationToken cancellationToken = default);
    Task<FinancialDocumentResponse> PostDocumentAsync(Guid id, CancellationToken cancellationToken = default);
    Task<FinancialDocumentResponse> ReverseDocumentAsync(Guid id, ReverseFinancialDocumentRequest request, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RecurringExpenseResponse>> QueryRecurringExpensesAsync(CancellationToken cancellationToken = default);
    Task<RecurringExpenseResponse> CreateRecurringExpenseAsync(CreateRecurringExpenseRequest request, CancellationToken cancellationToken = default);
    Task<RecurringExpenseResponse> SetRecurringExpenseActiveAsync(Guid id, bool isActive, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<RecurringExpenseOccurrenceResponse>> GenerateRecurringRemindersAsync(DateOnly throughDate, CancellationToken cancellationToken = default);
    Task<FinancialDocumentResponse> CreateDraftFromOccurrenceAsync(Guid occurrenceId, Guid accountId, string? amountText, CancellationToken cancellationToken = default);
}
