export type OwnerDashboardPeriod = 'today' | 'yesterday' | 'last7days' | 'thisMonth' | 'lastMonth' | 'custom'
export interface OwnerDashboardParams {
  period?: OwnerDashboardPeriod
  from?: string
  to?: string
  productSearch?: string
  productSortBy?: 'value' | 'quantity' | 'name' | 'invoices'
  productSortDirection?: 'asc' | 'desc'
  productPage?: number
  productPageSize?: number
}
export interface OwnerDashboardSales {
  invoiceCount: number; grossInvoiceValueText: string; productLineValueText: string
  serviceIncomeText: string; discountsText: string
  returnsCount: number; returnsValueText: string; unresolvedReturnCount: number
  netSalesText: string; netSalesUnavailableReasonAr: string | null
}
export interface OwnerDashboardCollections { amountText: string; collectionCount: number; undatedCollectionCount: number; undatedAmountText: string }
export interface OwnerDashboardPurchases { postedInvoiceCount: number; postedInvoiceValueText: string; postedReceiptCount: number }
export interface OwnerDashboardHeld {
  // Null side = no permission for that side; never rendered as zero.
  heldSalesCount: number | null; heldSalesKnownValueText: string | null; heldSalesUnknownValueCount: number | null
  oldestHeldSaleAtUtc: string | null; oldestHeldSaleAgeDays: number | null
  heldPurchasesCount: number | null; heldPurchasesValueText: string | null
  oldestHeldPurchaseAtUtc: string | null; oldestHeldPurchaseAgeDays: number | null
  postingFailedPurchasesCount: number | null
}
export interface OwnerDashboardCashSlice { type: string; typeLabelAr: string; currency: string; isActive: boolean; accountCount: number; balanceText: string }
export interface OwnerDashboardCash {
  operatingEgpBalanceText: string; byType: OwnerDashboardCashSlice[]
  inactiveAccountsWithBalance: number; inactiveBalanceText: string
  nonEgp: OwnerDashboardCashSlice[]; pendingOpeningBalances: number; reconciliationExceptions: number
}
export interface OwnerDashboardPartyBalances {
  positiveDirectionText: string; positiveCount: number
  negativeDirectionText: string; negativeCount: number; netText: string
}
export interface OwnerDashboardInventory {
  shortagesCount: number | null; automaticShortagesCount: number | null; manualShortagesCount: number | null
  expiredCount: number; nearExpiryCount: number; unknownExpiryCount: number
  expiryHorizonDays: number; expiryHorizonEndDate: string
}
export interface OwnerDashboardProductRow {
  productId: string; productNameAr: string; unitId: string; unitNameAr: string
  quantityText: string; lineValueText: string; invoiceCount: number; saleLineCount: number
}
export interface OwnerDashboardProducts {
  items: OwnerDashboardProductRow[]; page: number; pageSize: number; totalCount: number
  filteredLineValueText: string; filteredInvoiceCount: number; sortBy: string; sortDirection: string
}
export interface OwnerDashboard {
  period: string; periodLabelAr: string; from: string; to: string; businessDate: string
  timeZoneId: string; generatedAtUtc: string
  sales: OwnerDashboardSales | null; collections: OwnerDashboardCollections | null
  purchases: OwnerDashboardPurchases | null; held: OwnerDashboardHeld | null
  cash: OwnerDashboardCash | null; customers: OwnerDashboardPartyBalances | null
  suppliers: OwnerDashboardPartyBalances | null; inventory: OwnerDashboardInventory | null
  products: OwnerDashboardProducts | null
  alerts: { totalCount: number; criticalCount: number; warningCount: number } | null
}
