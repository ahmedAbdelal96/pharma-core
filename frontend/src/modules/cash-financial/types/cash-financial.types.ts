export type FinancialAccountType = 'CashDrawer' | 'Safe' | 'InstaPay' | 'VodafoneCash' | 'Wallet' | 'BankAccount' | 'CardSettlement' | 'Other'
export type PaymentFeeMode = 'None' | 'Fixed' | 'Percentage'
export type PaymentFeeBearer = 'Pharmacy' | 'Customer'
export type FinancialCategoryKind = 'Expense' | 'OtherIncome'
export type FinancialDocumentKind = 'Expense' | 'OtherIncome'
export type FinancialDocumentStatus = 'Draft' | 'Posted' | 'Reversed'
export interface FinancialCategory { id: string; kind: FinancialCategoryKind; code?: string | null; nameAr: string; description?: string | null; isActive: boolean; isSystem: boolean; isOperatingResult: boolean; sortOrder: number }
export interface CreateFinancialCategoryRequest { kind: FinancialCategoryKind; code?: string | null; nameAr: string; description?: string | null; isOperatingResult: boolean; sortOrder: number }
export interface UpdateFinancialCategoryRequest { nameAr: string; description?: string | null; isActive: boolean; isOperatingResult: boolean; sortOrder: number }
export interface FinancialDocument { id: string; documentNumber: string; kind: FinancialDocumentKind; categoryId: string; categoryNameAr: string; accountId: string; accountName: string; businessDate: string; amountText: string; description: string | null; beneficiary: string | null; employeeId: string | null; supportingDocumentReference: string | null; status: FinancialDocumentStatus; movementId: string | null; reversalMovementId: string | null; idempotencyKey: string; createdByUserId: string; postedByUserId: string | null; createdAtUtc: string; postedAtUtc: string | null; reversalReason: string | null }
export interface CreateFinancialDocumentRequest { kind: FinancialDocumentKind; categoryId: string; accountId: string; businessDate: string; amountText: string; description?: string | null; beneficiary?: string | null; employeeId?: string | null; supportingDocumentReference?: string | null; idempotencyKey: string; postImmediately?: boolean }
export interface UpdateFinancialDocumentRequest { categoryId: string; accountId: string; businessDate: string; amountText: string; description?: string | null; beneficiary?: string | null; employeeId?: string | null; supportingDocumentReference?: string | null }
export type RecurringExpenseCadence = 'Monthly' | 'Weekly'
export interface RecurringExpense { id: string; name: string; categoryId: string; categoryNameAr: string; suggestedAccountId: string | null; expectedAmountText: string | null; cadence: RecurringExpenseCadence; dueDay: number; startsOn: string; endsOn: string | null; isActive: boolean }
export interface RecurringExpenseOccurrence { id: string; definitionId: string; definitionName: string; periodKey: string; dueDate: string; status: 'Due' | 'DraftCreated'; financialDocumentId: string | null; expectedAmountText: string | null }

export interface CheckoutFinancialContext {
  accounts: FinancialAccount[]
  currency: string
  policy: string
}

export interface FinancialAccount {
  id: string
  storeLocationId: string
  type: FinancialAccountType
  name: string
  externalReferenceMasked: string | null
  currency: string
  isActive: boolean
  isDefault: boolean
  requireCashierShift: boolean
  paymentFeeMode: PaymentFeeMode
  paymentFeeValueText: string
  paymentFeeMinimumText: string | null
  paymentFeeMaximumText: string | null
  paymentFeeBearer: PaymentFeeBearer
  allowCustomerFee: boolean
  assignedUserId: string | null
  balanceText: string
  updatedAtUtc: string
  concurrencyToken: number
}

export interface CreateFinancialAccountRequest {
  storeLocationId: string
  type: FinancialAccountType
  name: string
  externalReferenceMasked?: string | null
  isDefault?: boolean
  requireCashierShift?: boolean
  paymentFeeMode?: PaymentFeeMode
  paymentFeeValueText?: string
  paymentFeeMinimumText?: string | null
  paymentFeeMaximumText?: string | null
  paymentFeeBearer?: PaymentFeeBearer
  allowCustomerFee?: boolean
  assignedUserId?: string | null
}

export interface UpdateFinancialAccountRequest {
  name: string
  isActive?: boolean | null
  isDefault?: boolean | null
  requireCashierShift?: boolean | null
  paymentFeeMode?: PaymentFeeMode | null
  paymentFeeValueText?: string | null
  paymentFeeMinimumText?: string | null
  paymentFeeMaximumText?: string | null
  paymentFeeBearer?: PaymentFeeBearer | null
  allowCustomerFee?: boolean | null
  assignedUserId?: string | null
  concurrencyToken: number
}

