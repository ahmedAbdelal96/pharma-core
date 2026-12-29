export type ProductLifecycle = 'Draft' | 'Active' | 'Retired'
export type UnitEvidenceStatus = 'Unresolved' | 'Approved'
export type ProductIdentifierKind = 'ProductCode' | 'FastCode' | 'InternalCode' | 'PrintBarcode' | 'Other'

export interface ProductIdentifier {
  id: string
  kind: ProductIdentifierKind
  rawValue: string
  normalizedValue: string
  sourceField?: string
  provenance: string
  reviewState: string
  conflictStatus: 'CLEAR' | 'AMBIGUOUS'
  legacySourceSystem?: string
  legacySourceTable?: string
  legacySourceId?: string
}

export interface UnitEvidence {
  status: UnitEvidenceStatus
  unit1Raw?: string
  unit1Part2Raw?: string
  unit1Part3Raw?: string
  saleUnitRaw?: string
  message: string
}

export interface ProductListItem {
  id: string
  legacySourceSystem?: string
  legacySourceTable?: string
  legacySourceId?: string
  nameAr: string
  nameEn?: string
  scientificNameCandidate?: string
  lifecycle: ProductLifecycle
  unitEvidenceStatus: UnitEvidenceStatus
  primaryIdentifier?: string
  identifierCount: number
  hasAmbiguousIdentifier: boolean
  concurrencyToken: number
}

export interface ProductResponse extends ProductListItem {
  notes?: string
  unitEvidence: UnitEvidence
  identifiers: ProductIdentifier[]
  legacyFlags: Record<string, string | undefined>
  legacyReferences: Record<string, number | undefined>
  legacyEvidenceCandidates: Record<string, string | undefined>
  createdByUserId?: string
  updatedByUserId?: string
  createdAtUtc: string
  updatedAtUtc: string
}

export interface ProductIdentifierInput {
  id?: string
  kind: ProductIdentifierKind
  rawValue: string
  sourceField?: string
}

export interface ProductRequest {
  nameAr: string
  nameEn?: string | null
  scientificNameCandidate?: string | null
  notes?: string | null
  lifecycle?: ProductLifecycle
  identifiers?: ProductIdentifierInput[]
}

export interface UpdateProductRequest {
  nameAr: string
  nameEn?: string | null
  scientificNameCandidate?: string | null
  notes?: string | null
  identifiers?: ProductIdentifierInput[]
  concurrencyToken: number
}

export interface ProductIdentifierMatch {
  productId: string
  nameAr: string
  nameEn?: string
  lifecycle: ProductLifecycle
  kind: ProductIdentifierKind
  rawValue: string
  legacySourceId?: string
}

export interface ProductIdentifierResolution {
  outcome: 'NO_MATCH' | 'SINGLE_MATCH' | 'AMBIGUOUS_MATCHES'
  normalizedValue: string
  matches: ProductIdentifierMatch[]
}

export interface DuplicateProductCandidate {
  id: string
  nameAr: string
  nameEn?: string
  legacySourceId?: string
  lifecycle: ProductLifecycle
  matchKind: string
}

export interface ProductHistoryEvent {
  id: string
  occurredAtUtc: string
  eventType: string
  action: string
  result: string
  reason?: string
  actorDisplayName?: string
  beforeJson?: string
  afterJson?: string
}

export interface ProductSalePrice {
  id: string
  productId: string
  unitDefinitionId: string
  unitNameAr: string
  priceText: string
  currency: string
  status: 'Active' | 'Retired'
  effectiveFromUtc: string
  effectiveToUtc?: string | null
}

export interface PagedResult<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
  totalPages?: number
}
