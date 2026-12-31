export interface R16Action { kind: string; labelAr: string; path: string }

export interface EmployeeActivityRow {
  actorKey: string; actorUserId: string | null; employeeId: string | null
  displayName: string | null; username: string | null; employeeNameAr: string | null
  employeeCode: string | null; linkStatus: string; linkStatusLabelAr: string
  accountStatus: string | null; employmentStatus: string | null; lastActivityUtc: string | null
  salesInvoiceCount: number; salesLineCount: number; grossProductText: string
  discountText: string; productNetText: string; serviceIncomeText: string; invoiceTotalText: string
  returnCount: number; returnLineCount: number; returnsCommercialKnownText: string
  returnsUnknownLineCount: number; returnRefundText: string | null
  returnsOthersCount: number; returnsWithoutInvoiceCount: number
  discountInvoiceCount: number; overrideLineCount: number; overrideDeltaText: string
  maxInvoiceDiscountPercentText: string | null; currentLimitPercentText: string | null
  currentLimitAmountText: string | null; invoicesOverCurrentLimit: number | null
  heldSalesCreatedCount: number; heldSalesStillHeldCount: number
  heldSalesCompletedCount: number; heldSalesCancelledCount: number
  purchasePostedCount: number; purchasePostedValueText: string | null
  purchaseHeldNowCount: number; purchaseHeldNowValueText: string | null
  purchaseReturnPostedCount: number; purchaseReturnUnresolvedCount: number
  stocktakeItemCount: number; stocktakeShortageCount: number; stocktakeOverageCount: number
  stocktakeZeroCount: number; stocktakeKnownNetVarianceValueText: string | null
  stocktakeUnknownValueCount: number | null
  adjustmentMovementCount: number; lossMovementCount: number
  knownLossValueText: string | null; unknownLossCount: number | null
  priceChangeCount: number; priceBulkBatchCount: number; labelQueuedCount: number
  labelPrintedCount: number; labelPrintedQuantity: number
  collectionsCount: number; collectionsNetText: string | null
  supplierPaymentsCount: number; supplierPaymentsNetText: string | null
  expensesPostedCount: number; expensesNetText: string | null
  otherIncomePostedCount: number; otherIncomeNetText: string | null
  salaryDocumentsCount: number; salaryDocumentsText: string | null
  shiftCount: number; shiftVarianceCount: number; shiftVarianceNetText: string | null
  shiftShortageText: string | null; shiftSurplusText: string | null
  forgottenShiftCount: number; closedWithoutCountCount: number
  duplicateMergeCount: number; deniedCount: number; auditExceptionCount: number
  actions: R16Action[]
}

export interface EmployeeActivityTotals {
  actorCount: number; linkedCount: number; unlinkedCount: number; unassignedCount: number
  salesInvoiceCount: number; salesLineCount: number; grossProductText: string
  discountText: string; productNetText: string; serviceIncomeText: string; invoiceTotalText: string
  returnCount: number; returnLineCount: number; returnsCommercialKnownText: string
  returnsUnknownLineCount: number; returnRefundText: string | null
  returnsOthersCount: number; returnsWithoutInvoiceCount: number
  netProductAfterReturnsKnownText: string
  discountInvoiceCount: number; overrideLineCount: number; overrideDeltaText: string
  invoicesOverCurrentLimit: number | null
  heldSalesCreatedCount: number; heldSalesStillHeldCount: number
  purchasePostedCount: number; purchasePostedValueText: string | null
  purchaseHeldNowCount: number; purchaseHeldNowValueText: string | null
  purchaseReturnPostedCount: number; purchaseReturnUnresolvedCount: number
  stocktakeItemCount: number; stocktakeShortageCount: number; stocktakeOverageCount: number
  stocktakeKnownNetVarianceValueText: string | null; stocktakeUnknownValueCount: number | null
  adjustmentMovementCount: number; lossMovementCount: number
  knownLossValueText: string | null; unknownLossCount: number | null
  priceChangeCount: number; labelQueuedCount: number; labelPrintedCount: number
  collectionsCount: number; collectionsNetText: string | null
  supplierPaymentsCount: number; supplierPaymentsNetText: string | null
  expensesPostedCount: number; expensesNetText: string | null
  salaryDocumentsCount: number; salaryDocumentsText: string | null
  shiftCount: number; shiftVarianceCount: number; shiftVarianceNetText: string | null
  forgottenShiftCount: number; closedWithoutCountCount: number
  duplicateMergeCount: number; deniedCount: number; auditExceptionCount: number
  undatedCashMovementCount: number; otherCurrencyCashMovementCount: number
}

