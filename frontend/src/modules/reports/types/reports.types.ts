export interface ReportDashboard {
  from: string; to: string; bucket: string; generatedAtUtc: string; postedSalesCount: number; postedSalesValueText: string; postedSalesLines: number;
  previousSalesCount: number; previousSalesValueText: string;
  postedReturnsCount: number; postedPurchaseReceiptsCount: number; availableStockPositions: number; zeroStockPositions: number;
  expiredPositions: number; nearExpiryPositions: number; dailySales: { day: string; invoiceCount: number; valueText: string; heightPercent: number }[];
  topProducts: { productId: string; nameAr: string; lineCount: number; valueText: string }[]; unavailableMetrics: string[];
}
export interface ReportFinancialSummary { activeCashAccounts: number; confirmedCashBalanceText: string; customerReceivableText: string; supplierPayableText: string; pendingOpeningBalances: number; reconciliationExceptions: number }
export interface ReportMigrationSummary { legacyFinancialEvidenceRows: number; legacyFinancialReviewRows: number; sourceSalesRows: number; sourcePurchaseRows: number; lastSuccessfulLegacyRefreshUtc?: string | null }
export interface ReportStockRow { productId: string; productNameAr: string; storeId: string; storeNameAr: string; unitId: string; unitNameAr: string; quantityText: string; expiryDate?: string | null; status: string; sourceKind?: string | null }
export interface ReportEmployeePerformance { userId?: string | null; name: string; salesCount: number; salesValueText: string; returnsCount: number }
