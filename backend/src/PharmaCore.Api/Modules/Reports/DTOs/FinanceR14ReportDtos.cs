namespace PharmaCore.Api.Modules.Reports.DTOs;

/// <summary>R14 accounts / cashflow / expenses / salaries / shifts.
/// One backend definition per number (metric dictionary §14): posted account
/// movements on the Africa/Cairo business date, reversals classified by their
/// original movement, internal transfers net zero, currencies never summed
/// together, owner capital and salary sides masked (null) without their
/// permission in rows, totals and exports. Money is invariant decimal text;
/// null means masked or genuinely unknown — never a hidden zero. Screen,
/// print, CSV, XLSX and PDF consume these same DTO rows.</summary>
public sealed record R14ActionDto(string Kind, string LabelAr, string Path);

// ---------- Cash position / close ----------

public sealed record CashPositionRequest(
    DateOnly? From, DateOnly? To, Guid? StoreId, Guid? AccountId, string? AccountType,
    string? Currency, string? Status, string? Search, string? SortBy, string? SortDirection,
    int Page = 1, int PageSize = 25);

public sealed record CashPositionRowDto(
    Guid AccountId, string AccountName, string AccountType, string AccountTypeLabelAr,
    Guid StoreId, string StoreNameAr, string Currency, bool IsActive, bool IsDefault,
    string OpeningText, string ExternalInText, string ExternalOutText,
    string InternalInText, string InternalOutText, string InternalNetText,
    string ReversalsNetText, string? OwnerCapitalNetText,
    string ClosingText, string UndatedNetText, int UndatedCount,
    string FutureDatedNetText, string CurrentBookText,
    int PeriodMovementCount, bool IsNegative, bool InactiveWithBalance,
    int UnreconciledCount, int ReconciliationExceptionCount,
    string? LastReconciliationDate, string? LastReconciliationVarianceText,
    IReadOnlyList<string> ExceptionLabelsAr, IReadOnlyList<R14ActionDto> Actions);

public sealed record CashPositionTypeSliceDto(
    string AccountType, string AccountTypeLabelAr, string Currency, bool IsActive,
    int AccountCount, string OpeningText, string ExternalInText, string ExternalOutText,
    string InternalNetText, string ReversalsNetText, string? OwnerCapitalNetText,
    string ClosingText, string UndatedNetText, string CurrentBookText);

public sealed record CashPositionCurrencyTotalDto(
    string Currency, int AccountCount, int ActiveAccountCount,
    string OpeningText, string ExternalInText, string ExternalOutText,
    string InternalInText, string InternalOutText, string InternalNetText,
    string ReversalsNetText, string? OwnerCapitalNetText, string ClosingText,
    string UndatedNetText, int UndatedCount, string FutureDatedNetText,
    string CurrentBookText, int NegativeAccountCount, int InactiveWithBalanceCount,
    int UnreconciledCount);

public sealed record CashPositionResponse(
    DateOnly From, DateOnly To, string TimeZoneId, DateOnly BusinessDate,
    IReadOnlyList<CashPositionRowDto> Items, int Page, int PageSize, int TotalCount,
    IReadOnlyList<CashPositionCurrencyTotalDto> TotalsByCurrency,
    IReadOnlyList<CashPositionTypeSliceDto> ByType,
    bool IncludeOwnerCapital, DateTimeOffset GeneratedAtUtc);

// ---------- Cashflow ----------

public sealed record CashflowRequest(
    DateOnly? From, DateOnly? To, Guid? StoreId, Guid? AccountId, string? AccountType,
    string? Currency, string? Search, string? SortBy, string? SortDirection,
    int Page = 1, int PageSize = 25);

/// <summary>Every bucket is net of reversals of that bucket dated in the
/// period. Collections are cash received from customers (not sales); sale
/// tender is cash settled at sale (not revenue); supplier payments are cash
/// paid (not purchases or expense); salary payout is cash paid (the salary
/// expense is the prepared obligation in the operating result).</summary>
public sealed record CashflowRowDto(
    Guid AccountId, string AccountName, string AccountType, string AccountTypeLabelAr,
    Guid StoreId, string StoreNameAr, string Currency, bool IsActive,
    string SaleTenderText, string CollectionsText, string OtherIncomeText,
    string SupplierRefundsText, string DepositsText,
    string RefundsText, string SupplierPaymentsText, string ExpensesText,
    string? SalariesPaidText, string PaymentFeesText, string WithdrawalsText,
    string OpeningBalanceText, string AdjustmentsNetText,
    string? OwnerCapitalNetText,
    string TransfersInText, string TransfersOutText, string TransfersNetText,
    string ExternalInText, string ExternalOutText,
    string NetExcludingOwnerCapitalText, string? NetChangeText,
    int MovementCount, IReadOnlyList<R14ActionDto> Actions);

