export interface R15Action { kind: string; labelAr: string; path: string }

export interface ProfitabilityRow {
  key: string; label: string; subLabel?: string | null
  invoiceCount: number; saleLineCount: number
  grossProductText: string; discountText: string; productNetText: string
  serviceIncomeText?: string | null
  returnsCommercialText: string; returnsUnknownCount: number
  productNetAfterReturnsText: string
  knownCogsText?: string | null; returnedCogsText?: string | null; netCogsKnownText?: string | null
  cogsUnknownLineCount: number; cogsPartialLineCount: number; unresolvedReturnCostCount: number
  coveragePercentText?: string | null
  grossProfitText?: string | null; marginPercentText?: string | null
  profitComplete: boolean; incompleteReasonsAr: string[]
  lastActivityUtc?: string | null; actions: R15Action[]
}

export interface ProfitabilityTotals {
  invoiceCount: number; saleLineCount: number
  grossProductText: string; discountText: string; productNetText: string
  serviceIncomeText: string; serviceAttributable: boolean
  returnsCommercialText: string; returnsUnknownCount: number
  productNetAfterReturnsText: string; netSalesIncludingServiceText: string
  knownCogsText?: string | null; returnedCogsText?: string | null; netCogsKnownText?: string | null
  cogsUnknownLineCount: number; cogsPartialLineCount: number; unresolvedReturnCostCount: number
  coveragePercentText?: string | null
  grossProfitText?: string | null; marginPercentText?: string | null
  profitComplete: boolean; incompleteReasonsAr: string[]
}

export interface ProfitabilityReport {
  from: string; to: string; timeZoneId: string; businessDate: string
  dimension: string; dimensionLabelAr: string; basis: string; basisLabelAr: string
  items: ProfitabilityRow[]; page: number; pageSize: number; totalCount: number
  totals: ProfitabilityTotals
  includeCost: boolean; includeCustomerIdentity: boolean
  includeSupplierIdentity: boolean; includeEmployeeIdentity: boolean
  generatedAtUtc: string
}

export interface ProfitabilityLine {
  saleId: string; invoiceNumber: number; postedAtUtc: string; businessDate: string
  productId: string; productNameAr: string; unitNameAr: string; quantityText: string
  customerNameAr?: string | null; employeeName?: string | null; storeNameAr: string
  grossText: string; discountText: string; lineDiscountText: string; invoiceDiscountText: string
  productNetText: string; returnsCommercialText: string; returnsUnknownCount: number
  costStatus: string; costStatusLabelAr: string
  knownCogsText?: string | null; returnedCogsText?: string | null; netCogsKnownText?: string | null
  grossProfitText?: string | null
  supplierNameAr?: string | null; batchReference?: string | null; expiryDate?: string | null
  purchaseDocumentId?: string | null; costLayerId?: string | null
  actions: R15Action[]
}

export interface ProfitabilityLinesReport {
  from: string; to: string; basis: string; basisLabelAr: string; groupKey?: string | null
  items: ProfitabilityLine[]; page: number; pageSize: number; totalCount: number
  productNetText: string; returnsCommercialText: string; netCogsKnownText?: string | null
  includeCost: boolean; generatedAtUtc: string
}

export interface OperatingComponent {
  key: string; labelAr: string; amountText?: string | null; basisLabelAr: string
  classification: string; unavailableReasonAr?: string | null; drillPath?: string | null
}

export interface OperatingPeriodTotals {
  from: string; to: string; isCompleteCalendarMonth: boolean
  invoiceCount: number; saleLineCount: number
  grossProductText: string; discountText: string; returnsCommercialText: string
  returnsUnknownCount: number; productNetText: string; serviceIncomeText: string
  knownNetCogsText?: string | null; grossProfitText?: string | null; marginPercentText?: string | null
  classifiedExpensesText: string; pharmacyFeesText: string; totalExpensesText: string
  salaryAccruedText?: string | null; salaryPaidInPeriodText?: string | null; salaryUnpaidText?: string | null
  salaryObligationCount: number
  knownLossesText?: string | null; unknownLossCostCount: number
  otherOperatingIncomeText: string; operatingResultText?: string | null
  grossProfitComplete: boolean; operatingResultComplete: boolean
  incompleteReasonsAr: string[]
}

export interface OperatingCategoryRow {
  categoryId: string; code: string; nameAr: string; kind: string; kindLabelAr: string
  netAmountText: string; documentCount: number; entryCount: number; actions: R15Action[]
}

export interface OperatingPeriodReport {
  from: string; to: string; timeZoneId: string; businessDate: string
  periodLabelAr: string
  current: OperatingPeriodTotals; previous?: OperatingPeriodTotals | null
  previousLabelAr: string
  components: OperatingComponent[]
  categories: OperatingCategoryRow[]
  page: number; pageSize: number; totalCategoryCount: number
  includeCost: boolean; includeSalaries: boolean; generatedAtUtc: string
}

export interface BridgeLine {
  key: string; labelAr: string; amountText?: string | null
  classification: string; classificationLabelAr: string
  explanationAr: string; drillPath?: string | null
}

export interface ProfitCashBridgeReport {
  from: string; to: string; timeZoneId: string; businessDate: string
  operatingResultText?: string | null; operatingResultComplete: boolean
  incompleteReasonsAr: string[]
  lines: BridgeLine[]; cashFacts: BridgeLine[]
  explainedChangeText?: string | null; cashOpeningText: string; cashClosingText: string
  cashChangeText: string; cashChangeLabelAr: string
  unexplainedResidualText?: string | null; reconciles: boolean
  positionChangeText: string; positionMatchesCashflow: boolean
  undatedMovementCount: number; undatedNetText: string
  includeOwnerCapital: boolean; includeSalaries: boolean; includeCost: boolean
  generatedAtUtc: string
}
