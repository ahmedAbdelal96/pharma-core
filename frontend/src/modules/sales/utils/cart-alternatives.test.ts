import { describe, expect, it } from 'vitest'
import { addAlternativeToCart, replaceCartLineWithAlternative, type AlternativeCartLine } from './cart-alternatives'
import type { PosAlternativeItem, PosAlternativeUnit, PosProductSearchResponse } from '../types/sales.types'

const product = (id: string, nameAr: string): PosProductSearchResponse => ({
  product: { id, nameAr, lifecycle: 'Active', unitEvidenceStatus: 'Approved', unitEvidenceMessage: '', primaryIdentifier: id, identifierCount: 1, hasAmbiguousIdentifier: false },
  prices: [{ id: `${id}-price`, productId: id, unitDefinitionId: 'box', unitNameAr: 'علبة', priceText: '50', currency: 'EGP', status: 'Active', effectiveFromUtc: '2026-12-30T00:00:00Z', createdAtUtc: '2026-12-30T00:00:00Z', concurrencyToken: 1 }],
  stock: { item: { stockStatus: 'AVAILABLE', stockIdentityId: `${id}-stock`, quantity: '10', quantityDisplay: '10' }, positions: [] } as PosProductSearchResponse['stock'],
})
const alternative: PosAlternativeItem = {
  product: product('alt', 'بديل'), matchSummaryAr: 'نفس المادة والتركيز والشكل حسب البيانات الموثقة',
  differencesAr: ['مش إثبات تكافؤ علاجي'], nearestExpiryDate: '2028-05-01',
  sellableUnits: [{ unitDefinitionId: 'box', unitNameAr: 'علبة', priceId: 'alt-price', priceText: '50', sellableQuantityText: '10', nearestExpiryDate: '2028-05-01' }],
}
const unit: PosAlternativeUnit = alternative.sellableUnits[0]
const original: AlternativeCartLine = { key: 'source:price:stock', item: product('source', 'الأصلي'), quantityText: '2', priceId: 'source-price', unitDefinitionId: 'box', stockIdentityId: 'source-stock', discountKind: 'Percentage', discountValueText: '10', priceOverrideText: '40' }

describe('POS alternative cart actions', () => {
  it('adds chosen unit and merges identical alternative lines', () => {
    const once = addAlternativeToCart([], alternative, unit)
    const twice = addAlternativeToCart(once, alternative, unit)
    expect(twice).toHaveLength(1)
    expect(twice[0]).toMatchObject({ quantityText: '2', priceId: 'alt-price', unitDefinitionId: 'box' })
  })
  it('replaces preserving quantity but resetting discount and price override', () => {
    const replaced = replaceCartLineWithAlternative([original], original.key, alternative, unit)
    expect(replaced).toHaveLength(1)
    expect(replaced[0].quantityText).toBe('2')
    expect(replaced[0].item.product.id).toBe('alt')
    expect(replaced[0].discountKind).toBeUndefined()
    expect(replaced[0].priceOverrideText).toBeUndefined()
  })
})
