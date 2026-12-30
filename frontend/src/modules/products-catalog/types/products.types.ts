export type ProductLifecycle = 'Draft' | 'Active' | 'Retired'
/** Derived = price follows the base (largest) unit public price; Manual = fixed price typed by the owner, kept when the base price changes. */
export type PriceKind = 'Derived' | 'Manual'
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
  /** When true every purchase line for this item must carry an expiry date. */
  isExpiryTracked?: boolean
  /** Public (جمهور) price of the base/largest unit, exact decimal text. */
  publicPrice?: string | null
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
  isExpiryTracked?: boolean
  nameEn?: string | null
  scientificNameCandidate?: string | null
  notes?: string | null
  lifecycle?: ProductLifecycle
  identifiers?: ProductIdentifierInput[]
}

export interface UpdateProductRequest {
  nameAr: string
  isExpiryTracked?: boolean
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
  priceKind?: PriceKind
  /** Base unit a Derived price is calculated from; null for the base unit itself. */
  baseUnitDefinitionId?: string | null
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

export interface QuickProductUnitInput {
  unitDefinitionId: string
  /** How many of this unit sit inside one base (largest) unit; "1" for the base unit. Exact decimal text. */
  unitsPerReferenceUnit: string
  /** Exact decimal text. Omitted for Derived smaller units: the server derives it from the base public price. */
  priceText?: string | null
  priceKind: PriceKind
  baseUnitDefinitionId?: string | null
  sellable?: boolean
  purchasable?: boolean
}

/** POST /api/products/quick — one-shot item creation from inside a purchase invoice. */
export interface QuickProductRequest {
  nameAr: string
  nameEn?: string | null
  barcode?: string | null
  isExpiryTracked: boolean
  /** Public (جمهور) price of the base/largest unit, exact decimal text. */
  publicPrice: string
  units: QuickProductUnitInput[]
}

export interface QuickProductUnit {
  unitDefinitionId: string
  unitNameAr: string
  unitsPerReferenceUnit: string
  priceText?: string | null
  priceKind: PriceKind
  baseUnitDefinitionId?: string | null
}

export interface QuickProductResponse extends ProductResponse {
  publicPrice?: string | null
  units?: QuickProductUnit[]
}
