import type { BackendPagedResult } from '@/common/types/grid.types'
import type { InventoryStockDetail, StockIdentity } from '@/modules/inventory'
import type { PackagingSnapshot } from '@/modules/products-catalog'

export type SaleTenderMethod = 'CashDrawer' | 'InstaPay' | 'Wallet' | 'Credit'
export type SaleDocumentStatus = 'Draft' | 'Failed' | 'Posted'
export type ReturnDisposition = 'Available' | 'Quarantine' | 'Rejected'

export interface ProductReference {
  id: string
  nameAr: string
  nameEn?: string | null
  lifecycle: string
  unitEvidenceStatus: string
  unitEvidenceMessage: string
  primaryIdentifier?: string | null
  identifierCount: number
  hasAmbiguousIdentifier: boolean
}

export interface ProductSalePrice {
  id: string
  productId: string
  unitDefinitionId: string
  unitNameAr: string
  priceText: string
  currency: string
  status: string
  effectiveFromUtc: string
  effectiveToUtc?: string | null
  createdByUserId?: string | null
  createdAtUtc: string
  concurrencyToken: number
}

export interface PosProductSearchResponse {
  product: ProductReference
  approvedPackaging?: PackagingSnapshot | null
  prices: ProductSalePrice[]
  stock: InventoryStockDetail
}

export interface PosStoreOption {
  id: string
  code: string
  nameAr: string
  isPrimary?: boolean
}

export interface PosContextResponse {
  storeLocationId?: string | null
  storeCode: string
  storeNameAr: string
  status: 'READY' | 'BLOCKED' | 'SELECT_STORE' | string
  message: string
  availableStores?: PosStoreOption[]
}

export interface ProductIdentifierMatch {
  productId: string
  nameAr: string
  nameEn?: string | null
  lifecycle: string
  kind: string
  rawValue: string
  legacySourceId?: string | null
}

export interface ProductSaleResolution {
  outcome: 'NO_MATCH' | 'SINGLE_MATCH' | 'AMBIGUOUS_MATCHES' | string
  normalizedValue: string
  matches: ProductIdentifierMatch[]
}

export interface CheckoutLineRequest {
  productId: string
  unitDefinitionId: string
  quantityText: string
  stockIdentityId?: string | null
  priceId?: string | null
  discountKind?: 'Fixed' | 'Percentage' | null
  discountValueText?: string | null
  discountReason?: string | null
  priceOverrideText?: string | null
  priceOverrideReason?: string | null
}

export interface SaleSettlementAllocation {
  method: SaleTenderMethod
  amountText: string
  accountId?: string | null
  operatorReference?: string | null
  feeOverrideText?: string | null
  feeOverrideReason?: string | null
  acceptCustomerFee?: boolean
  feeAmountText?: string
  customerFeeAmountText?: string
  pharmacyFeeAmountText?: string
  feePolicySnapshot?: string
}

export interface CheckoutAccountOption { id: string; type: string; name: string; externalReferenceMasked?: string | null; isDefault: boolean; paymentFeeMode?: 'None' | 'Fixed' | 'Percentage'; paymentFeeValueText?: string; paymentFeeMinimumText?: string | null; paymentFeeMaximumText?: string | null; paymentFeeBearer?: 'Pharmacy' | 'Customer'; allowCustomerFee?: boolean }
export interface CheckoutFinancialContext { accounts: CheckoutAccountOption[]; currency: string; policy: string }

export interface CheckoutRequest {
  storeLocationId: string
  customerId?: string | null
  idempotencyKey: string
  notes?: string | null
  cashReceivedText?: string | null
  invoiceDiscountKind?: 'Fixed' | 'Percentage' | null
  invoiceDiscountValueText?: string | null
  invoiceDiscountReason?: string | null
  lines: CheckoutLineRequest[]
  allocations?: SaleSettlementAllocation[]
}

export interface SaleLineResponse {
  id: string
  lineNumber: number
  productId: string
  productNameAr: string
  unitDefinitionId: string
  unitNameAr: string
  stockIdentityId: string
  quantityText: string
  exactQuantityNumerator: string
  exactQuantityDenominator: string
  unitPriceText: string
  lineTotalText: string
  packagingDefinitionId: string
  packagingVersionNumber: number
  inventoryMovementId?: string | null
  originalUnitPriceText?: string | null
  grossAmountText?: string | null
  lineDiscountAmountText?: string | null
  invoiceDiscountAmountText?: string | null
  discountReason?: string | null
  isPriceOverride?: boolean
  priceOverrideReason?: string | null
}

