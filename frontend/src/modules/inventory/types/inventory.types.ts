import type { BackendPagedResult } from '@/common/types/grid.types'
import type { PackagingSnapshot } from '@/modules/products-catalog'

export type ProductLifecycle = 'Draft' | 'Active' | 'Retired'
export interface InventoryShortageItem { id: string; kind: 'Automatic' | 'Manual'; productId: string; productNameAr: string; storeId: string; storeNameAr: string; unitDefinitionId: string; unitNameAr: string; status: string; stockStatus: string; sellableQuantityText?: string | null; minimumQuantityText?: string | null; targetQuantityText?: string | null; suggestedQuantityText?: string | null; requestedQuantityText?: string | null; remainingQuantityText?: string | null; preferredSupplierId?: string | null; preferredSupplierName?: string | null; notes?: string | null; source?: 'Manual' | 'Pos' | null; createdAtUtc?: string | null; purchaseDocumentId?: string | null }
export interface InventoryShortagesPage { items: InventoryShortageItem[]; page: number; pageSize: number; totalCount: number; automaticCount: number; manualCount: number; asOfUtc: string }
export interface SetMinimumStockRequest { productId: string; storeId: string; unitDefinitionId: string; minimumQuantityText: string; targetQuantityText?: string | null }
export interface CreateInventoryShortageRequest { productId: string; storeId: string; unitDefinitionId: string; requestedQuantityText: string; preferredSupplierId?: string | null; notes?: string | null; idempotencyKey: string }
export interface MinimumStock { id: string; productId: string; productNameAr: string; storeId: string; storeNameAr: string; unitDefinitionId: string; unitNameAr: string; minimumQuantityText: string; targetQuantityText?: string | null; updatedAtUtc: string }
export interface InventoryShortageMutationResponse { item: InventoryShortageItem; alreadyPending: boolean }
export type UnitEvidenceStatus = 'Unresolved' | 'Approved'

export type StoreLocationLifecycle = 'Draft' | 'Active' | 'Inactive' | 'Unknown'

export interface StoreLocation {
  id: string
  code: string
  nameAr: string
  nameEn?: string | null
  lifecycle: StoreLocationLifecycle
  isPrimary: boolean
  legacySourceSystem?: string | null
  legacySourceTable?: string | null
  legacySourceId?: string | null
  legacyActiveRaw?: string | null
  createdAtUtc: string
  updatedAtUtc: string
  concurrencyToken: number
}

export interface QueryStoreLocationsParams {
  page?: number
  pageSize?: number
  search?: string
  lifecycle?: StoreLocationLifecycle
}

export interface CreateStoreLocationDraftRequest {
  code: string
  nameAr: string
  nameEn?: string | null
  legacySourceSystem?: string | null
  legacySourceTable?: string | null
  legacySourceId?: string | null
  legacyActiveRaw?: string | null
}

export interface ApproveWorkflowRequest {
  concurrencyToken: number
  reason: string
}

export type BatchIdentityStatus = 'Verified' | 'Absent' | 'Unknown' | 'NotSupplied' | 'ExpiryOnly'

export type InventoryStockStatus =
  | 'NotEstablished'
  | 'EstablishedZero'
  | 'Available'
  | 'UnresolvedUnit'
  | 'UnresolvedStore'
  | 'BlockedPendingApproval'

export interface StockIdentity {
  id: string
  catalogProductId: string
  storeLocationId: string
  unitDefinitionId: string
  expiryDate?: string | null
  batchIdentityStatus: BatchIdentityStatus
  batchReference?: string | null
  legacyCounterId?: number | null
  provenance: string
  sourceIdentityKey?: string | null
  legacySourceSystem?: string | null
  legacySourceTable?: string | null
  legacySourceId?: string | null
  stockStatus: InventoryStockStatus | string
  quantity: string | null
  evidenceSource: string
  asOfUtc?: string | null
  concurrencyToken: number
  exactQuantityNumerator?: string | null
  exactQuantityDenominator?: string | null
  quantityDecimal?: string | null
  quantityDisplay?: string | null
}

