import type { BackendPagedResult } from '@/common/types/grid.types'

export type PagedResult<T> = BackendPagedResult<T>

export type SupplierLifecycle = 'Active' | 'Inactive' | 'Blocked'
export type PurchaseDocumentStatus = 'Draft' | 'Review' | 'Approved' | 'Receiving' | 'Posted' | 'PostingFailed' | 'Rejected' | 'Cancelled' | 'Held'
/** Credit = آجل (default), Cash = كاش بالكامل, Partial = جزء كاش والباقي آجل. */
export type PurchasePaymentMode = 'Credit' | 'Cash' | 'Partial'
export type GoodsReceiptStatus = 'Draft' | 'Posting' | 'Posted' | 'PostingFailed' | 'FinancialPostingPending' | 'Rejected'
export type PurchaseReturnStatus = 'Draft' | 'Posting' | 'Posted' | 'PostingFailed' | 'FinancialPostingPending' | 'Rejected' | 'Cancelled'

export interface SupplierSummary {
  readonly id: string
  readonly code: string
  readonly nameAr: string
  readonly nameEn?: string | null
  readonly phone?: string | null
  readonly address?: string | null
  readonly lifecycle: SupplierLifecycle
  readonly createdAtUtc: string
  readonly updatedAtUtc: string
  readonly concurrencyToken: number
  readonly associationCount: number
  readonly mobile?: string | null
  readonly telephone?: string | null
  readonly companyCode?: string | null
  readonly legacySourceId?: string | null
  readonly legacyActiveRaw?: string | null
  readonly legacyDeletedRaw?: string | null
  readonly legacyReviewReason?: string | null
  /** Optional cap on what we may owe this supplier, exact decimal text. Null/absent = no limit. */
  readonly maxPayableLimit?: string | null
  /** What we currently owe this supplier, exact decimal text. */
  readonly payableBalance?: string | null
  readonly currentPayableBalance?: string | null
}

export interface SupplierAssociation {
  readonly id: string
  readonly supplierId: string
  readonly catalogProductId: string
  /** Product Arabic name resolved by the server (no client-side page join). */
  readonly productNameAr?: string | null
  readonly supplierProductCode?: string | null
  readonly lastBuyPrice?: number | null
  readonly notes?: string | null
  readonly isActive: boolean
  readonly updatedAtUtc: string
  readonly concurrencyToken: number
  readonly legacySourceId?: string | null
  readonly legacyBuyPriceRaw?: string | null
  readonly legacyTaxPriceRaw?: string | null
  readonly legacySellPriceRaw?: string | null
  readonly legacyDiscount1Raw?: string | null
  readonly legacyDiscount2Raw?: string | null
  readonly legacyDiscount3Raw?: string | null
  readonly legacyReviewReason?: string | null
}

export interface QuerySuppliersRequest {
  page?: number
  pageSize?: number
  search?: string
  lifecycle?: SupplierLifecycle
}

export interface CreateSupplierRequest {
  code: string
  nameAr: string
  nameEn?: string | null
  phone?: string | null
  address?: string | null
  maxPayableLimit?: string | null
}

export interface UpdateSupplierRequest extends CreateSupplierRequest {
  lifecycle: SupplierLifecycle
  concurrencyToken: number
}

export interface QuerySupplierAssociationsRequest {
  page?: number
  pageSize?: number
  isActive?: boolean
}

export interface CreateSupplierAssociationRequest {
  catalogProductId: string
  supplierProductCode?: string | null
  lastBuyPrice?: number | null
  notes?: string | null
}

export interface UpdateSupplierAssociationRequest {
  lastBuyPrice?: number | null
  supplierProductCode?: string | null
  notes?: string | null
  isActive: boolean
  concurrencyToken: number
}

