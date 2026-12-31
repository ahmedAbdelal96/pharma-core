export interface SalesDetailPayment { method: string; methodLabelAr: string; accountId: string | null; accountName: string | null; amountText: string; customerFeeText: string; pharmacyFeeText: string }
export interface SalesDetailRow {
  id: string; documentNumber: number; postedAtUtc: string; businessDate: string; hour: number; dayOfWeek: number
  storeId: string; storeNameAr: string; customerId: string | null; customerNameAr: string | null
  employeeUserId: string | null; employeeName: string | null; lineCount: number
  grossProductValueText: string; lineDiscountText: string; invoiceDiscountText: string; discountTotalText: string
  productNetValueText: string; serviceIncomeText: string; invoiceTotalText: string
  settlementKind: string; settlementLabelAr: string; settledNowAmountText: string; creditAmountText: string
  returnsAgainstInvoiceText: string; returnDocumentCount: number; netAfterReturnsAgainstInvoiceText: string
  payments: SalesDetailPayment[] | null
}
export interface SalesDetailTotals {
  invoiceCount: number; lineCount: number; grossProductValueText: string; lineDiscountText: string
  invoiceDiscountText: string; discountTotalText: string; productNetValueText: string; serviceIncomeText: string
  grossInvoiceValueText: string; settledNowAmountText: string; creditAmountText: string
  settledInvoiceCount: number; creditInvoiceCount: number; mixedInvoiceCount: number; unknownSettlementCount: number
  returnsAgainstFilteredInvoicesText: string; returnsAgainstFilteredInvoiceCount: number
  periodCommercialReturnsText: string | null; periodReturnDocumentCount: number | null
  periodUnresolvedReturnCount: number | null; netSalesPeriodBasisText: string | null
  netSalesUnavailableReasonAr: string | null
}
export interface SalesDetailBucket { key: number; labelAr: string; invoiceCount: number; invoiceTotalText: string }
export interface SalesDetailReport {
  from: string; to: string; timeZoneId: string; items: SalesDetailRow[]; page: number; pageSize: number
  totalCount: number; totals: SalesDetailTotals; byHour: SalesDetailBucket[]; byDayOfWeek: SalesDetailBucket[]
  includeCustomerIdentity: boolean; includeEmployeeIdentity: boolean; includePayments: boolean; generatedAtUtc: string
}

export interface SalesReturnLine {
  id: string; originalSaleLineId: string | null; productId: string | null; productNameAr: string | null
  unitId: string | null; unitNameAr: string | null; quantityText: string; disposition: string
  dispositionLabelAr: string; commercialValueText: string | null; refundAmountText: string | null
  noRefund: boolean; costReversalText: string | null; costReversalStatus: string
}
export interface SalesReturnRow {
  id: string; documentNumber: number; createdAtUtc: string; businessDate: string
  originalSaleId: string | null; originalInvoiceNumber: number | null; storeId: string | null; storeNameAr: string | null
  customerId: string | null; customerNameAr: string | null; employeeUserId: string | null; employeeName: string | null
  reason: string; refundMethod: string | null; refundMethodLabelAr: string | null; refundSettlementKind: string
  refundAmountText: string | null; customerCreditAmountText: string | null; cashRefundAmountText: string | null
  commercialValueText: string | null; unknownCommercialLineCount: number
  costReversalText: string | null; unknownCostLineCount: number; lines: SalesReturnLine[]
}
export interface SalesReturnsTotals {
  returnCount: number; lineCount: number; withInvoiceCount: number; withoutInvoiceCount: number
  knownCommercialValueText: string; unknownCommercialLineCount: number
  refundAmountText: string | null; cashRefundAmountText: string | null; customerCreditAmountText: string | null
  noRefundCount: number; knownCostReversalText: string | null; unknownCostLineCount: number
  availableLineCount: number; quarantineLineCount: number; rejectedLineCount: number
}
export interface SalesReturnsReport {
  from: string; to: string; timeZoneId: string; items: SalesReturnRow[]; page: number; pageSize: number
  totalCount: number; totals: SalesReturnsTotals; includeCustomerIdentity: boolean
  includeEmployeeIdentity: boolean; includeFinancial: boolean; includeCost: boolean; generatedAtUtc: string
}