export interface QueryStockIdentitiesParams {
  page?: number
  pageSize?: number
  productId?: string
  storeLocationId?: string
  batchIdentityStatus?: BatchIdentityStatus
  expiryFilter?: string
  expiringWithinDays?: number
}

export interface CreateStockIdentityRequest {
  catalogProductId: string
  storeLocationId: string
  unitDefinitionId: string
  provenance?: string
  expiryDate?: string | null
  batchIdentityStatus?: BatchIdentityStatus
  batchReference?: string | null
  legacyCounterId?: number | null
  legacySourceSystem?: string | null
  legacySourceTable?: string | null
  legacySourceId?: string | null
}

export type OpeningSourceType = 'ManualModern' | 'LegacySnapshot' | 'ReconstructedHistory'
export type OpeningBaselineStatus = 'Draft' | 'Validated' | 'Approved' | 'Activated' | 'Rejected' | 'Blocked'
export type ReconciliationStatus = 'NotReviewed' | 'Pending' | 'Matched' | 'Discrepant' | 'Rejected' | 'PreservedOnly'

export interface OpeningBaseline {
  id: string
  stockIdentityId: string
  unitDefinitionId: string
  sourceType: OpeningSourceType
  status: OpeningBaselineStatus
  reconciliationStatus: ReconciliationStatus
  rawQuantityText: string
  normalizedQuantity?: string | null
  sourceSystem?: string | null
  sourceTable?: string | null
  sourceRecordId?: string | null
  sourceSnapshotReference?: string | null
  sourceSnapshotAtUtc?: string | null
  mappingVersion: string
  idempotencyKey: string
  decisionCodes: string[]
  reason?: string | null
  createdAtUtc: string
  updatedAtUtc: string
  approvedAtUtc?: string | null
  concurrencyToken: number
  exactQuantityNumerator?: string | null
  exactQuantityDenominator?: string | null
  normalizedQuantityDecimal?: string | null
}

export interface QueryOpeningBaselinesParams {
  page?: number
  pageSize?: number
  stockIdentityId?: string
  status?: OpeningBaselineStatus
  reconciliationStatus?: ReconciliationStatus
}

export interface CreateOpeningBaselineRequest {
  stockIdentityId: string
  unitDefinitionId: string
  sourceType: OpeningSourceType
  rawQuantityText: string
  mappingVersion: string
  idempotencyKey: string
  sourceSystem?: string | null
  sourceTable?: string | null
  sourceRecordId?: string | null
  sourceSnapshotReference?: string | null
  sourceSnapshotAtUtc?: string | null
  reason?: string | null
}

export type StockMovementType =
  | 'Opening'
  | 'Receipt'
  | 'Sale'
  | 'PurchaseReturn'
  | 'SalesReturn'
  | 'Adjustment'
  | 'TransferOut'
  | 'TransferIn'

export type StockMovementState =
  | 'Intent'
  | 'Validated'
  | 'Posted'
  | 'Rejected'
  | 'Conflict'
  | 'Reversed'

export type ReturnStockDisposition = 'Available' | 'Quarantine' | 'Rejected'
export type InventoryLossReason = 'ExpiryWriteOff' | 'DamageWriteOff' | 'DestructionWriteOff' | 'ShortageWriteOff' | 'OtherAuthorizedLoss' | 'CountCorrection'

