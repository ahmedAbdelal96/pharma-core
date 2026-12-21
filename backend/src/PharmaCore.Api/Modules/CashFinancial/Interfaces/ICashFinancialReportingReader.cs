using PharmaCore.Api.Modules.CashFinancial.DTOs;

namespace PharmaCore.Api.Modules.CashFinancial.Interfaces;

public sealed record CashFinancialActivityQuery(DateOnly From, DateOnly To, Guid? StoreLocationId, Guid? AccountId, string? Search, string? MovementType, int Page, int PageSize, bool IncludeOwnerCapital = false);
public sealed record CashFinancialActivityItem(Guid MovementId, DateOnly BusinessDate, Guid AccountId, string AccountName, string MovementType, string AmountText, string? ClassificationCode, string SourceModule, string SourceDocumentId, string? Reason, string? ActorDisplayName, Guid? CashierShiftId);
public sealed record CashFinancialDailyFlowItem(DateOnly BusinessDate, string IncomingText, string OutgoingText, string OperatingExpenseText, string OperatingIncomeText, int MovementCount);
public sealed record CashFinancialActivityResult(DateOnly From, DateOnly To, Guid? StoreLocationId, Guid? AccountId, string IncomingText, string OutgoingText, string ExpenseText, string OtherIncomeText, string PaymentFeeText, string OwnerContributionsText, string OwnerWithdrawalsText, int MovementCount, int TotalCount, int UndatedMovementCount, string UndatedIncomingText, string UndatedOutgoingText, IReadOnlyList<CashFinancialDailyFlowItem> DailyFlows, IReadOnlyList<CashFinancialActivityItem> Items, int Page, int PageSize, int TotalPages);
public sealed record FinancialCategoryActivityQuery(DateOnly From, DateOnly To, Guid? StoreLocationId, Guid? AccountId, string? Kind, string? Search, int Page, int PageSize);
public sealed record FinancialCategoryActivityItem(Guid CategoryId, string CategoryNameAr, string Kind, int DocumentCount, int ReversedDocumentCount, string OriginalAmountText, string ReversalAmountText, string NetAmountText);
public sealed record FinancialCategoryActivityResult(DateOnly From, DateOnly To, Guid? StoreLocationId, Guid? AccountId, string? Kind, int DocumentCount, int ReversedDocumentCount, string OriginalAmountText, string ReversalAmountText, string NetAmountText, int TotalCategoryCount, IReadOnlyList<FinancialCategoryActivityItem> Items, int Page, int PageSize, int TotalPages);
public sealed record CashierShiftReportQuery(DateOnly From, DateOnly To, Guid? StoreLocationId, Guid? AccountId, string? Status, bool DiscrepanciesOnly, string? Search, int Page, int PageSize);
public sealed record CashierShiftReportItem(Guid ShiftId, DateOnly BusinessDate, Guid AccountId, string AccountName, Guid CashierUserId, string CashierDisplayName, string Status, string OpeningCountText, string? ExpectedClosingText, string? CountedClosingText, string? VarianceText, string? CloseReason, string? ReviewNote, DateTimeOffset OpenedAtUtc, DateTimeOffset? ClosedAtUtc);
public sealed record CashierShiftReportResult(DateOnly From, DateOnly To, Guid? StoreLocationId, Guid? AccountId, bool DiscrepanciesOnly, int ShiftCount, int ClosedShiftCount, int NeedsReviewCount, int ShortageCount, int SurplusCount, string ExpectedClosingTotalText, string CountedClosingTotalText, string ShortageTotalText, string SurplusTotalText, int TotalCount, IReadOnlyList<CashierShiftReportItem> Items, int Page, int PageSize, int TotalPages);

public interface ICashFinancialReportingReader
{
    Task<CashFinancialActivityResult> ReadActivityAsync(CashFinancialActivityQuery query, CancellationToken cancellationToken = default);
    Task<FinancialCategoryActivityResult> ReadCategoryActivityAsync(FinancialCategoryActivityQuery query, CancellationToken cancellationToken = default);
    Task<CashierShiftReportResult> ReadCashierShiftsAsync(CashierShiftReportQuery query, CancellationToken cancellationToken = default);
}