export interface PurchaseLine {
  readonly id: string
  readonly lineNumber: number
  readonly catalogProductId: string
  readonly unitDefinitionId: string
  readonly quantityText: string
  readonly bonusQuantityText?: string | null
  readonly unitCost: number
  /** Exact decimal text for unit cost / line total; prefer over the numeric compatibility fields. */
  readonly unitCostText?: string | null
  readonly lineTotal: number
  readonly lineTotalText?: string | null
  readonly expiryDate?: string | null
  readonly batchReference?: string | null
  readonly packagingDefinitionId?: string | null
  readonly packagingVersionNumber?: number | null
  readonly receivedQuantityText?: string | null
  readonly outstandingQuantityText?: string | null
  readonly returnableQuantityText?: string | null
  readonly packagingSnapshotJson?: string | null
  readonly productNameAr?: string | null
  readonly unitNameAr?: string | null
  readonly isExpiryTracked?: boolean
  /** Public (جمهور) price of the purchased unit, exact decimal text. */
  readonly publicPrice?: string | null
  /** Supplier discount percent for this supplier-item pair, exact decimal text. */
  readonly discountPercent?: string | null
}

export interface PurchaseDocument {
  readonly id: string
  readonly supplierId: string
  readonly storeLocationId: string
  readonly invoiceNumber: string
  readonly invoiceDate: string
  readonly status: PurchaseDocumentStatus
  readonly subtotal: number
  readonly discountTotal: number
  readonly chargesTotal: number
  readonly grandTotal: number
  readonly notes?: string | null
  readonly lines: readonly PurchaseLine[]
  readonly createdAtUtc: string
  readonly updatedAtUtc: string
  readonly concurrencyToken: number
  readonly receiptCount: number
  readonly returnCount: number
  readonly supplierNameAr?: string | null
  readonly supplierInvoiceNumber?: string | null
  readonly paymentMode?: PurchasePaymentMode | null
  /** Amount paid now (cash part), exact decimal text. */
  readonly paidAmount?: string | null
  readonly lastPostingError?: string | null
}

export interface QueryPurchasesRequest {
  page?: number
  pageSize?: number
  supplierId?: string
  status?: PurchaseDocumentStatus
  from?: string
  to?: string
}

export interface LegacyPurchaseLineEvidence {
  readonly sourceRecordId: string
  readonly catalogProductId?: string | null
  readonly unitStatus: string
  readonly rawLineJson: string
  readonly mappingReviewJson: string
}

export interface LegacyPurchaseEvidence {
  readonly id: string
  readonly documentKind: 'Purchase' | 'PurchaseReturn'
  readonly sourceTable: string
  readonly sourceRecordId: string
  readonly documentNumber?: string | null
  readonly documentDate?: string | null
  readonly historicalStatus: string
  readonly supplierId?: string | null
  readonly storeLocationId?: string | null
  readonly rawHeaderJson: string
  readonly mappingReviewJson: string
  readonly lines: readonly LegacyPurchaseLineEvidence[]
}

export interface QueryLegacyPurchaseEvidenceRequest {
  page?: number
  pageSize?: number
  supplierId?: string
  from?: string
  to?: string
  kind?: 'Purchase' | 'PurchaseReturn'
  search?: string
}

export interface CreatePurchaseLineRequest {
  catalogProductId: string
  unitDefinitionId: string
  packagingDefinitionId?: string | null
  packagingVersionNumber?: number | null
  quantityText: string
  bonusQuantityText?: string | null
  /** Exact decimal text (max 6 decimal places); never a JS float. */
  unitCost: string
  packagingSnapshotJson?: string | null
  expiryDate?: string | null
  batchReference?: string | null
  legacyCounterId?: number | null
  notes?: string | null
}

export interface CreatePurchaseRequest {
  supplierId: string
  storeLocationId: string
  invoiceNumber: string
  invoiceDate: string
  /** Allocated by net line value and deducted from acquisition cost. */
  discountTotal: number
  /** Verified freight/other acquisition costs allocated by net line value. */
  chargesTotal: number
  idempotencyKey: string
  notes?: string | null
  lines: CreatePurchaseLineRequest[]
}

export interface UpdatePurchaseRequest extends CreatePurchaseRequest {
  concurrencyToken: number
}

export interface CancelPurchaseRequest {
  reason: string
  concurrencyToken: number
}

export interface ReceiptLine {
  readonly id: string
  readonly purchaseLineId: string
  readonly stockIdentityId: string
  readonly unitDefinitionId: string
  readonly quantityText: string
  readonly bonusQuantityText?: string | null
  readonly costStatus?: string
  readonly costAmountText?: string | null
  readonly inventoryMovementId?: string | null
  readonly postingError?: string | null
  readonly returnableQuantityText?: string | null
}