public sealed record CashflowCurrencyTotalDto(
    string Currency, int AccountCount,
    string SaleTenderText, string CollectionsText, int CollectionCount,
    string OtherIncomeText, string SupplierRefundsText, string DepositsText,
    string RefundsText, string SupplierPaymentsText, string ExpensesText,
    string? SalariesPaidText, string PaymentFeesText, string WithdrawalsText,
    string OpeningBalanceText, string AdjustmentsNetText, string? OwnerCapitalNetText,
    string TransfersInText, string TransfersOutText, string TransfersNetText,
    string TransfersGrossText,
    string ExternalInText, string ExternalOutText,
    string NetExcludingOwnerCapitalText, string? NetChangeText,
    int MovementCount, int UndatedCount, string UndatedInText, string UndatedOutText,
    string UndatedNetText);

public sealed record CashflowDailyDto(
    DateOnly BusinessDate, string Currency, string ExternalInText, string ExternalOutText,
    string TransfersNetText, string NetExcludingOwnerCapitalText, int MovementCount);

public sealed record CashflowResponse(
    DateOnly From, DateOnly To, string TimeZoneId, DateOnly BusinessDate,
    IReadOnlyList<CashflowRowDto> Items, int Page, int PageSize, int TotalCount,
    IReadOnlyList<CashflowCurrencyTotalDto> TotalsByCurrency,
    IReadOnlyList<CashflowDailyDto> Daily,
    bool IncludeOwnerCapital, bool IncludeSalaries, DateTimeOffset GeneratedAtUtc);

// ---------- Account statement ----------

