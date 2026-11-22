import type { BackendPagedResult } from '@/common/types/grid.types'
import type { PackagingSnapshot } from '@/modules/products-catalog'

export type ProductLifecycle = 'Draft' | 'Active' | 'Retired'
export type UnitEvidenceStatus = 'Unresolved' | 'Approved'

export interface InventoryStockItem {
  productId: string
  nameAr: string
  nameEn?: string
  lifecycle: ProductLifecycle
  primaryIdentifier?: string
  identifierCount: number
  hasAmbiguousIdentifier: boolean
  unitEvidenceStatus: UnitEvidenceStatus
  unitEvidenceMessage: string
  stockStatus: 'NOT_ESTABLISHED'
  quantity: number | null
  quantityUnit?: string
  storeScopeStatus: 'NOT_ESTABLISHED'
  evidenceSource: 'NO_APPROVED_OPENING_BALANCE'
  unresolvedReasons: string[]
}

export interface InventoryStockDetail {
  item: InventoryStockItem
  historyStatus: 'NOT_ESTABLISHED'
  historyMessage: string
  approvedPackaging?: PackagingSnapshot
}

export type InventoryStockPage = BackendPagedResult<InventoryStockItem>
