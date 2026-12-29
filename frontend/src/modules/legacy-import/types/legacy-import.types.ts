export interface LegacyBackup {
  readonly fileName: string
  readonly sizeBytes: number
  readonly lastWriteTimeUtc: string
  readonly originalFileName?: string | null
}

export interface LegacyProductArchiveRow {
  sourceTable: string
  rowOrdinal: number
  sourceKey: Record<string, string | null>
  fields: Record<string, string | null>
}

export interface LegacyProductArchiveHistory {
  productId: string
  legacyProductId: string
  items: LegacyProductArchiveRow[]
  page: number
  pageSize: number
  totalCount: number
}

export interface UnifiedLegacyRefresh {
  readonly id: string
  readonly legacyImportRunId: string | null
  readonly backupFileName: string
  readonly mappingVersion: string
  readonly status: 'Running' | 'Completed' | 'Rejected' | 'Failed' | string
  readonly currentStage: string
  readonly sourceStageStatus: string
  readonly productsStageStatus: string
  readonly inventoryStageStatus: string
  readonly businessStageStatus: string
  readonly failureCode: string | null
  readonly sourceLineageId: string | null
  readonly sourceDatabaseName: string | null
  readonly snapshotFingerprint: string | null
  readonly sourceBackupStartedAtUtc: string | null
  readonly sourceCapturedAtUtc: string | null
  readonly isCurrentBaseline: boolean
  readonly productRows: number
  readonly inventoryRows: number
  readonly customerRows: number
  readonly supplierRows: number
  readonly productSupplierRows: number
  readonly financialEvidenceRows: number
  readonly productsResult: LegacyProductPromotion | null
  readonly inventoryResult: LegacyOpeningStockImportResult | null
  readonly businessResult: LegacyBusinessImportResult | null
  readonly attemptCount: number
  readonly startedAtUtc: string
  readonly updatedAtUtc: string
  readonly completedAtUtc: string | null
  readonly lastSuccessfulUpdateAtUtc: string | null
}

export interface LegacyRefreshMode {
  readonly mode: string
  readonly canUpdateAll: boolean
  readonly messageAr: string
}

export interface LegacyImportRun {
  readonly id: string
  readonly status: 'Processing' | 'Completed' | 'Failed'
  readonly backupFileName: string
  readonly sourceDatabaseName: string
  readonly snapshotFingerprint: string
  readonly backupSetPosition: number
  readonly sourceBackupStartedAtUtc: string | null
  readonly capturedAtUtc: string
  readonly isCurrentBaseline: boolean
  readonly mappingVersion: string
  readonly productRowCount: number
  readonly inventoryRowCount: number
  readonly customerRowCount: number
  readonly supplierRowCount: number
  readonly companyRowCount: number
  readonly productSupplierRowCount: number
  readonly financialEvidenceRowCount: number
  readonly archivedTableCount: number
  readonly archivedRowCount: number
  readonly excludedSensitiveColumnCount: number
  readonly newCount: number
  readonly changedCount: number
  readonly unchangedCount: number
  readonly reviewCount: number
  readonly missingCount: number
  readonly startedAtUtc: string
  readonly completedAtUtc: string | null
  readonly failureReason: string | null
  readonly alreadyProcessed: boolean
}

export interface LegacyProductPromotion {
  readonly runId: string
  readonly alreadyProcessed: boolean
  readonly sourceProductCount: number
  readonly importedCount: number
  readonly updatedCount: number
  readonly unchangedCount: number
  readonly reviewCount: number
  readonly missingNameCount: number
  readonly manualCorrectionConflicts: number
  readonly identifierCount: number
  readonly identifierCollisionCount: number
  readonly manufacturerCandidateCount: number
  readonly classificationCandidateCount: number
  readonly unitCandidateCount: number
  readonly referenceConflictCount: number
  readonly packagingDefinitionCount: number
  readonly activePriceCount: number
  readonly elapsedMilliseconds: number
  readonly operationalReadyCount: number
  readonly unresolvedProductCount: number
  readonly unitDictionaryCount: number
  readonly secondaryLevelReviewCount: number
  readonly englishNameFallbackCount: number
  readonly barcodeConflictCount: number
  readonly mappedReferenceCount: number
  readonly operationalChangeCount: number
}

export interface LegacyImportChange {
  readonly id: string
  readonly domain: 'ProductsCatalog' | 'Inventory' | string
  readonly sourceTable: string
  readonly sourceRecordId: string
  readonly displayName: string | null
  readonly changeKind: 'New' | 'Changed' | 'Unchanged' | 'NeedsReview' | 'MissingFromLatestSnapshot' | string
  readonly previousFingerprint: string | null
  readonly currentFingerprint: string | null
  readonly reviewReason: string
  readonly createdAtUtc: string
}