export interface StockMovement {
  id: string
  stockIdentityId: string
  catalogProductId: string
  storeLocationId: string
  unitDefinitionId: string
  quantity?: string | null
  movementType: StockMovementType
  state: StockMovementState
  sourceModule: string
  sourceDocumentId: string
  sourceLineId?: string | null
  postingVersion: number
  idempotencyKey: string
  reason?: string | null
  correlationId?: string | null
  effectiveAtUtc: string
  createdAtUtc: string
  postedAtUtc?: string | null
  exactQuantityNumerator?: string | null
  exactQuantityDenominator?: string | null
  packagingDefinitionId?: string | null
  packagingVersionNumber?: number | null
  conversionOutcome?: string | null
  reversalOfMovementId?: string | null
  quantityDecimal?: string | null
  quantityDisplay?: string | null
  requestedQuantityText?: string | null
  returnOfMovementId?: string | null
  transferId?: string | null
  pairedMovementId?: string | null
  reversalOfTransferId?: string | null
  lossReason?: InventoryLossReason | null
}

export interface QueryStockMovementsParams {
  page?: number
  pageSize?: number
  stockIdentityId?: string
  storeLocationId?: string
  movementType?: StockMovementType
  state?: StockMovementState
  fromUtc?: string
  toUtc?: string
}

export interface PostStockMovementRequest {
  stockIdentityId: string
  unitDefinitionId: string
  movementType: StockMovementType
  quantityText: string
  sourceModule: string
  sourceDocumentId: string
  sourceLineId?: string | null
  postingVersion?: number
  idempotencyKey: string
  reason?: string | null
  returnDisposition?: ReturnStockDisposition
  lossReason?: InventoryLossReason | null
  originalMovementId?: string | null
  originalSourceLineId?: string | null
}

export interface ReverseStockMovementRequest {
  reason: string
  idempotencyKey: string
}

export interface PostInventoryTransferRequest {
  sourceStockIdentityId: string
  destinationStockIdentityId?: string
  destinationStoreLocationId?: string
  unitDefinitionId: string
  quantityText: string
  sourceModule: string
  sourceDocumentId: string
  reason?: string | null
  idempotencyKey: string
}

export type StockCountSessionStatus =
  | 'Draft'
  | 'InProgress'
  | 'Review'
  | 'Approved'
  | 'Posted'
  | 'Cancelled'
  | 'Blocked'

export interface StockCountLine {
  id: string
  stockIdentityId: string
  countedQuantityText: string
  countedQuantity?: string | null
  expectedQuantity?: string | null
  varianceQuantity?: string | null
  reviewState?: string | null
  exactCountedQuantityNumerator?: string | null
  exactCountedQuantityDenominator?: string | null
  exactExpectedQuantityNumerator?: string | null
  exactExpectedQuantityDenominator?: string | null
  exactVarianceQuantityNumerator?: string | null
  exactVarianceQuantityDenominator?: string | null
  countedQuantityDecimal?: string | null
  expectedQuantityDecimal?: string | null
  varianceQuantityDecimal?: string | null
}

export interface StockCountSession {
  id: string
  storeLocationId: string
  status: StockCountSessionStatus
  scopeReference?: string | null
  expectedAsOfUtc?: string | null
  reason?: string | null
  lines: StockCountLine[]
  createdAtUtc: string
  updatedAtUtc: string
  concurrencyToken: number
  lineCount: number
  linesPage: number
  linesPageSize: number
  linesTotalPages: number
}

export interface QueryStockCountSessionsParams {
  page?: number
  pageSize?: number
  storeLocationId?: string
  status?: StockCountSessionStatus
  linePage?: number
  linePageSize?: number
}

export interface QueryStockCountLinesParams {
  page?: number
  pageSize?: number
}

export interface CreateStockCountSessionRequest {
  storeLocationId: string
  scopeReference?: string | null
  expectedAsOfUtc?: string | null
  reason?: string | null
}

export interface AddStockCountLineRequest {
  stockIdentityId: string
  countedQuantityText: string
}

export interface InventoryDecisionGate {
  code: string
  status: string
  message: string
}