export interface SaleCheckoutResponse {
  id: string
  documentNumber: number
  storeLocationId: string
  customerId?: string | null
  status: SaleDocumentStatus
  totalText: string
  currency: string
  lines: SaleLineResponse[]
  allocations: SaleSettlementAllocation[]
  financialMovementIds: string[]
  receivableId?: string | null
  inventoryStatus: string
  financialStatus: string
  changeText: string
  receiptSnapshotJson: string
  receiptAvailable: boolean
  recoveryKey: string
  postedAtUtc: string
  subtotalText?: string | null
  lineDiscountTotalText?: string | null
  invoiceDiscountAmountText?: string | null
  invoiceDiscountReason?: string | null
}

export interface SaleSummaryResponse {
  id: string
  documentNumber: number
  storeLocationId: string
  customerId?: string | null
  status: SaleDocumentStatus
  totalText: string
  createdAtUtc: string
  lineCount: number
}

export interface SaleDetailResponse {
  sale: SaleCheckoutResponse
  receiptSnapshotJson: string
}

export interface ReturnEligibilityLineResponse {
  saleLineId: string
  productId: string
  productNameAr: string
  soldQuantityText: string
  returnedQuantityText: string
  remainingQuantityText: string
  unitPriceText: string
  maximumRefundText: string
}

export interface ReturnEligibilityResponse {
  saleId: string
  totalText: string
  lines: ReturnEligibilityLineResponse[]
}

export interface CreateSalesReturnRequest {
  originalSaleId: string
  idempotencyKey: string
  reason: string
  lines: { originalSaleLineId: string; quantityText: string; disposition: ReturnDisposition; refundAmountText?: string | null; noRefund: boolean }[]
  refundMethod?: SaleTenderMethod | null
  refundAccountId?: string | null
}

export interface PosRecoveryStatusResponse {
  status: 'POSTED' | 'PROCESSING' | 'ESCALATION_REQUIRED' | 'REJECTED' | 'ABANDONED' | 'NOT_OBSERVED' | string
  recoveryKey: string
  message: string
  sale?: SaleCheckoutResponse | null
}

export type SalesPage = BackendPagedResult<SaleSummaryResponse>

export interface LegacySalesSummary {
  readonly id: string; readonly documentKind: 'Sale' | 'SalesReturn' | string; readonly sourceTable: string; readonly sourceRecordId: string
  readonly sourceDocumentNumber: string | null; readonly displayDate: string | null; readonly dateBasis: string; readonly customerAttribution: string
  readonly customerNameAr: string | null; readonly storeNameAr: string | null; readonly cashierNameAr: string | null; readonly historicalStatus: string; readonly displayTotal: string
  readonly lineCount: number; readonly exceptionCount: number; readonly originalSaleDocumentId: string | null; readonly sourceReference: string
}
export interface LegacySalesLine {
  readonly sourceRecordId: string; readonly productNameAr: string | null; readonly productCode: string | null; readonly quantity: string | null
  readonly unit: string | null; readonly unitConversion: string | null; readonly unitPrice: string | null; readonly lineTotal: string | null
  readonly discount: string | null; readonly expiry: string | null; readonly originalSaleDocumentId: string | null; readonly originalSaleSourceId: string | null
  readonly evidence: Readonly<Record<string, string | null>>; readonly reviewReasons: readonly string[]
}
export interface LegacySalesDetail extends Omit<LegacySalesSummary, 'lineCount' | 'exceptionCount' | 'sourceReference'> {
  readonly sourceInsertedAt: string | null; readonly cashierNameAr: string | null; readonly insertActorNameAr: string | null
  readonly evidence: Readonly<Record<string, string | null>>; readonly reviewReasons: readonly string[]; readonly originalSaleDocumentId: string | null
  readonly lines: readonly LegacySalesLine[]
}
export type LegacySalesPage = BackendPagedResult<LegacySalesSummary>
export type PosProductPage = BackendPagedResult<PosProductSearchResponse>
export type StockSelection = StockIdentity