export interface EmployeeActivityReport {
  from: string; to: string; timeZoneId: string; businessDate: string; basisLabelAr: string
  items: EmployeeActivityRow[]; page: number; pageSize: number; totalCount: number
  totals: EmployeeActivityTotals; pageTotals: EmployeeActivityTotals
  includeIdentity: boolean; includeCost: boolean; includeFinancial: boolean
  includeSalary: boolean; generatedAtUtc: string
}

export interface AuditExceptionRow {
  id: string; occurredAtUtc: string; businessDate: string
  actorUserId: string | null; employeeId: string | null; actorName: string | null
  employeeNameAr: string | null; linkStatus: string; linkStatusLabelAr: string
  eventType: string; module: string; moduleLabelAr: string
  action: string; actionLabelAr: string; result: string; resultLabelAr: string
  isException: boolean; isSensitive: boolean
  resourceType: string | null; resourceId: string | null; reason: string | null
  beforeSummaryAr: string | null; afterSummaryAr: string | null; changeSummaryAr: string | null
  actions: R16Action[]
}

export interface AuditSummaryBucket { key: string; labelAr: string; count: number }

export interface AuditExceptionsReport {
  from: string; to: string; timeZoneId: string; businessDate: string; basisLabelAr: string
  items: AuditExceptionRow[]; page: number; pageSize: number; totalCount: number
  totals: {
    eventCount: number; exceptionCount: number; deniedCount: number; conflictCount: number
    failedCount: number; sensitiveCount: number; actorCount: number; unassignedCount: number
  }
  byActor: AuditSummaryBucket[]; byAction: AuditSummaryBucket[]
  byModule: AuditSummaryBucket[]; byResult: AuditSummaryBucket[]
  includeIdentity: boolean; generatedAtUtc: string
}

export interface DataQualityRow {
  rowKey: string; section: string; sectionLabelAr: string
  entityType: string; entityTypeLabelAr: string
  status: string; statusLabelAr: string; severity: string; severityLabelAr: string
  titleAr: string; detailAr: string
  leftId: string | null; leftName: string | null; leftCode: string | null
  rightId: string | null; rightName: string | null; rightCode: string | null
  score: number | null; signalsAr: string[]
  count: number | null; denominator: number | null; percentText: string | null
  occurredAtUtc: string | null; actorName: string | null; actions: R16Action[]
}

export interface DataQualityReport {
  from: string; to: string; timeZoneId: string; businessDate: string; basisLabelAr: string
  items: DataQualityRow[]; page: number; pageSize: number; totalCount: number
  totals: {
    rowCount: number; duplicateCandidateCount: number; duplicateBlockedLegacyCount: number
    duplicateMergedCount: number; catalogIssueCount: number; catalogCriticalCount: number
    catalogProductCount: number; migrationEvidenceCount: number
    migrationNeedsReviewCount: number; migrationUnknownCount: number
    legacySalesEvidenceCount: number; legacyPurchaseEvidenceCount: number
    legacyFinancialEvidenceCount: number; hasCurrentBaseline: boolean
    latestRefreshStatus: string | null; lastSuccessfulRefreshUtc: string | null
  }
  includeProductIdentity: boolean; includeCustomerIdentity: boolean
  includeSupplierIdentity: boolean; includeMigration: boolean
  includeEmployeeIdentity: boolean; generatedAtUtc: string
}
