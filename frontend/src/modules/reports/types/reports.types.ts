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

export interface ReportDefinition { id: string; version: number; titleAr: string; titleEn: string; purposeAr: string; category: string; icon: string; route: string; requiredPermissions: string[]; available: boolean; supportedExports: string[] }
export interface ReportStoreOption { id: string; nameAr: string; isPrimary: boolean }
export interface ReportCustomerOption { id: string; nameAr: string; code: string }
export interface SalesAnalysisRow { id: string; documentNumber: number; postedAtUtc?: string | null; storeId: string; storeNameAr: string; customerId?: string | null; customerNameAr: string; lineCount: number; totalText: string; currency: string }
export interface SalesAnalysis { from: string; to: string; items: SalesAnalysisRow[]; page: number; pageSize: number; totalCount: number; totalValueText: string; previousTotalCount: number; previousTotalValueText: string; countChangePercentText?: string | null; valueChangePercentText?: string | null; groupBy: 'day' | 'week' | 'month'; dailyTotals: { day: string; invoiceCount: number; valueText: string; heightPercent: number }[]; peakValueText: string; population: string; generatedAtUtc: string }
export interface StockAvailabilityRow { productId: string; productNameAr: string; storeId: string; storeNameAr: string; unitId: string; unitNameAr: string; quantityText?: string | null; exactNumerator?: string | null; exactDenominator?: string | null; expiryDate?: string | null; batchStatus: string; stockStatus: string; evidenceSource: string }
export interface StockAvailability { items: StockAvailabilityRow[]; page: number; pageSize: number; totalCount: number; availableCount: number; establishedZeroCount: number; notEstablishedCount: number; generatedAtUtc: string }
export interface HistoricalSalesRow { id: string; sourceTable: string; sourceRecordId: string; sourceDocumentNumber?: string | null; sourceDocumentDate?: string | null; sourceInsertedAt?: string | null; customerAttribution: string; customerId?: string | null; customerNameAr?: string | null; storeId?: string | null; storeNameAr?: string | null; lineCount: number; mappedProductLineCount: number; population: string; dateBasis: string; cashierSourceId?: string | null; cashierEmployeeLinked: boolean; insertActorSourceId?: string | null; insertActorEmployeeLinked: boolean }
export interface HistoricalSales { items: HistoricalSalesRow[]; page: number; pageSize: number; totalCount: number; totalLineCount: number; mappedProductLineCount: number; unmappedProductLineCount: number; generatedAtUtc: string }
export interface HistoricalSalesCoverage { firstInsertedDate?: string | null; lastInsertedDate?: string | null; documentsWithSourceDate: number }
export interface SavedReportView { id: string; reportId: string; definitionVersion: number; name: string; filters: Record<string, string>; visibleColumns: string[] }
export interface ReportPreferences { favoriteReportIds: string[]; recentReportIds: string[]; savedViews: SavedReportView[]; defaultColumnsByReport: Record<string, string[]>; concurrencyToken: number; updatedAtUtc: string }
