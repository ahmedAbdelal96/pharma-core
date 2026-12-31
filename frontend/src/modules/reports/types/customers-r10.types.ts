// R10 customer reports. Money arrives as exact decimal text from the backend;
// null means masked by permission or unknown — never a hidden zero, and the
// frontend never recalculates a balance or total.
export interface CustomerReportRow {
  id: string; code: string; nameAr: string; nameEn?: string | null
  isActive: boolean; creditEligible: boolean
  phone?: string | null; mobile?: string | null; address?: string | null
  createdAtUtc: string
  signedBalanceText?: string | null; dueFromText?: string | null; dueToText?: string | null
  direction?: string | null; directionLabelAr?: string | null
  creditLimitText?: string | null; limitState?: string | null; limitStateLabelAr?: string | null
  utilizationPercentText?: string | null
  oldestBalanceAgeDays?: number | null; oldestBalanceDate?: string | null
  lastPurchaseAtUtc?: string | null; lastCollectionAtUtc?: string | null
  lastDepositAtUtc?: string | null; lastReturnAtUtc?: string | null
  lastActivityAtUtc?: string | null
  periodInvoiceCount: number; periodSalesText: string; periodAverageInvoiceText?: string | null
  periodReturnsCommercialText: string; periodUnknownReturnLines: number; periodDiscountsText: string
  periodCollectionsText?: string | null; periodDepositsText?: string | null
  periodCreditCreatedText?: string | null; periodCreditConsumptionText?: string | null
  isNew: boolean; isDormant: boolean; daysSinceLastPurchase?: number | null
}

export interface CustomersReportTotals {
  customerCount: number; activeCount: number; inactiveCount: number
  dueFromCount?: number | null; dueToCount?: number | null; settledCount?: number | null
  dueFromTotalText?: string | null; dueToTotalText?: string | null; netTotalText?: string | null
  overLimitCount?: number | null; nearLimitCount?: number | null
  openLimitCount?: number | null; withLimitCount?: number | null
  newCount: number; dormantCount: number
  periodInvoiceCount: number; periodSalesText: string
  periodReturnsCommercialText: string; periodUnknownReturnLines: number; periodDiscountsText: string
  periodCollectionsText?: string | null; periodDepositsText?: string | null
  periodCreditCreatedText?: string | null; periodCreditConsumptionText?: string | null
}

export interface CustomerTopEntry { id: string; nameAr: string; code: string; amountText: string }

export interface CustomersReport {
  from: string; to: string; timeZoneId: string; balanceAsOf: string
  items: CustomerReportRow[]; page: number; pageSize: number; totalCount: number
  totals: CustomersReportTotals
  topDebtors?: CustomerTopEntry[] | null; topBuyers: CustomerTopEntry[]
  includeContact: boolean; includeBalance: boolean; includeCollections: boolean
  generatedAtUtc: string
}

export interface CustomerStatementRow {
  id: string; kind: string; labelAr: string; occurredAtUtc: string
  businessDate?: string | null; isUndated: boolean
  documentId?: string | null; documentNumber?: number | null; documentTotalText?: string | null
  effectText?: string | null; runningBalanceText?: string | null; runningDirectionLabelAr?: string | null
  method?: string | null; methodLabelAr?: string | null; accountName?: string | null
  employeeUserId?: string | null; employeeName?: string | null; detailAr?: string | null
}

export interface CustomerStatement {
  from: string; to: string; timeZoneId: string
  customerId: string; customerCode: string; customerNameAr: string; isActive: boolean
  phone?: string | null; mobile?: string | null
  creditLimitText?: string | null; limitStateLabelAr?: string | null
  openingBalanceText?: string | null; periodEffectText?: string | null
  closingBalanceText?: string | null; closingDirectionLabelAr?: string | null
  periodDebitText?: string | null; periodCreditText?: string | null
  periodEventCount: number
  items: CustomerStatementRow[]; page: number; pageSize: number; totalCount: number
  includeContact: boolean; includeBalance: boolean; includeCollections: boolean; includeEmployee: boolean
  generatedAtUtc: string
}

export interface CustomerAgingBucket {
  key: string; labelAr: string
  dueFromAmountText?: string | null; dueFromCustomerCount?: number | null
  dueToAmountText?: string | null; dueToCustomerCount?: number | null
}

export interface CustomerAgingRow {
  id: string; code: string; nameAr: string; isActive: boolean
  direction?: string | null; directionLabelAr?: string | null
  signedBalanceText?: string | null; dueFromText?: string | null; dueToText?: string | null
  dueFromBucketsText: (string | null)[]; dueToBucketsText: (string | null)[]
  oldestBalanceAgeDays?: number | null; oldestBalanceDate?: string | null
}

export interface CustomerAging {
  asOf: string; timeZoneId: string; buckets: CustomerAgingBucket[]
  dueFromTotalText?: string | null; dueFromCustomerCount?: number | null
  dueToTotalText?: string | null; dueToCustomerCount?: number | null; netTotalText?: string | null
  items: CustomerAgingRow[]; page: number; pageSize: number; totalCount: number
  includeBalance: boolean; generatedAtUtc: string
}

export interface CustomerCollectionRow {
  movementId: string; kind: string; labelAr: string; occurredAtUtc: string
  businessDate?: string | null; isUndated: boolean
  customerId: string; customerNameAr: string; customerCode: string
  amountText?: string | null; allocatedAmountText?: string | null; creditCreatedAmountText?: string | null
  method: string; methodLabelAr: string; accountId: string; accountName: string
  employeeUserId?: string | null; employeeName?: string | null; operatorReference?: string | null
}

export interface CustomerCollectionsGroup {
  key: string; labelAr: string; count: number
  grossAmountText?: string | null; reversalAmountText?: string | null; netAmountText?: string | null
}

export interface CustomerCollectionsTotals {
  collectionCount: number; depositCount: number; reversalCount: number
  grossCollectionsText?: string | null; reversalsText?: string | null; netCollectionsText?: string | null
  depositsText?: string | null; creditCreatedText?: string | null
  undatedCount: number; undatedAmountText?: string | null
}

export interface CustomerCollections {
  from: string; to: string; timeZoneId: string
  items: CustomerCollectionRow[]; page: number; pageSize: number; totalCount: number
  totals: CustomerCollectionsTotals
  byMethod: CustomerCollectionsGroup[]; byAccount: CustomerCollectionsGroup[]
  byEmployee: CustomerCollectionsGroup[]
  includeCollections: boolean; includeEmployee: boolean; generatedAtUtc: string
}
