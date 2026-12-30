import type { BackendPagedResult } from '@/common/types/grid.types'
import type { InventoryStockDetail, StockIdentity } from '@/modules/inventory'
import type { PackagingSnapshot } from '@/modules/products-catalog'

export type SaleTenderMethod = 'CashDrawer' | 'InstaPay' | 'Wallet' | 'VodafoneCash' | 'Credit' | 'CustomerCredit'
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
  accountName?: string | null
}

export interface CheckoutAccountOption { id: string; type: string; name: string; externalReferenceMasked?: string | null; isDefault: boolean; paymentFeeMode?: 'None' | 'Fixed' | 'Percentage'; paymentFeeValueText?: string; paymentFeeMinimumText?: string | null; paymentFeeMaximumText?: string | null; paymentFeeBearer?: 'Pharmacy' | 'Customer'; allowCustomerFee?: boolean }
export interface CheckoutFinancialContext { accounts: CheckoutAccountOption[]; currency: string; policy: string }

export interface SaleAdditionalCharge {
  description: string
  amountText: string
}

export interface CheckoutRequest {
  storeLocationId: string
  customerId?: string | null
  idempotencyKey: string
  notes?: string | null
  cashReceivedText?: string | null
  invoiceDiscountKind?: 'Fixed' | 'Percentage' | null
  invoiceDiscountValueText?: string | null
  invoiceDiscountReason?: string | null
  additionalCharges?: SaleAdditionalCharge[]
  heldSaleId?: string | null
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
  additionalCharges?: SaleAdditionalCharge[] | null
  additionalChargesJson?: string | null
  additionalChargeTotalText?: string | null
  /** Only present when the API authorizes this user to see invoice profit. */
  profitText?: string | null
  grossProfitText?: string | null
  invoiceProfitText?: string | null
  profitTotalText?: string | null
  costTotalText?: string | null
  printSalesInvoices?: boolean | null
  heldSaleId?: string | null
  customerNameAr?: string | null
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

export interface ReturnUnitOption {
  unitDefinitionId: string
  unitNameAr: string
  /** How many of this unit fit in one reference/full unit (box=1, strip=2). */
  unitsPerReferenceUnitText?: string | null
  priceText?: string | null
  refundUnitPriceText?: string | null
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
  unitDefinitionId?: string | null
  unitNameAr?: string | null
  netLineTotalText?: string | null
  paidAmountText?: string | null
  units?: ReturnUnitOption[]
}

export interface ReturnEligibilityResponse {
  saleId: string
  totalText: string
  lines: ReturnEligibilityLineResponse[]
}

export interface CreateSalesReturnLineRequest {
  originalSaleLineId?: string | null
  productId?: string | null
  catalogProductId?: string | null
  unitDefinitionId?: string | null
  /** تاريخ الصلاحية اللي على العلبة في مرتجع بدون فاتورة (اختياري). */
  expiryDate?: string | null
  batchReference?: string | null
  quantityText: string
  disposition: ReturnDisposition
  /** Omit/null in the normal path: the backend computes the actual paid value. */
  refundAmountText?: string | null
  noRefund: boolean
}

export interface CreateSalesReturnRequest {
  /** Null for a return without the original invoice. */
  originalSaleId?: string | null
  customerId?: string | null
  storeLocationId?: string | null
  idempotencyKey: string
  reason: string
  lines: CreateSalesReturnLineRequest[]
  refundMethod?: SaleTenderMethod | null
  refundAccountId?: string | null
}

export interface CustomerBalanceResponse {
  customerId?: string
  /** Signed exact text: positive = العميل عليه, negative = العميل له. */
  signedOwedText: string
  owedText: string
  creditText: string
  direction: 'OWED_BY_CUSTOMER' | 'CREDIT_FOR_CUSTOMER' | 'ZERO'
  currency?: string
  creditLimitText?: string | null
}

export interface HeldSaleLine {
  id?: string
  productId: string
  catalogProductId?: string
  productNameAr: string
  unitDefinitionId: string
  unitNameAr?: string
  quantityText: string
  unitPriceText?: string | null
  stockIdentityId?: string | null
  priceId?: string | null
  discountKind?: 'Fixed' | 'Percentage' | null
  discountValueText?: string | null
  discountReason?: string | null
  priceOverrideText?: string | null
  priceOverrideReason?: string | null
}

export interface HeldSale {
  id: string
  storeLocationId?: string | null
  storeNameAr?: string | null
  customerId?: string | null
  customerNameAr?: string | null
  status: string
  paymentMethod: SaleTenderMethod
  notes?: string | null
  invoiceDiscountKind?: 'Fixed' | 'Percentage' | null
  invoiceDiscountValueText?: string | null
  invoiceDiscountReason?: string | null
  additionalCharges: SaleAdditionalCharge[]
  allocations?: SaleSettlementAllocation[]
  totalText?: string | null
  lineCount?: number
  lines: HeldSaleLine[]
  createdAtUtc?: string | null
  updatedAtUtc?: string | null
  createdByNameAr?: string | null
  updatedByNameAr?: string | null
}

export interface HeldSaleRequest {
  storeLocationId: string
  customerId?: string | null
  paymentMethod: SaleTenderMethod
  notes?: string | null
  invoiceDiscountKind?: 'Fixed' | 'Percentage' | null
  invoiceDiscountValueText?: string | null
  invoiceDiscountReason?: string | null
  additionalCharges: SaleAdditionalCharge[]
  allocations?: SaleSettlementAllocation[]
  idempotencyKey: string
  lines: (HeldSaleLine & {
    productNameArSnapshot: string
    unitNameArSnapshot?: string
  })[]
}

export interface ReturnSearchInvoiceLine {
  saleLineId?: string | null
  productId: string
  productNameAr: string
  unitDefinitionId?: string | null
  unitNameAr?: string | null
  soldQuantityText?: string | null
  remainingQuantityText?: string | null
  unitPriceText?: string | null
  maximumRefundText?: string | null
  netLineTotalText?: string | null
  units: ReturnUnitOption[]
}

export interface ReturnSearchInvoice {
  saleId: string
  documentNumber?: number | string | null
  storeLocationId?: string | null
  customerId?: string | null
  customerNameAr?: string | null
  cashierNameAr?: string | null
  createdAtUtc?: string | null
  totalText?: string | null
  lines: ReturnSearchInvoiceLine[]
}

export interface ReturnSearchProduct {
  productId: string
  productNameAr: string
  primaryIdentifier?: string | null
  units: ReturnUnitOption[]
}

export interface ReturnSearchResponse {
  product?: ReturnSearchProduct | null
  products: ReturnSearchProduct[]
  invoices: ReturnSearchInvoice[]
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

export interface CompleteHeldSaleRequest {
  idempotencyKey: string
  customerId?: string | null
  notes?: string | null
  cashReceivedText?: string | null
  allocations?: SaleSettlementAllocation[]
}

export interface PosAlternativeUnit { unitDefinitionId:string; unitNameAr:string; priceId:string; priceText:string; sellableQuantityText:string; nearestExpiryDate?:string|null }
export interface PosAlternativeItem { product:PosProductSearchResponse; matchSummaryAr:string; differencesAr:string[]; sellableUnits:PosAlternativeUnit[]; nearestExpiryDate?:string|null }
export interface PosAlternativesResponse { sourceProductId:string; sourceProductNameAr:string; status:string; messageAr:string; documentedMatchAr?:string|null; items:PosAlternativeItem[] }