export interface CreatePurchaseStockIdentityRequest {
  purchaseLineId: string
  expiryDate?: string | null
  batchReference?: string | null
}

export interface GoodsReceipt {
  readonly id: string
  readonly purchaseDocumentId: string
  readonly idempotencyKey: string
  readonly status: GoodsReceiptStatus
  readonly financialStatus: string
  readonly lines: readonly ReceiptLine[]
  readonly lastPostingError?: string | null
  readonly createdAtUtc: string
  readonly postedAtUtc?: string | null
}

export interface CreateReceiptLineRequest {
  purchaseLineId: string
  stockIdentityId: string
  unitDefinitionId: string
  quantityText: string
  bonusQuantityText: string
}

export interface CreateReceiptRequest {
  idempotencyKey: string
  lines: CreateReceiptLineRequest[]
  cashDrawerAccountId?: string | null
  paymentAmountText?: string | null
}

export interface ReturnLine {
  readonly id: string
  readonly originalPurchaseLineId: string
  readonly originalReceiptLineId: string
  readonly quantityText: string
  readonly inventoryMovementId?: string | null
  readonly postingError?: string | null
}

export interface PurchaseReturn {
  readonly id: string
  readonly purchaseDocumentId: string
  readonly idempotencyKey: string
  readonly status: PurchaseReturnStatus
  readonly financialStatus: string
  readonly lines: readonly ReturnLine[]
  readonly lastPostingError?: string | null
  readonly createdAtUtc: string
  readonly postedAtUtc?: string | null
}

export interface CreateReturnLineRequest {
  originalPurchaseLineId: string
  originalReceiptLineId: string
  stockIdentityId: string
  unitDefinitionId: string
  quantityText: string
  originalInventoryMovementId?: string | null
}

export interface CreateReturnRequest {
  idempotencyKey: string
  reason: string
  lines: CreateReturnLineRequest[]
}

/** One purchasable unit of a lookup item, with its public price. */
export interface SupplierProductLookupUnit {
  readonly unitDefinitionId: string
  readonly unitNameAr: string
  readonly unitsPerReferenceUnit: string
  readonly publicPrice?: string | null
  readonly priceKind?: 'Derived' | 'Manual'
  readonly baseUnitDefinitionId?: string | null
}

/**
 * GET /api/purchases/supplier-product-lookup?supplierId=&search=
 * Search matches name or barcode. Each item already carries the public price
 * and the last discount percent for this exact supplier-item pair.
 */
export interface SupplierProductLookupItem {
  readonly catalogProductId: string
  readonly nameAr: string
  readonly nameEn?: string | null
  readonly barcode?: string | null
  readonly isExpiryTracked: boolean
  readonly publicPrice?: string | null
  readonly lastDiscountPercent?: string | null
  readonly unitDefinitionId?: string | null
  readonly unitNameAr?: string | null
  readonly units?: readonly SupplierProductLookupUnit[]
}

export interface SupplierProductLookupResponse {
  readonly supplierId: string
  /** What we owed the supplier before this invoice, exact decimal text. */
  readonly supplierBalance?: string | null
  readonly maxPayableLimit?: string | null
  readonly items: readonly SupplierProductLookupItem[]
}

export interface SavePurchaseLineRequest {
  id?: string | null
  catalogProductId: string
  unitDefinitionId: string
  quantityText: string
  bonusQuantityText?: string | null
  expiryDate?: string | null
  batchReference?: string | null
  /** Public (جمهور) price of the purchased unit, exact decimal text. */
  publicPrice: string
  /** Discount percent for this supplier-item pair, exact decimal text. */
  discountPercent: string
}

/**
 * POST /api/purchases/save (posts stock + supplier account in one step),
 * POST /api/purchases/hold (no stock/account effect), and
 * PUT /api/purchases/{id}/posted (permissioned edit of a posted invoice).
 * `id` is set when saving a previously held invoice.
 */
export interface SavePurchaseRequest {
  id?: string | null
  supplierId: string
  storeLocationId: string
  supplierInvoiceNumber?: string | null
  invoiceDate: string
  paymentMode: PurchasePaymentMode
  /** Cash paid now, exact decimal text. "0" for pure credit. */
  paidAmount: string
  idempotencyKey: string
  notes?: string | null
  concurrencyToken?: number
  lines: SavePurchaseLineRequest[]
}