export interface SalesDiscountGroup {
  key: string; label: string; invoiceCount: number; saleLineCount: number; grossProductValueText: string
  lineDiscountText: string; invoiceDiscountText: string; discountTotalText: string
  priceOverrideCount: number; priceOverrideDeltaText: string; maxInvoiceDiscountPercentText: string | null
  currentLimitPercentText: string | null; currentLimitAmountText: string | null; invoicesOverCurrentLimit: number | null
}
export interface SalesDiscountTotals {
  invoiceCount: number; saleLineCount: number; grossProductValueText: string; lineDiscountText: string
  invoiceDiscountText: string; discountTotalText: string; priceOverrideCount: number; priceOverrideDeltaText: string
}
export interface SalesDiscountsReport {
  from: string; to: string; timeZoneId: string; groupBy: string; items: SalesDiscountGroup[]
  page: number; pageSize: number; totalGroupCount: number; totals: SalesDiscountTotals; generatedAtUtc: string
}
export interface SalesDiscountLine {
  saleId: string; invoiceNumber: number; postedAtUtc: string; productId: string; productNameAr: string
  unitNameAr: string; quantityText: string; customerId: string | null; customerNameAr: string | null
  employeeUserId: string | null; employeeName: string | null; grossAmountText: string; lineDiscountText: string
  invoiceDiscountAllocatedText: string; discountTotalText: string; isPriceOverride: boolean
  priceOverrideDeltaText: string; discountReason: string | null; priceOverrideReason: string | null
}
export interface SalesDiscountLinesReport {
  from: string; to: string; groupBy: string; groupKey: string | null; items: SalesDiscountLine[]
  page: number; pageSize: number; totalCount: number; discountTotalText: string
  priceOverrideDeltaText: string; generatedAtUtc: string
}

export interface PaymentMixRow {
  method: string; methodLabelAr: string; accountId: string | null; accountName: string | null
  allocationCount: number; invoiceCount: number; grossAllocationText: string; customerFeeText: string
  pharmacyFeeText: string; netSettledText: string; refundsByMethodText: string; netAfterRefundsText: string
}
export interface PaymentMixTotals {
  allocationCount: number; invoiceCount: number; grossAllocationText: string; customerFeeText: string
  pharmacyFeeText: string; netSettledText: string; refundsByMethodText: string; netAfterRefundsText: string
  filteredInvoiceTotalText: string; allocationMinusInvoiceTotalText: string
}
export interface PaymentMixReport {
  from: string; to: string; timeZoneId: string; items: PaymentMixRow[]; page: number; pageSize: number
  totalGroupCount: number; totals: PaymentMixTotals; generatedAtUtc: string
}

export interface HeldSaleRow {
  id: string; createdAtUtc: string; updatedAtUtc: string; status: string; statusLabelAr: string
  ageDays: number; storeId: string; storeNameAr: string; customerId: string | null; customerNameAr: string | null
  employeeUserId: string | null; employeeName: string | null; lineCount: number; estimatedTotalText: string | null
  paymentMethod: string; paymentMethodLabelAr: string; notes: string | null
  completedSaleDocumentId: string | null; completedInvoiceNumber: number | null
  completedAtUtc: string | null; cancelledAtUtc: string | null
}
export interface HeldSalesTotals {
  heldCount: number; heldKnownValueText: string; heldUnknownValueCount: number
  oldestHeldAtUtc: string | null; oldestHeldAgeDays: number | null; createdInPeriodCount: number
  completedFromPeriodCount: number; cancelledFromPeriodCount: number; stillHeldFromPeriodCount: number
  conversionPercentText: string | null
}
export interface HeldSalesReport {
  from: string | null; to: string | null; timeZoneId: string; status: string; items: HeldSaleRow[]
  page: number; pageSize: number; totalCount: number; totals: HeldSalesTotals
  includeCustomerIdentity: boolean; includeEmployeeIdentity: boolean; generatedAtUtc: string
}