export interface InventoryReconciliation {
  draftBaselines: number
  blockedBaselines: number
  approvedBaselines: number
  postedMovements: number
  pendingCountSessions: number
  decisionCodes: string[]
  status: string
  message: string
  activeModernStockPositions: number
  pendingOpeningEvidence: number
  countDiscrepancies: number
  unresolvedLegacyEvidence: number
  productionCutoverBlockers?: string[] | null
}

export interface InventoryStockItem {
  productId: string
  nameAr: string
  nameEn?: string | null
  lifecycle: ProductLifecycle
  primaryIdentifier?: string | null
  identifierCount: number
  hasAmbiguousIdentifier: boolean
  unitEvidenceStatus: UnitEvidenceStatus
  unitEvidenceMessage: string
  stockStatus: string
  quantity: string | null
  quantityUnit?: string | null
  storeScopeStatus: string
  evidenceSource: string
  unresolvedReasons: string[]
  storeLocationId?: string | null
  storeNameAr?: string | null
  stockIdentityId?: string | null
  expiryDate?: string | null
  batchIdentityStatus?: BatchIdentityStatus
  unitDefinitionId?: string | null
  asOfUtc?: string | null
  quantityDecimal?: string | null
  quantityDisplay?: string | null
  exactQuantityNumerator?: string | null
  exactQuantityDenominator?: string | null
}

export interface InventoryStockDetail {
  item: InventoryStockItem
  historyStatus: string
  historyMessage: string
  approvedPackaging?: PackagingSnapshot | null
  positions?: StockIdentity[] | null
  decisionGates?: InventoryDecisionGate[] | null
}

export interface QueryInventoryStockParams {
  page?: number
  pageSize?: number
  search?: string
  lifecycle?: ProductLifecycle
  storeLocationId?: string
}

export type InventoryStockPage = BackendPagedResult<InventoryStockItem>
export type StoreLocationPage = BackendPagedResult<StoreLocation>
export type StockIdentityPage = BackendPagedResult<StockIdentity>
export type OpeningBaselinePage = BackendPagedResult<OpeningBaseline>
export interface InventoryCostReviewRow { costLayerId: string; stockIdentityId: string; productId: string; productNameAr: string; storeId: string; storeNameAr: string; unitId: string; unitNameAr: string; exactQuantityNumerator: string; exactQuantityDenominator: string; remainingQuantityNumerator: string; remainingQuantityDenominator: string; expiryDate?: string | null; sourceDocumentId: string; sourceLineId?: string | null; costStatus: string; concurrencyToken: number; approvalEventCount: number }
export interface InventoryCostReviewPage { items: InventoryCostReviewRow[]; page: number; pageSize: number; totalCount: number }
export interface InventoryCostApprovalHistoryRow { id: string; costLayerId: string; productNameAr: string; storeNameAr: string; unitNameAr: string; exactQuantityNumerator: string; exactQuantityDenominator: string; amountText: string; status: string; actorName?: string | null; reason: string; sourceEvidenceReference: string; approvedAtUtc: string }
export interface InventoryCostApprovalHistoryPage { items: InventoryCostApprovalHistoryRow[]; page: number; pageSize: number; totalCount: number }
export interface ApproveOpeningCostRequest { concurrencyToken: number; acquisitionAmountText: string; reason: string; sourceEvidenceReference: string; idempotencyKey: string }
export interface BulkApproveOpeningCostRequest { items: { costLayerId: string; approval: ApproveOpeningCostRequest }[] }
export interface OpeningCostImportRow { rowNumber: number; costLayerId: string | null; productNameAr: string | null; acquisitionAmountText: string; reason: string; sourceEvidenceReference: string; idempotencyKey: string; concurrencyToken: number | null; isValid: boolean; errors: string[] }
export interface OpeningCostImportPreview { rows: OpeningCostImportRow[]; validCount: number; rejectedCount: number }
export type StockMovementPage = BackendPagedResult<StockMovement>
export type StockCountSessionPage = BackendPagedResult<StockCountSession>
