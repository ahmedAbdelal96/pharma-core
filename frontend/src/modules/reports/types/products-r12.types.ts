import type { PriceComparison, PurchasesAnalysis } from './suppliers-r11.types'

export interface R12UnitQuantity { unitId: string; unitNameAr: string; quantityText: string }

export interface Product360Identifier {
  kind: string; kindLabelAr: string; value: string; reviewState: string; provenance: string
}
export interface Product360PackagingLevel {
  unitId: string; unitNameAr: string; unitNameEn?: string | null; levelOrder: number
  unitsPerReferenceUnitText: string; sellable: boolean; purchasable: boolean
}
export interface Product360Price {
  priceId: string; unitId: string; unitNameAr: string; priceText: string
  priceKind: string; priceKindLabelAr: string; exactPriceText?: string | null
  payableExamplesText?: string | null; warningAr?: string | null
  effectiveFromUtc: string; createdByUserId?: string | null; createdByName?: string | null
}
export interface Product360StockRow {
  stockIdentityId: string; storeId: string; storeNameAr: string
  unitId: string; unitNameAr: string; quantityText?: string | null
  stockStatus: string; stockStatusLabelAr: string; expiryDate?: string | null
  daysRemaining?: number | null; expiryBucket: string; expiryBucketLabelAr: string
  batchReference?: string | null; batchStatus: string; sellable: boolean
  nonSellableReasonAr?: string | null; supplierCode?: string | null
  supplierNameAr?: string | null; knownCostValueText?: string | null
  costStatus?: string | null; costStatusLabelAr?: string | null
}
export interface Product360StockTotals {
  physicalQuantities: R12UnitQuantity[]; sellableQuantities: R12UnitQuantity[]
  positionCount: number; sellablePositionCount: number; unknownQuantityPositions: number
  expiredCount: number; nearExpiryCount: number; unknownExpiryCount: number; validCount: number
  knownPhysicalValueText?: string | null; knownSellableValueText?: string | null
  fullyKnownCostPositions?: number | null; partialCostPositions?: number | null
  unknownCostPositions?: number | null
}
export interface Product360SalesUnit {
  unitId: string; unitNameAr: string; quantityText: string; lineCount: number
  invoiceCount: number; grossText: string; discountText: string; netText: string
  knownCostText?: string | null; knownCostLines?: number | null
  unknownCostLines?: number | null; knownProfitText?: string | null
  profitCoveragePercentText?: string | null; returnQuantityText: string
  returnLineCount: number; returnCommercialKnownText: string; returnUnknownLines: number
  returnCostReversalKnownText?: string | null; returnCostUnknownLines?: number | null
  netAfterReturnsKnownText: string
}
export interface Product360SalesTotals {
  lineCount: number; invoiceCount: number; grossText: string; discountText: string
  netText: string; knownCostText?: string | null; knownCostLines?: number | null
  unknownCostLines?: number | null; knownProfitText?: string | null
  profitCoveragePercentText?: string | null; returnLineCount: number
  returnCommercialKnownText: string; returnUnknownLines: number
  netAfterReturnsKnownText: string; lastSaleAtUtc?: string | null
}
export interface Product360Document {
  kind: string; kindLabelAr: string; documentId: string; documentNumber: string
  occurredAtUtc: string; detailAr?: string | null; amountText?: string | null; linkPath: string
}
export interface Product360 {
  from: string; to: string; timeZoneId: string; businessDate: string; expiryHorizonDays: number
  productId: string; nameAr: string; nameEn?: string | null; lifecycle: string
  lifecycleLabelAr: string; isExpiryTracked: boolean; itemCode?: string | null
  itemCodeAmbiguous: boolean; identifiers: Product360Identifier[]
  legacySourceId?: string | null; createdAtUtc: string; updatedAtUtc: string
  packagingVersionNumber?: number | null; packagingStatusLabelAr?: string | null
  packagingLevels: Product360PackagingLevel[]; currentPrices: Product360Price[]
  stock: Product360StockRow[]; stockTotals: Product360StockTotals
  salesByUnit: Product360SalesUnit[]; salesTotals: Product360SalesTotals
  purchases?: PurchasesAnalysis | null; supplierTermsHistory?: PriceComparison | null
  supplierLastTerms: {
    supplierId?: string | null; supplierNameAr?: string | null; supplierCode?: string | null
    supplierProductCode?: string | null; lastPublicPriceText?: string | null
    lastDiscountPercentText?: string | null; lastBuyPriceText?: string | null
    lastTermsAtUtc?: string | null; isActive: boolean
  }[]
  shortages: {
    id: string; storeId: string; storeNameAr: string; unitId: string; unitNameAr: string
    requestedText: string; status: string; statusLabelAr: string; source: string
    createdAtUtc: string; preferredSupplierNameAr?: string | null
  }[]
  onOrder: {
    unitId: string; unitNameAr: string; orderedText: string; receivedText: string
    remainingText: string; openOrderCount: number
  }[]
  movementsSummary: {
    movementType: string; movementTypeLabelAr: string; unitId: string; unitNameAr: string
    count: number; quantityText: string; lastAtUtc?: string | null
  }[]
  stocktakes: {
    itemId: string; sessionId: string; countedAtUtc: string; status: string
    beforeText: string; afterText: string; varianceText: string
    countedByUserId?: string | null; countedByName?: string | null; linkPath: string
  }[]
  alternativeDataStatus: string; alternativeDataStatusLabelAr: string
  documentedIngredients: string[]
  alternatives: {
    productId: string; nameAr: string; nameEn?: string | null; ingredientText: string
    dosageFormLabelAr?: string | null; linkPath: string
  }[]
  recentPriceChanges: PriceChangeRow[]
  recentLabels: {
    id: string; unitId: string; unitNameAr: string; priceTextSnapshot: string
    barcodeValueSnapshot?: string | null; itemCodeSnapshot?: string | null
    supplierCodeSnapshot?: string | null; quantity: number; status: string
    statusLabelAr: string; source: string; createdAtUtc: string
    printedAtUtc?: string | null; cancelledAtUtc?: string | null
  }[]
  pendingLabelCount: number; printedLabelCount: number; cancelledLabelCount: number
  recentAudit: {
    id: string; eventType: string; action: string; result: string
    reason?: string | null; actorUserId?: string | null; actorName?: string | null
    occurredAtUtc: string
  }[]
  recentDocuments: Product360Document[]
  includeCost: boolean; includeSupplier: boolean; includeEmployee: boolean
  generatedAtUtc: string
}

