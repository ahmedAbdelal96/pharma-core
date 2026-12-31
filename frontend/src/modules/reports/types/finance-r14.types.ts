export interface R14Action { kind: string; labelAr: string; path: string }
export interface ReportAccountOption {
  id: string; name: string; accountType: string; accountTypeLabelAr: string
  currency: string; isActive: boolean; storeId: string; storeNameAr: string
}
export interface ReportEmployeeEntityOption {
  id: string; nameAr: string; employeeCode?: string | null; status: string; statusLabelAr: string
}
export interface ReportFinancialCategoryOption {
  id: string; code: string; nameAr: string; kind: string; kindLabelAr: string; isActive: boolean
}

export interface CashPositionRow {
  accountId: string; accountName: string; accountType: string; accountTypeLabelAr: string
  storeId: string; storeNameAr: string; currency: string; isActive: boolean; isDefault: boolean
  openingText: string; externalInText: string; externalOutText: string
  internalInText: string; internalOutText: string; internalNetText: string
  reversalsNetText: string; ownerCapitalNetText?: string | null
  closingText: string; undatedNetText: string; undatedCount: number
  futureDatedNetText: string; currentBookText: string
  periodMovementCount: number; isNegative: boolean; inactiveWithBalance: boolean
  unreconciledCount: number; reconciliationExceptionCount: number
  lastReconciliationDate?: string | null; lastReconciliationVarianceText?: string | null
  exceptionLabelsAr: string[]; actions: R14Action[]
}
export interface CashPositionCurrencyTotal {
  currency: string; accountCount: number; activeAccountCount: number
  openingText: string; externalInText: string; externalOutText: string
  internalInText: string; internalOutText: string; internalNetText: string
  reversalsNetText: string; ownerCapitalNetText?: string | null; closingText: string
  undatedNetText: string; undatedCount: number; futureDatedNetText: string
  currentBookText: string; negativeAccountCount: number; inactiveWithBalanceCount: number
  unreconciledCount: number
}
export interface CashPositionTypeSlice {
  accountType: string; accountTypeLabelAr: string; currency: string; isActive: boolean
  accountCount: number; openingText: string; externalInText: string; externalOutText: string
  internalNetText: string; reversalsNetText: string; ownerCapitalNetText?: string | null
  closingText: string; undatedNetText: string; currentBookText: string
}
export interface CashPositionReport {
  from: string; to: string; timeZoneId: string; businessDate: string
  items: CashPositionRow[]; page: number; pageSize: number; totalCount: number
  totalsByCurrency: CashPositionCurrencyTotal[]; byType: CashPositionTypeSlice[]
  includeOwnerCapital: boolean; generatedAtUtc: string
}

export interface CashflowRow {
  accountId: string; accountName: string; accountType: string; accountTypeLabelAr: string
  storeId: string; storeNameAr: string; currency: string; isActive: boolean
  saleTenderText: string; collectionsText: string; otherIncomeText: string
  supplierRefundsText: string; depositsText: string; refundsText: string
  supplierPaymentsText: string; expensesText: string; salariesPaidText?: string | null
  paymentFeesText: string; withdrawalsText: string; openingBalanceText: string
  adjustmentsNetText: string; ownerCapitalNetText?: string | null
  transfersInText: string; transfersOutText: string; transfersNetText: string
  externalInText: string; externalOutText: string
  netExcludingOwnerCapitalText: string; netChangeText?: string | null
  movementCount: number; actions: R14Action[]
}
export interface CashflowCurrencyTotal {
  currency: string; accountCount: number
  saleTenderText: string; collectionsText: string; collectionCount: number
  otherIncomeText: string; supplierRefundsText: string; depositsText: string
  refundsText: string; supplierPaymentsText: string; expensesText: string
  salariesPaidText?: string | null; paymentFeesText: string; withdrawalsText: string
  openingBalanceText: string; adjustmentsNetText: string; ownerCapitalNetText?: string | null
  transfersInText: string; transfersOutText: string; transfersNetText: string
  transfersGrossText: string; externalInText: string; externalOutText: string
  netExcludingOwnerCapitalText: string; netChangeText?: string | null
  movementCount: number; undatedCount: number; undatedInText: string
  undatedOutText: string; undatedNetText: string
}
export interface CashflowDaily {
  businessDate: string; currency: string; externalInText: string; externalOutText: string
  transfersNetText: string; netExcludingOwnerCapitalText: string; movementCount: number
}
export interface CashflowReport {
  from: string; to: string; timeZoneId: string; businessDate: string
  items: CashflowRow[]; page: number; pageSize: number; totalCount: number
  totalsByCurrency: CashflowCurrencyTotal[]; daily: CashflowDaily[]
  includeOwnerCapital: boolean; includeSalaries: boolean; generatedAtUtc: string
}

