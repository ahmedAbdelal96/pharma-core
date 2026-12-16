export type FinancialAccountType = 'CashDrawer' | 'InstaPay' | 'Wallet'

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
  assignedUserId?: string | null
}

export interface UpdateFinancialAccountRequest {
  name: string
  isActive?: boolean | null
  isDefault?: boolean | null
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
}

export type CashOperation = 'Deposit' | 'Withdrawal' | 'Expense' | 'OtherIncome' | 'Transfer'
export interface CashMovementRequest { accountId: string; destinationAccountId?: string | null; operation: CashOperation; amountText: string; reason: string; idempotencyKey: string; operatorReference?: string | null }
export interface SupplierStatement { supplierId: string; supplierNameAr: string; totalDueText: string; creditDueText: string; items: { id: string; supplierId: string; sourceDocumentId: string; invoiceNumber: string | null; invoiceDate: string | null; originalAmountText: string; outstandingAmountText: string; createdAtUtc: string }[] }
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
