export interface R11UnitQuantity { unitId: string; unitNameAr: string; quantityText: string }

export interface SupplierReportRow {
  id: string; code: string; nameAr: string; nameEn?: string | null
  lifecycle: string; lifecycleLabelAr: string
  phone?: string | null; mobile?: string | null; telephone?: string | null; address?: string | null
  createdAtUtc: string
  signedBalanceText?: string | null; dueToSupplierText?: string | null; dueFromSupplierText?: string | null
  direction?: string | null; directionLabelAr?: string | null
  maxPayableLimitText?: string | null; limitState?: string | null; limitStateLabelAr?: string | null
  utilizationPercentText?: string | null; oldestBalanceAgeDays?: number | null; oldestBalanceDate?: string | null
  lastPurchaseAtUtc?: string | null; lastPaymentAtUtc?: string | null; lastRefundAtUtc?: string | null
  lastReturnAtUtc?: string | null; lastActivityAtUtc?: string | null
  periodInvoiceCount: number; periodPurchasesValueText?: string | null; periodPaidOnInvoicesText?: string | null
  periodReceiptCount: number; periodReceivedValueKnownText?: string | null; periodReceivedUnknownLines: number
  periodPaymentsGrossText?: string | null; periodPaymentReversalsText?: string | null
  periodPaymentsNetText?: string | null; periodRefundsText?: string | null
  periodReturnCount: number; periodReturnCreditText?: string | null; periodUnresolvedReturns: number
  periodBonusQuantities: R11UnitQuantity[]; periodBonusValueKnownText?: string | null; periodBonusUnknownLines: number
}
export interface SuppliersReport {
  from: string; to: string; timeZoneId: string; balanceAsOf: string
  items: SupplierReportRow[]; page: number; pageSize: number; totalCount: number
  totals: {
    supplierCount: number; activeCount: number; inactiveCount: number; blockedCount: number
    dueToCount?: number | null; dueFromCount?: number | null; settledCount?: number | null
    dueToTotalText?: string | null; dueFromTotalText?: string | null; netTotalText?: string | null
    overLimitCount?: number | null; nearLimitCount?: number | null
    openLimitCount?: number | null; withLimitCount?: number | null
    periodInvoiceCount: number; periodPurchasesValueText?: string | null; periodPaidOnInvoicesText?: string | null
    periodReceiptCount: number; periodReceivedValueKnownText?: string | null; periodReceivedUnknownLines: number
    periodPaymentsGrossText?: string | null; periodPaymentReversalsText?: string | null
    periodPaymentsNetText?: string | null; periodRefundsText?: string | null
    periodReturnCount: number; periodReturnCreditText?: string | null; periodUnresolvedReturns: number
    periodBonusQuantities: R11UnitQuantity[]; periodBonusValueKnownText?: string | null; periodBonusUnknownLines: number
    undatedPaymentCount: number; undatedPaymentsNetText?: string | null
  }
  topCreditors?: { id: string; nameAr: string; code: string; amountText: string }[] | null
  topSuppliers?: { id: string; nameAr: string; code: string; amountText: string }[] | null
  includeContact: boolean; includeBalance: boolean; includeCost: boolean; generatedAtUtc: string
}

export interface SupplierStatementRow {
  id: string; kind: string; labelAr: string; occurredAtUtc: string
  businessDate?: string | null; isUndated: boolean
  documentId?: string | null; documentNumber?: string | null
  documentTotalText?: string | null; effectText?: string | null; runningBalanceText?: string | null
  runningDirectionLabelAr?: string | null; method?: string | null; methodLabelAr?: string | null
  accountName?: string | null; employeeUserId?: string | null; employeeName?: string | null
  detailAr?: string | null
}
export interface SupplierStatement {
  from: string; to: string; timeZoneId: string
  supplierId: string; supplierCode: string; supplierNameAr: string; lifecycleLabelAr: string
  phone?: string | null; mobile?: string | null
  maxPayableLimitText?: string | null; limitStateLabelAr?: string | null
  openingBalanceText?: string | null; periodEffectText?: string | null; closingBalanceText?: string | null
  closingDirectionLabelAr?: string | null; periodIncreaseText?: string | null; periodDecreaseText?: string | null
  periodEventCount: number; items: SupplierStatementRow[]
  page: number; pageSize: number; totalCount: number
  includeContact: boolean; includeBalance: boolean; includeAccount: boolean; includeEmployee: boolean
  generatedAtUtc: string
}