export interface AccountStatementRow {
  movementId: string; businessDate?: string | null; createdAtUtc: string
  accountId: string; accountName: string; accountType: string; accountTypeLabelAr: string
  currency: string; movementType: string; movementTypeLabelAr: string
  bucket: string; bucketLabelAr: string; isReversal: boolean
  reversesMovementId?: string | null; transferGroupId?: string | null
  amountText: string; direction: string; runningBalanceText?: string | null
  classificationCode?: string | null; sourceModule: string; sourceDocumentId: string
  sourceLabelAr?: string | null; sourcePath?: string | null
  reason?: string | null; operatorReference?: string | null
  actorUserId?: string | null; actorName?: string | null; cashierShiftId?: string | null
  externalReconciliationStatus: string; externalReconciliationLabelAr: string
}
export interface AccountStatementAccountSummary {
  accountId: string; accountName: string; accountTypeLabelAr: string; currency: string
  isActive: boolean; openingText: string; periodInText: string; periodOutText: string
  periodNetText: string; closingText: string; filteredCount: number
  filteredInText: string; filteredOutText: string; filteredNetText: string
}
export interface AccountStatementReport {
  from: string; to: string; timeZoneId: string; businessDate: string
  items: AccountStatementRow[]; page: number; pageSize: number; totalCount: number
  totals: {
    movementCount: number; inText: string; outText: string; netText: string
    reversalCount: number; reversalsNetText: string; transferCount: number
    transfersInText: string; transfersOutText: string; transfersNetText: string
    undatedCount: number; undatedInText: string; undatedOutText: string; undatedNetText: string
  }
  accounts: AccountStatementAccountSummary[]
  includeOwnerCapital: boolean; includeEmployee: boolean; generatedAtUtc: string
}

export interface ExpenseIncomeRow {
  documentId: string; documentNumber: string; kind: string; kindLabelAr: string
  categoryId: string; categoryCode: string; categoryNameAr: string; isOperatingResult: boolean
  accountId: string; accountName: string; accountType: string; accountTypeLabelAr: string
  currency: string; businessDate: string; amountText: string; description: string
  beneficiary?: string | null; employeeId?: string | null; employeeName?: string | null
  status: string; statusLabelAr: string; isRecurring: boolean
  recurringName?: string | null; recurrenceLabelAr?: string | null
  hasSupportingDocument: boolean; supportingDocumentReference?: string | null
  movementDate?: string | null; reversalDate?: string | null; periodCashEffectText: string
  createdByUserId?: string | null; createdByName?: string | null; createdAtUtc: string
  actions: R14Action[]
}
export interface ExpenseIncomeCategoryTotal {
  categoryId: string; categoryCode: string; categoryNameAr: string; kind: string; kindLabelAr: string
  documentCount: number; draftCount: number; postedCount: number; reversedCount: number
  draftAmountText: string; postedAmountText: string; reversalAmountText: string
  netAmountText: string; periodCashEffectText: string
}
export interface ExpenseIncomeAccountTypeTotal {
  accountType: string; accountTypeLabelAr: string; currency: string; documentCount: number
  expenseNetText: string; otherIncomeNetText: string; periodCashEffectText: string
}
export interface RecurringDue {
  occurrenceId: string; definitionId: string; name: string; categoryNameAr: string
  suggestedAccountName?: string | null; dueDate: string; ageDays: number; isOverdue: boolean
  expectedAmountText?: string | null; cadenceLabelAr: string; status: string
  statusLabelAr: string; financialDocumentId?: string | null
}
export interface ExpensesIncomeReport {
  from: string; to: string; timeZoneId: string; businessDate: string
  items: ExpenseIncomeRow[]; page: number; pageSize: number; totalCount: number
  totals: {
    documentCount: number; draftCount: number; postedCount: number; reversedCount: number
    draftExpenseText: string; draftOtherIncomeText: string
    postedExpenseText: string; postedOtherIncomeText: string
    reversalExpenseText: string; reversalOtherIncomeText: string
    netExpenseText: string; netOtherIncomeText: string; periodCashEffectText: string
    recurringCount: number; oneOffCount: number
    withDocumentCount: number; withoutDocumentCount: number
    dueRecurringCount: number; overdueRecurringCount: number
    dueExpectedKnownText?: string | null; dueExpectedUnknownCount: number
  }
  byCategory: ExpenseIncomeCategoryTotal[]; byAccountType: ExpenseIncomeAccountTypeTotal[]
  dueRecurring: RecurringDue[]
  includeSalaries: boolean; includeEmployee: boolean; generatedAtUtc: string
}

