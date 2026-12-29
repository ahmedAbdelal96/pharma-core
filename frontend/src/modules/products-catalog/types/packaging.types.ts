export type UnitDefinitionLifecycle = 'Active' | 'Inactive'
export type PackagingDefinitionStatus = 'Draft' | 'Approved' | 'Superseded' | 'Rejected'
export type PackagingValidationStatus = 'Unresolved' | 'Valid' | 'Invalid' | 'Exception'

export interface UnitDefinition {
  id: string
  nameAr: string
  nameEn?: string
  code?: string
  lifecycle: UnitDefinitionLifecycle
  provenance: string
  legacySourceId?: string
  concurrencyToken?: number
}

export interface PackagingLevel {
  id?: string
  levelOrder: number
  unit: UnitDefinition
  unitDefinitionId?: string
  unitsPerReferenceUnit: string
  sellable: boolean
  purchasable: boolean
  sourceEvidenceStatus?: string
}

export interface PackagingValidation {
  status: PackagingValidationStatus
  errors: string[]
  warnings: string[]
}

export interface ProductPackagingDefinition {
  id: string
  productId: string
  versionNumber: number
  status: PackagingDefinitionStatus
  validationStatus: PackagingValidationStatus
  provenance: string
  effectiveFromUtc?: string
  effectiveToUtc?: string
  levels: PackagingLevel[]
  validation: PackagingValidation
  createdByUserId?: string
  approvedByUserId?: string
  createdAtUtc: string
  updatedAtUtc: string
  concurrencyToken: number
}

export interface PackagingHistoryItem {
  id: string
  versionNumber: number
  status: PackagingDefinitionStatus
  validationStatus: PackagingValidationStatus
  effectiveFromUtc?: string
  effectiveToUtc?: string
  createdAtUtc: string
  approvedByUserId?: string
}

export interface PackagingConversionResult {
  outcome: 'EXACT' | 'EXACT_RATIONAL' | 'UNRESOLVED'
  inputQuantity: string
  fromLevel: number
  toLevel: number
  exactNumerator?: string
  exactDenominator?: string
  decimalQuantity?: string
  requiresRounding: boolean
  message: string
  definitionId: string
  versionNumber: number
}

export interface PackagingSnapshot {
  productId: string
  definitionId: string
  versionNumber: number
  levels: PackagingLevel[]
  snapshotRule: string
}