export interface AccountMovement {
  id: string
  accountId: string
  movementType: string
  amountText: string
  sourceModule: string
  sourceDocumentId: string
  sourceLineId: string | null
  externalReconciliationStatus: string
  createdAtUtc: string
  businessDate: string | null
  classificationCode: string | null
  actorDisplayName: string | null
  reason?: string | null
  reversesMovementId?: string | null
  transferGroupId?: string | null
}
export interface FinancialAccountStatement { accountId: string; accountName: string; from: string; to: string; openingBalanceText: string; incomingText: string; outgoingText: string; closingBalanceText: string; movementCount: number; items: readonly AccountMovement[]; page: number; pageSize: number; totalCount: number; totalPages: number }
export interface CashierShift { id: string; accountId: string; accountName: string; cashierUserId: string; cashierDisplayName: string; businessDate: string; openingCountText: string; expectedClosingText?: string | null; countedClosingText: string | null; varianceText?: string | null; status: 'Open' | 'Closed' | 'ClosedWithoutCount' | 'NeedsReview' | 'Reviewed'; closedWithoutCount?: boolean; closedByUserId?: string | null; closeReason: string | null; reviewNote?: string | null; handedOverToUserId?: string | null; openedAtUtc: string; closedAtUtc: string | null }
export type CustomerBalanceDirection = 'Owes' | 'Credit' | 'Settled'
/** signedBalanceText موجب = العميل عليه، سالب = العميل له، صفر = خالص. كل المبالغ نصوص عشرية دقيقة. */
export interface CustomerBalance { customerId: string; customerNameAr?: string | null; signedBalanceText: string; direction: CustomerBalanceDirection; owedAmountText: string; creditAmountText: string; creditLimitText: string | null }
export interface ShiftCashierOption { userId: string; displayName: string }

export type CashOperation = 'Deposit' | 'Withdrawal' | 'Expense' | 'OtherIncome' | 'Transfer' | 'OwnerContribution' | 'OwnerWithdrawal'
export interface CashMovementRequest { accountId: string; destinationAccountId?: string | null; operation: CashOperation; amountText: string; reason: string; idempotencyKey: string; operatorReference?: string | null }
/** signedBalanceText موجب = علينا للمورد، سالب = لينا عند المورد، صفر = خالص. maxPayableLimit فاضي = مفيش حد. */
export interface SupplierStatement { supplierId: string; supplierNameAr: string; signedBalanceText: string; totalDueText: string; creditDueText: string; maxPayableLimit: string | null; totalItemCount: number; page: number; pageSize: number; items: { id: string; supplierId: string; sourceDocumentId: string; invoiceNumber: string | null; invoiceDate: string | null; originalAmountText: string; outstandingAmountText: string; createdAtUtc: string }[] }
export type OpeningTarget = 'CashAccount' | 'Customer' | 'Supplier'
export interface FinancialOpeningBalance { id: string; targetType: OpeningTarget; targetId: string; amountText: string; effectiveDate: string; reason: string; sourceEvidenceIds: string[]; status: 'PendingApproval' | 'Approved' | 'Rejected'; createdByUserId: string; approvedByUserId: string | null; createdAtUtc: string; approvedAtUtc: string | null; reviewNote: string | null }
export interface CreateOpeningBalanceRequest { targetType: OpeningTarget; targetId: string; amountText: string; effectiveDate: string; reason: string; idempotencyKey: string; sourceEvidenceIds?: string[] }
export interface CashReconciliationRequest { accountId: string; businessDate: string; countedBalanceText: string; reason: string }
export interface CashReconciliationResponse { id: string; accountId: string; businessDate: string; bookBalanceText: string; countedBalanceText: string; varianceText: string; status: string; reason: string; actorUserId: string; createdAtUtc: string }

export interface LegacyFinancialEvidence {
  id: string
  sourceTable: string
  sourceRecordId: string
  evidenceKind: string
  classificationStatus: string
  reviewStatus: string
  sourceDateText: string | null
  amountText: string | null
  customerId: string | null
  customerNameAr: string | null
  supplierId: string | null
  supplierNameAr: string | null
  actorNameAr: string | null
  relationshipCount: number
  reviewNote: string | null
}

export interface LegacyFinancialEvidenceDetail extends LegacyFinancialEvidence {
  sourceFields: Record<string, string | null>
  relationships: { relationshipKind: string; relatedSourceTable: string; relatedSourceRecordId: string; targetDocumentId: string | null; targetLineId: string | null; resolutionStatus: string; referenceField: string }[]
  importedAtUtc: string
}

export interface ReviewLegacyFinancialEvidenceRequest { reviewNote: string }