export interface SalaryPaymentLine {
  paymentId: string; financialDocumentId: string; amountText: string; paymentDate: string
  accountId: string; accountName: string; accountTypeLabelAr: string
  status: string; statusLabelAr: string
}
export interface SalaryReportRow {
  rowKey: string; employeeId: string; employeeName: string; employeeCode?: string | null
  employmentStatus: string; employmentStatusLabelAr: string
  year: number; month: number; monthLabelAr: string; state: string; stateLabelAr: string
  agreedAmountText?: string | null; currentMonthlySalaryText?: string | null
  paidText: string; paidInPeriodText: string; remainingText?: string | null
  unpaidAgeDays?: number | null; lastPaymentDate?: string | null
  payments: SalaryPaymentLine[]; actions: R14Action[]
}
export interface SalariesReport {
  from: string; to: string; timeZoneId: string; businessDate: string
  items: SalaryReportRow[]; page: number; pageSize: number; totalCount: number
  totals: {
    rowCount: number; preparedCount: number; unpreparedCount: number; unknownSalaryCount: number
    paidInFullCount: number; partialCount: number; unpaidCount: number
    obligationText: string; paidText: string; paidInPeriodText: string; remainingText: string
    oldestUnpaidAgeDays: number
  }
  generatedAtUtc: string
}

export interface ShiftReportRow {
  shiftId: string; businessDate: string; accountId: string; accountName: string
  storeId: string; storeNameAr: string; currency: string
  cashierUserId: string; cashierName?: string | null
  status: string; statusLabelAr: string; openingFoundText: string
  expectedClosingText?: string | null; countedLeftText?: string | null
  varianceText?: string | null; varianceKind: string; varianceLabelAr: string
  movementNetText: string; movementCount: number
  closedWithoutCount: boolean; forgottenClose: boolean; openAgeDays: number
  handedOverToUserId?: string | null; handedOverToName?: string | null
  nextShiftId?: string | null; nextOpeningFoundText?: string | null
  handoverDifferenceText?: string | null; handoverChainBreak: boolean
  previousLeftText?: string | null; openingDifferenceText?: string | null
  openingChainBreak: boolean; closeReason?: string | null; reviewNote?: string | null
  reviewed: boolean; openedAtUtc: string; closedAtUtc?: string | null
  actions: R14Action[]
}
export interface ShiftEmployeePattern {
  cashierUserId: string; cashierName?: string | null; shiftCount: number; closedCount: number
  shortageCount: number; shortageTotalText: string; surplusCount: number; surplusTotalText: string
  netVarianceText: string; closedWithoutCountCount: number; forgottenCloseCount: number
  handoverBreakCount: number; averageVarianceText?: string | null
}
export interface ShiftsReport {
  from: string; to: string; timeZoneId: string; businessDate: string
  items: ShiftReportRow[]; page: number; pageSize: number; totalCount: number
  totals: {
    shiftCount: number; openCount: number; closedCount: number; reviewedCount: number
    closedWithoutCountCount: number; forgottenCloseCount: number
    shortageCount: number; shortageTotalText: string; surplusCount: number; surplusTotalText: string
    netVarianceText: string; expectedClosingTotalText: string; countedLeftTotalText: string
    handoverBreakCount: number; movementNetText: string
  }
  byEmployee: ShiftEmployeePattern[]; includeEmployee: boolean; generatedAtUtc: string
}
