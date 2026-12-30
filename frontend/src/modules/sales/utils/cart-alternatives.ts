import { addExact } from './exact-money'
import type { PosAlternativeItem, PosAlternativeUnit, PosProductSearchResponse } from '../types/sales.types'

export interface AlternativeCartLine {
  key: string
  item: PosProductSearchResponse
  quantityText: string
  priceId: string | null
  unitDefinitionId: string | null
  stockIdentityId: string | null
  discountKind?: 'Fixed' | 'Percentage'
  discountValueText?: string
  discountReason?: string
  priceOverrideText?: string
  priceOverrideReason?: string
}
export function alternativeCartKey(item: PosAlternativeItem, unit: PosAlternativeUnit): string {
  const stockId = item.product.stock.item.stockIdentityId ?? ((item.product.stock.positions?.length ?? 0) === 1 ? item.product.stock.positions![0].id : null)
  return `${item.product.product.id}:${unit.priceId}:${stockId ?? 'default'}`
}
export function addAlternativeToCart<T extends AlternativeCartLine>(lines: readonly T[], item: PosAlternativeItem, unit: PosAlternativeUnit, quantityText = '1'): T[] {
  const key = alternativeCartKey(item, unit)
  const existing = lines.find(line => line.key === key)
  if (existing) return lines.map(line => line.key === key ? { ...line, quantityText: addExact(line.quantityText, quantityText) } : line)
  const stockId = item.product.stock.item.stockIdentityId ?? ((item.product.stock.positions?.length ?? 0) === 1 ? item.product.stock.positions![0].id : null)
  return [...lines, { key, item: item.product, quantityText, priceId: unit.priceId, unitDefinitionId: unit.unitDefinitionId, stockIdentityId: stockId } as T]
}
export function replaceCartLineWithAlternative<T extends AlternativeCartLine>(lines: readonly T[], replaceKey: string, item: PosAlternativeItem, unit: PosAlternativeUnit): T[] {
  const original = lines.find(line => line.key === replaceKey)
  if (!original) return addAlternativeToCart(lines, item, unit)
  const withoutOriginal = lines.filter(line => line.key !== replaceKey)
  return addAlternativeToCart(withoutOriginal, item, unit, original.quantityText)
}
