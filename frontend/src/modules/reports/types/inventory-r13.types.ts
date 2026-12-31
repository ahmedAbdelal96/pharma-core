export interface R13Action { kind: string; labelAr: string; path: string }
export interface R13UnitQuantity { unitId: string; unitNameAr: string; quantityText: string }

export interface StockMovementRow {
  movementId: string; effectiveAtUtc: string; businessDate: string
  productId: string; productNameAr: string; productNameEn?: string | null; itemCode?: string | null
  storeId: string; storeNameAr: string; stockIdentityId: string; unitId: string; unitNameAr: string
  expiryDate?: string | null; batchReference?: string | null; batchStatus: string
  movementType: string; movementTypeLabelAr: string; isReversal: boolean; isCountCorrection: boolean
  lossReason?: string | null; lossReasonLabelAr?: string | null
  quantityText: string; direction: string; affectsBalance: boolean; balanceEffectNoteAr?: string | null
  requestedQuantityText?: string | null; requestedUnitId?: string | null; requestedUnitNameAr?: string | null
  runningBalanceText?: string | null; balanceBeforeText?: string | null; balanceAfterText?: string | null
  sourceModule: string; sourceDocumentId: string; sourceLineId?: string | null
  sourceLabelAr?: string | null; sourcePath?: string | null
  actorUserId?: string | null; actorName?: string | null; reason?: string | null
  costStatus?: string | null; costStatusLabelAr?: string | null; knownCostValueText?: string | null
}
export interface StockMovementIdentitySummary {
  stockIdentityId: string; productId: string; productNameAr: string; storeId: string; storeNameAr: string
  unitId: string; unitNameAr: string; expiryDate?: string | null; batchReference?: string | null
  batchStatus: string; stockStatus: string; openingText: string; inText: string; outText: string
  adjustmentNetText: string; reversalNetText: string; nonBalanceReturnText: string; closingText: string
  currentBalanceText?: string | null; unexplainedDifferenceText?: string | null; reconcilesToCurrent: boolean
  referenceQuantityText?: string | null; referenceUnitNameAr?: string | null; referenceNoteAr?: string | null
  movementCount: number
}
export interface StockMovementsReport {
  from: string; to: string; timeZoneId: string; businessDate: string
  items: StockMovementRow[]; page: number; pageSize: number; totalCount: number
  totals: {
    movementCount: number; productCount: number; identityCount: number
    byType: { movementType: string; movementTypeLabelAr: string; unitId: string; unitNameAr: string; count: number; inQuantityText: string; outQuantityText: string; netQuantityText: string }[]
    netByUnit: R13UnitQuantity[]; reversalCount: number; countCorrectionCount: number; nonBalanceReturnCount: number
    knownCostValueText?: string | null; knownCostCount?: number | null; unknownCostCount?: number | null
  }
  identities: StockMovementIdentitySummary[]
  includeCost: boolean; includeEmployee: boolean; generatedAtUtc: string
}

export interface StocktakeVarianceLine {
  lineId: string; beforeExpiryDate?: string | null; afterExpiryDate?: string | null; batchReference?: string | null
  expectedText: string; countedText: string; varianceText: string; componentsText: string
  knownVarianceValueText?: string | null; varianceValueStatusLabelAr?: string | null
}
export interface StocktakeVarianceRow {
  itemId: string; sessionId: string; sessionKind: string; sessionKindLabelAr: string
  sessionStatus: string; sessionStatusLabelAr: string
  productId: string; productNameAr: string; itemCode?: string | null; storeId: string; storeNameAr: string
  referenceUnitNameAr: string; countedAtUtc: string; businessDate: string
  expectedText: string; countedText: string; varianceText: string; varianceKind: string
  knownVarianceValueText?: string | null; varianceValueStatus?: string | null; varianceValueStatusLabelAr?: string | null
  salesDuringCountText: string; salesDuringCountMovements: number
  lines: StocktakeVarianceLine[]
  countedByUserId?: string | null; countedByName?: string | null; sessionPath: string; movementCardPath: string
}
export interface StocktakeSessionSummary {
  sessionId: string; sessionKindLabelAr: string; sessionStatus: string; sessionStatusLabelAr: string
  storeId: string; storeNameAr: string; createdAtUtc: string; ageDays: number
  scopeProductCount: number; countedProductCount: number; uncountedProductCount: number
  completionPercentText?: string | null; isOpen: boolean; sessionPath: string
}
export interface StocktakeVariancesReport {
  from: string; to: string; timeZoneId: string; businessDate: string
  items: StocktakeVarianceRow[]; page: number; pageSize: number; totalCount: number
  totals: {
    itemCount: number; productCount: number; sessionCount: number
    shortageItemCount: number; overageItemCount: number; zeroVarianceItemCount: number
    shortageQuantityText: string; overageQuantityText: string; netVarianceText: string
    knownShortageValueText?: string | null; knownOverageValueText?: string | null; knownNetVarianceValueText?: string | null
    knownValueItemCount?: number | null; unknownValueItemCount?: number | null
    salesDuringCountText: string; uncountedProductCount: number; openSessionCount: number
  }
  sessions: StocktakeSessionSummary[]
  includeCost: boolean; includeEmployee: boolean; generatedAtUtc: string
}

export interface ShortageReportRow {
  rowKey: string; category: string; categoryLabelAr: string
  productId: string; productNameAr: string; itemCode?: string | null
  storeId: string; storeNameAr: string; unitId: string; unitNameAr: string
  sellableText?: string | null; sellableStatus: string; sellableStatusLabelAr: string
  minimumText?: string | null; targetText?: string | null
  manualRequestedText?: string | null; manualRemainingText?: string | null; manualSourceLabelAr?: string | null
  suggestedText?: string | null; suggestedBasisLabelAr?: string | null
  onOrderOrderedText: string; onOrderReservedText: string; onOrderReceivedText: string
  onOrderRemainingText: string; openOrderCount: number
  suggestedAfterOnOrderText?: string | null
  lastSaleAtUtc?: string | null; lastPurchaseAtUtc?: string | null
  demandPerDayText?: string | null; coverageDaysText?: string | null; demandBasisLabelAr?: string | null
  supplierId?: string | null; supplierNameAr?: string | null; supplierCode?: string | null
  expectedOrderValueText?: string | null; expectedOrderValueStatusLabelAr?: string | null
  oldestShortageAtUtc?: string | null; ageDays: number
  actions: R13Action[]
}
export interface ShortagesReport {
  timeZoneId: string; businessDate: string
  items: ShortageReportRow[]; page: number; pageSize: number; totalCount: number
  totals: {
    rowCount: number; automaticCount: number; manualCount: number; zeroWithoutMinimumCount: number
    unknownStockCount: number; outOfStockCount: number
    knownExpectedOrderValueText?: string | null; knownExpectedValueCount: number; unknownExpectedValueCount: number
  }
  includeCost: boolean; includeSupplier: boolean; generatedAtUtc: string
}
