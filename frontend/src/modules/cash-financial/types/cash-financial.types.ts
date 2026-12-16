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