export interface PagedLegacyImportChanges {
  readonly items: readonly LegacyImportChange[]
  readonly page: number
  readonly pageSize: number
  readonly totalCount: number
  readonly totalPages: number
}

export interface LegacyProductReadiness {
  readonly productId: string
  readonly sourceProductId: string
  readonly productCode: string | null
  readonly nameAr: string
  readonly nameEn: string | null
  readonly lifecycle: string
  readonly operationalStatus: string
  readonly reviewReason: string | null
  readonly unit1SourceId: string | null
  readonly factor2Raw: string | null
  readonly factor3Raw: string | null
  readonly price1Raw: string | null
  readonly price2Raw: string | null
  readonly price3Raw: string | null
}

export interface PagedLegacyProductReadiness {
  readonly items: readonly LegacyProductReadiness[]
  readonly page: number
  readonly pageSize: number
  readonly totalCount: number
  readonly totalPages: number
}

export interface LegacyOpeningStockImportResult {
  readonly runId: string
  readonly sourceRows: number
  readonly importedRows: number
  readonly exceptionRows: number
  readonly positions: number
  readonly stores: number
  readonly primaryStoreCount: number
  readonly importedQuantity: number
  readonly refreshedPositions: number
  readonly movementProtectedPositions: number
  readonly exceptions: readonly { readonly sourceRecordId: string; readonly reason: string }[]
}

export interface LegacyBusinessImportException { readonly sourceTable: string; readonly sourceRecordId: string; readonly reason: string }
export interface LegacyBusinessImportResult {
  readonly runId: string
  readonly applied: boolean
  readonly companyReferencesPreserved: number
  readonly financialEvidenceRowsPreserved: number
  readonly customers: { readonly sourceRows: number; readonly readyRows: number; readonly importedRows: number; readonly updatedRows: number; readonly unchangedRows: number; readonly reviewRows: number; readonly exceptions: readonly { readonly sourceRecordId: string; readonly reason: string }[] }
  readonly suppliers: { readonly supplierSourceRows: number; readonly supplierReadyRows: number; readonly suppliersImported: number; readonly suppliersUpdated: number; readonly suppliersUnchanged: number; readonly productSupplierSourceRows: number; readonly productSupplierReadyRows: number; readonly productSuppliersImported: number; readonly productSuppliersUpdated: number; readonly productSuppliersUnchanged: number; readonly reviewRows: number; readonly exceptions: readonly { readonly sourceTable: string; readonly sourceRecordId: string; readonly reason: string }[] }
  readonly exceptionCount: number
  readonly exceptions: readonly LegacyBusinessImportException[]
  readonly purchases: { readonly documentsImported: number; readonly purchaseDocuments: number; readonly returnDocuments: number; readonly linesImported: number; readonly temporaryHeadersPreserved: number; readonly temporaryLinesPreserved: number; readonly exceptions: number; readonly unmappedSuppliers: number; readonly unmappedStores: number; readonly unmappedProducts: number; readonly unresolvedUnits: number; readonly unlinkedLines: number; readonly exceptionDetails: readonly { readonly sourceTable: string; readonly sourceRecordId: string; readonly reason: string }[] }
  readonly sales: { readonly documentsImported: number; readonly saleDocuments: number; readonly returnDocuments: number; readonly linesImported: number; readonly mappedCustomers: number; readonly anonymousWalkInSales: number; readonly unmappedCustomers: number; readonly mappedStores: number; readonly unmappedStores: number; readonly mappedProducts: number; readonly unmappedProducts: number; readonly mappedCashiers: number; readonly unmappedCashiers: number; readonly mappedInsertActors: number; readonly unmappedInsertActors: number; readonly linkedReturnLines: number; readonly unlinkedReturnLines: number; readonly duplicateOriginalLineReferences: number; readonly exceptions: number; readonly repeatedRowsUpdated: number; readonly financialEvidenceRowsPreserved: number; readonly classificationsPreserved: number; readonly historicalEmployeeRecordsPreserved: number; readonly exceptionDetails: readonly { readonly sourceTable: string; readonly sourceRecordId: string; readonly reason: string }[] }
  readonly financial: { readonly archivedRows: number; readonly createdRows: number; readonly unchangedRows: number; readonly financialTransactions: number; readonly partyHistoryRows: number; readonly accountDefinitions: number; readonly cashLocationDefinitions: number; readonly bankDefinitions: number; readonly adjustmentReasons: number; readonly relationshipOccurrences: number; readonly matchedRelationships: number; readonly unmatchedRelationships: number; readonly reusedFinancialIds: number; readonly rowsAwaitingReview: number; readonly amountComparisonCounts: Readonly<Record<string, number>>; readonly exceptions: readonly string[] }
}