export interface CatalogQualityRow {
  productId: string; productNameAr: string; productNameEn?: string | null
  lifecycle: string; lifecycleLabelAr: string; itemCode?: string | null
  barcode?: string | null; issue: string; issueLabelAr: string
  severity: string; severityLabelAr: string; detailAr: string
  actionLabelAr: string; actionPath: string; productUpdatedAtUtc: string
}
export interface CatalogQuality {
  timeZoneId: string; businessDate: string; items: CatalogQualityRow[]
  page: number; pageSize: number; totalCount: number
  totals: {
    issueCount: number; productCount: number; criticalCount: number
    warningCount: number; infoCount: number
    byIssue: { issue: string; issueLabelAr: string; severity: string; severityLabelAr: string; count: number }[]
  }
  generatedAtUtc: string
}

export interface PriceChangeRow {
  priceId: string; productId: string; productNameAr: string; productNameEn?: string | null
  itemCode?: string | null; unitId: string; unitNameAr: string
  oldPriceText?: string | null; newPriceText: string; changeText?: string | null
  changePercentText?: string | null; priceKind: string; priceKindLabelAr: string
  exactPriceText?: string | null; payableExamplesText?: string | null
  warningAr?: string | null; status: string; statusLabelAr: string
  effectiveFromUtc: string; effectiveToUtc?: string | null
  actorUserId?: string | null; actorName?: string | null
  source: string; sourceLabelAr: string; bulkBatchId?: string | null
  bulkReason?: string | null; pendingLabels: number; printedLabels: number
  cancelledLabels: number
}
export interface PriceChanges {
  from: string; to: string; timeZoneId: string; items: PriceChangeRow[]
  page: number; pageSize: number; totalCount: number
  totals: {
    changeCount: number; productCount: number; baseCount: number; derivedCount: number
    manualFixedCount: number; bulkCount: number; increaseCount: number
    decreaseCount: number; firstPriceCount: number; pendingLabels: number
    printedLabels: number; cancelledLabels: number
  }
  includeEmployee: boolean; generatedAtUtc: string
}