export interface SupplierAgingRow {
  id: string; code: string; nameAr: string; lifecycleLabelAr: string
  direction?: string | null; directionLabelAr?: string | null
  signedBalanceText?: string | null; dueToSupplierText?: string | null; dueFromSupplierText?: string | null
  dueToBucketsText: (string | null)[]; dueFromBucketsText: (string | null)[]
  oldestBalanceAgeDays?: number | null; oldestBalanceDate?: string | null
}
export interface SupplierAging {
  asOf: string; timeZoneId: string
  buckets: { key: string; labelAr: string; dueToAmountText?: string | null; dueToSupplierCount?: number | null; dueFromAmountText?: string | null; dueFromSupplierCount?: number | null }[]
  dueToTotalText?: string | null; dueToSupplierCount?: number | null
  dueFromTotalText?: string | null; dueFromSupplierCount?: number | null; netTotalText?: string | null
  items: SupplierAgingRow[]; page: number; pageSize: number; totalCount: number
  includeBalance: boolean; generatedAtUtc: string
}

export interface PurchaseAnalysisRow {
  key: string; purchaseId?: string | null; labelAr: string
  invoiceNumber?: string | null; supplierInvoiceNumber?: string | null
  supplierId?: string | null; supplierNameAr?: string | null; supplierCode?: string | null
  storeId?: string | null; storeNameAr?: string | null
  employeeUserId?: string | null; employeeName?: string | null
  invoiceDate?: string | null; postedAtUtc?: string | null
  status: string; statusLabelAr: string; paymentMode?: string | null; paymentModeLabelAr?: string | null
  invoiceCount: number; lineCount: number
  listValueKnownText?: string | null; listUnknownLines: number; lineDiscountKnownText?: string | null
  documentDiscountText?: string | null; chargesText?: string | null; valueText?: string | null
  paidAmountText?: string | null; payableRemainingText?: string | null
  receiptCount: number; receivedValueKnownText?: string | null; receivedUnknownLines: number
  receivedQuantities: R11UnitQuantity[]; bonusQuantities: R11UnitQuantity[]
  bonusValueKnownText?: string | null; bonusUnknownLines: number; ageDays?: number | null
}
export interface PurchasesAnalysis {
  from: string; to: string; timeZoneId: string; groupBy: string; valueLabelAr: string
  items: PurchaseAnalysisRow[]; page: number; pageSize: number; totalCount: number
  totals: {
    invoiceCount: number; lineCount: number
    listValueKnownText?: string | null; listUnknownLines: number; lineDiscountKnownText?: string | null
    discountPercentKnownText?: string | null; documentDiscountText?: string | null; chargesText?: string | null
    valueText?: string | null; paidAmountText?: string | null; payableRemainingText?: string | null
    receiptCount: number; receivedValueKnownText?: string | null; receivedUnknownLines: number
    receivedQuantities: R11UnitQuantity[]; bonusQuantities: R11UnitQuantity[]
    bonusValueKnownText?: string | null; bonusUnknownLines: number
    cashCount: number; cashValueText?: string | null; creditCount: number; creditValueText?: string | null
    partialCount: number; partialValueText?: string | null
  }
  held: { heldCount: number; heldValueText?: string | null; oldestHeldAgeDays?: number | null; postingFailedCount: number; oldestFailedAgeDays?: number | null }
  includeSupplier: boolean; includeEmployee: boolean; includeCost: boolean; includeBalance: boolean
  generatedAtUtc: string
}

export interface PurchaseOrderReportLine {
  id: string; lineNumber: number; productId: string; productNameAr: string
  unitId: string; unitNameAr: string
  orderedText: string; reservedText: string; receivedText: string; remainingText: string
  expectedPublicPriceText?: string | null; expectedDiscountPercentText?: string | null
  expectedValueText?: string | null; receivedExpectedValueText?: string | null; remainingExpectedValueText?: string | null
  supplierProductCode?: string | null
}
export interface PurchaseOrderReportRow {
  id: string; orderNumber: string; supplierId?: string | null; supplierNameAr: string; supplierCode?: string | null
  storeId: string; storeNameAr: string; status: string; statusLabelAr: string
  createdAtUtc: string; sentAtUtc?: string | null; closedAtUtc?: string | null; ageDays: number
  lineCount: number; completedLineCount: number
  expectedValueKnownText?: string | null; expectedUnknownLines: number
  receivedExpectedValueKnownText?: string | null; remainingExpectedValueKnownText?: string | null
  fulfillmentPercentText?: string | null; closeReason?: string | null
  lines: PurchaseOrderReportLine[]
}
export interface PurchaseOrdersReport {
  from: string; to: string; timeZoneId: string
  items: PurchaseOrderReportRow[]; page: number; pageSize: number; totalCount: number
  totals: {
    orderCount: number; draftCount: number; openCount: number; partialCount: number
    completedCount: number; cancelledCount: number; closedShortCount: number
    expectedValueKnownText?: string | null; expectedUnknownLines: number
    receivedExpectedValueKnownText?: string | null; remainingExpectedValueKnownText?: string | null
    fulfillmentPercentText?: string | null
  }
  bySupplier: { supplierId?: string | null; supplierNameAr: string; supplierCode?: string | null; orderCount: number; expectedValueKnownText?: string | null; receivedExpectedValueKnownText?: string | null; fulfillmentPercentText?: string | null }[]
  includeSupplier: boolean; includeCost: boolean; generatedAtUtc: string
}