public sealed record AccountStatementRequest(
    DateOnly? From, DateOnly? To, Guid? StoreId, Guid? AccountId, string? AccountType,
    string? MovementType, Guid? EmployeeUserId, string? Search,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record AccountStatementRowDto(
    Guid MovementId, DateOnly? BusinessDate, DateTimeOffset CreatedAtUtc,
    Guid AccountId, string AccountName, string AccountType, string AccountTypeLabelAr,
    string Currency, string MovementType, string MovementTypeLabelAr,
    string Bucket, string BucketLabelAr, bool IsReversal, Guid? ReversesMovementId,
    Guid? TransferGroupId, string AmountText, string Direction,
    string? RunningBalanceText, string? ClassificationCode,
    string SourceModule, string SourceDocumentId, string? SourceLabelAr, string? SourcePath,
    string? Reason, string? OperatorReference,
    Guid? ActorUserId, string? ActorName, Guid? CashierShiftId,
    string ExternalReconciliationStatus, string ExternalReconciliationLabelAr);

public sealed record AccountStatementAccountSummaryDto(
    Guid AccountId, string AccountName, string AccountTypeLabelAr, string Currency,
    bool IsActive, string OpeningText, string PeriodInText, string PeriodOutText,
    string PeriodNetText, string ClosingText, int FilteredCount,
    string FilteredInText, string FilteredOutText, string FilteredNetText);

public sealed record AccountStatementTotalsDto(
    int MovementCount, string InText, string OutText, string NetText,
    int ReversalCount, string ReversalsNetText,
    int TransferCount, string TransfersInText, string TransfersOutText, string TransfersNetText,
    int UndatedCount, string UndatedInText, string UndatedOutText, string UndatedNetText);

public sealed record AccountStatementResponse(
    DateOnly From, DateOnly To, string TimeZoneId, DateOnly BusinessDate,
    IReadOnlyList<AccountStatementRowDto> Items, int Page, int PageSize, int TotalCount,
    AccountStatementTotalsDto Totals,
    IReadOnlyList<AccountStatementAccountSummaryDto> Accounts,
    bool IncludeOwnerCapital, bool IncludeEmployee, DateTimeOffset GeneratedAtUtc);

// ---------- Expenses / other income documents ----------

public sealed record ExpensesIncomeRequest(
    DateOnly? From, DateOnly? To, Guid? StoreId, Guid? AccountId, string? AccountType,
    string? Kind, Guid? CategoryId, Guid? EmployeeId, string? Status,
    string? Recurrence, string? Document, string? Search,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record ExpenseIncomeRowDto(
    Guid DocumentId, string DocumentNumber, string Kind, string KindLabelAr,
    Guid CategoryId, string CategoryCode, string CategoryNameAr, bool IsOperatingResult,
    Guid AccountId, string AccountName, string AccountType, string AccountTypeLabelAr,
    string Currency, DateOnly BusinessDate, string AmountText,
    string Description, string? Beneficiary,
    Guid? EmployeeId, string? EmployeeName,
    string Status, string StatusLabelAr,
    bool IsRecurring, string? RecurringName, string? RecurrenceLabelAr,
    bool HasSupportingDocument, string? SupportingDocumentReference,
    string? MovementDate, string? ReversalDate, string PeriodCashEffectText,
    Guid? CreatedByUserId, string? CreatedByName, DateTimeOffset CreatedAtUtc,
    IReadOnlyList<R14ActionDto> Actions);

public sealed record ExpenseIncomeCategoryTotalDto(
    Guid CategoryId, string CategoryCode, string CategoryNameAr, string Kind, string KindLabelAr,
    int DocumentCount, int DraftCount, int PostedCount, int ReversedCount,
    string DraftAmountText, string PostedAmountText, string ReversalAmountText,
    string NetAmountText, string PeriodCashEffectText);

public sealed record ExpenseIncomeAccountTypeTotalDto(
    string AccountType, string AccountTypeLabelAr, string Currency,
    int DocumentCount, string ExpenseNetText, string OtherIncomeNetText,
    string PeriodCashEffectText);

public sealed record RecurringDueDto(
    Guid OccurrenceId, Guid DefinitionId, string Name, string CategoryNameAr,
    string? SuggestedAccountName, DateOnly DueDate, int AgeDays, bool IsOverdue,
    string? ExpectedAmountText, string CadenceLabelAr, string Status, string StatusLabelAr,
    Guid? FinancialDocumentId);

public sealed record ExpensesIncomeTotalsDto(
    int DocumentCount, int DraftCount, int PostedCount, int ReversedCount,
    string DraftExpenseText, string DraftOtherIncomeText,
    string PostedExpenseText, string PostedOtherIncomeText,
    string ReversalExpenseText, string ReversalOtherIncomeText,
    string NetExpenseText, string NetOtherIncomeText,
    string PeriodCashEffectText, int RecurringCount, int OneOffCount,
    int WithDocumentCount, int WithoutDocumentCount,
    int DueRecurringCount, int OverdueRecurringCount, string? DueExpectedKnownText,
    int DueExpectedUnknownCount);

public sealed record ExpensesIncomeResponse(
    DateOnly From, DateOnly To, string TimeZoneId, DateOnly BusinessDate,
    IReadOnlyList<ExpenseIncomeRowDto> Items, int Page, int PageSize, int TotalCount,
    ExpensesIncomeTotalsDto Totals,
    IReadOnlyList<ExpenseIncomeCategoryTotalDto> ByCategory,
    IReadOnlyList<ExpenseIncomeAccountTypeTotalDto> ByAccountType,
    IReadOnlyList<RecurringDueDto> DueRecurring,
    bool IncludeSalaries, bool IncludeEmployee, DateTimeOffset GeneratedAtUtc);

// ---------- Salaries ----------

public sealed record SalariesReportRequest(
    DateOnly? From, DateOnly? To, Guid? EmployeeId, Guid? AccountId, string? Status,
    string? Search, string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record SalaryPaymentLineDto(
    Guid PaymentId, Guid FinancialDocumentId, string AmountText, DateOnly PaymentDate,
    Guid AccountId, string AccountName, string AccountTypeLabelAr, string Status,
    string StatusLabelAr);

public sealed record SalaryReportRowDto(
    string RowKey, Guid EmployeeId, string EmployeeName, string? EmployeeCode,
    string EmploymentStatus, string EmploymentStatusLabelAr,
    int Year, int Month, string MonthLabelAr,
    string State, string StateLabelAr,
    string? AgreedAmountText, string? CurrentMonthlySalaryText,
    string PaidText, string PaidInPeriodText, string? RemainingText,
    int? UnpaidAgeDays, DateOnly? LastPaymentDate,
    IReadOnlyList<SalaryPaymentLineDto> Payments,
    IReadOnlyList<R14ActionDto> Actions);

public sealed record SalariesReportTotalsDto(
    int RowCount, int PreparedCount, int UnpreparedCount, int UnknownSalaryCount,
    int PaidInFullCount, int PartialCount, int UnpaidCount,
    string ObligationText, string PaidText, string PaidInPeriodText, string RemainingText,
    int OldestUnpaidAgeDays);

public sealed record SalariesReportResponse(
    DateOnly From, DateOnly To, string TimeZoneId, DateOnly BusinessDate,
    IReadOnlyList<SalaryReportRowDto> Items, int Page, int PageSize, int TotalCount,
    SalariesReportTotalsDto Totals, DateTimeOffset GeneratedAtUtc);

// ---------- Cashier shifts ----------

public sealed record ShiftsReportRequest(
    DateOnly? From, DateOnly? To, Guid? StoreId, Guid? AccountId, Guid? EmployeeUserId,
    string? Status, bool DiscrepanciesOnly, string? Search,
    string? SortBy, string? SortDirection, int Page = 1, int PageSize = 25);

public sealed record ShiftReportRowDto(
    Guid ShiftId, DateOnly BusinessDate, Guid AccountId, string AccountName,
    Guid StoreId, string StoreNameAr, string Currency,
    Guid CashierUserId, string? CashierName,
    string Status, string StatusLabelAr,
    string OpeningFoundText, string? ExpectedClosingText, string? CountedLeftText,
    string? VarianceText, string VarianceKind, string VarianceLabelAr,
    string MovementNetText, int MovementCount,
    bool ClosedWithoutCount, bool ForgottenClose, int OpenAgeDays,
    Guid? HandedOverToUserId, string? HandedOverToName,
    Guid? NextShiftId, string? NextOpeningFoundText, string? HandoverDifferenceText,
    bool HandoverChainBreak, string? PreviousLeftText, string? OpeningDifferenceText,
    bool OpeningChainBreak,
    string? CloseReason, string? ReviewNote, bool Reviewed,
    DateTimeOffset OpenedAtUtc, DateTimeOffset? ClosedAtUtc,
    IReadOnlyList<R14ActionDto> Actions);

public sealed record ShiftEmployeePatternDto(
    Guid CashierUserId, string? CashierName, int ShiftCount, int ClosedCount,
    int ShortageCount, string ShortageTotalText, int SurplusCount, string SurplusTotalText,
    string NetVarianceText, int ClosedWithoutCountCount, int ForgottenCloseCount,
    int HandoverBreakCount, string? AverageVarianceText);

public sealed record ShiftsReportTotalsDto(
    int ShiftCount, int OpenCount, int ClosedCount, int ReviewedCount,
    int ClosedWithoutCountCount, int ForgottenCloseCount,
    int ShortageCount, string ShortageTotalText, int SurplusCount, string SurplusTotalText,
    string NetVarianceText, string ExpectedClosingTotalText, string CountedLeftTotalText,
    int HandoverBreakCount, string MovementNetText);

public sealed record ShiftsReportResponse(
    DateOnly From, DateOnly To, string TimeZoneId, DateOnly BusinessDate,
    IReadOnlyList<ShiftReportRowDto> Items, int Page, int PageSize, int TotalCount,
    ShiftsReportTotalsDto Totals,
    IReadOnlyList<ShiftEmployeePatternDto> ByEmployee,
    bool IncludeEmployee, DateTimeOffset GeneratedAtUtc);

public sealed record ReportAccountOptionDto(
    Guid Id, string Name, string AccountType, string AccountTypeLabelAr,
    string Currency, bool IsActive, Guid StoreId, string StoreNameAr);

public sealed record ReportEmployeeEntityOptionDto(
    Guid Id, string NameAr, string? EmployeeCode, string Status, string StatusLabelAr);

public sealed record ReportFinancialCategoryOptionDto(
    Guid Id, string Code, string NameAr, string Kind, string KindLabelAr, bool IsActive);