export interface PurchaseReturnReportLine {
  id: string; productId: string; productNameAr: string; unitId: string; unitNameAr: string
  quantityText: string; originalPublicPriceText?: string | null; originalDiscountPercentText?: string | null
  originalUnitCostText?: string | null; originalBonusQuantityText?: string | null
  costRelievedKnownText?: string | null; costUnknown: boolean
}
export interface PurchaseReturnReportRow {
  id: string; purchaseId: string; invoiceNumber: string
  supplierId?: string | null; supplierNameAr: string; supplierCode?: string | null
  storeId: string; storeNameAr: string; status: string; statusLabelAr: string
  financialStatus: string; financialStatusLabelAr: string; financialUnresolved: boolean
  reason?: string | null; createdAtUtc: string; postedAtUtc?: string | null
  employeeUserId?: string | null; employeeName?: string | null
  quantities: R11UnitQuantity[]; costRelievedKnownText?: string | null; costUnknownLines: number
  supplierCreditText?: string | null; attributedCashRefundText?: string | null
  lines: PurchaseReturnReportLine[]
}
export interface PurchaseReturnsReport {
  from: string; to: string; timeZoneId: string
  items: PurchaseReturnReportRow[]; page: number; pageSize: number; totalCount: number
  totals: {
    returnCount: number; postedCount: number; unresolvedCount: number
    quantities: R11UnitQuantity[]; costRelievedKnownText?: string | null; costUnknownLines: number
    supplierCreditText?: string | null; attributedCashRefundText?: string | null
  }
  includeSupplier: boolean; includeEmployee: boolean; includeCost: boolean; includeBalance: boolean
  generatedAtUtc: string
}

export interface PriceComparisonRow {
  purchaseLineId: string; purchaseId: string; invoiceNumber: string; invoiceDate: string
  postedAtUtc?: string | null; supplierId?: string | null; supplierNameAr: string; supplierCode?: string | null
  productId: string; productNameAr: string; unitId: string; unitNameAr: string
  packagingDefinitionId?: string | null; packagingVersionNumber?: number | null
  quantityText: string; bonusQuantityText: string
  publicPriceText?: string | null; discountPercentText?: string | null; discountAmountPerUnitText?: string | null
  netUnitCostText?: string | null; effectiveUnitCostText?: string | null; bonusPercentText?: string | null
  isLastForGroup: boolean; isBestForGroup: boolean
  supplierLastPublicPriceText?: string | null; supplierLastDiscountPercentText?: string | null
  supplierLastBuyPriceText?: string | null; supplierLastTermsAtUtc?: string | null
}
export interface PriceComparison {
  from: string; to: string; timeZoneId: string
  items: PriceComparisonRow[]; page: number; pageSize: number; totalCount: number
  groups: {
    productId: string; productNameAr: string; unitId: string; unitNameAr: string
    packagingDefinitionId?: string | null; packagingVersionNumber?: number | null
    lineCount: number; supplierCount: number
    lastEffectiveUnitCostText?: string | null; lastInvoiceDate?: string | null; lastSupplierNameAr?: string | null
    bestEffectiveUnitCostText?: string | null; bestSupplierNameAr?: string | null; bestInvoiceDate?: string | null
  }[]
  groupCount: number; unknownPriceLines: number; unknownDiscountLines: number
  includeSupplier: boolean; includeCost: boolean; generatedAtUtc: string
}

export interface ReportSupplierOption { id: string; code: string; nameAr: string; lifecycle: string }
export interface ReportProductOption { id: string; nameAr: string; nameEn?: string | null }
export interface ReportUnitOption { id: string; nameAr: string }
