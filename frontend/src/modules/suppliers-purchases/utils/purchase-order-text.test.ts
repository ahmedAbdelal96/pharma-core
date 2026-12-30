import { describe, expect, it } from 'vitest'
import { purchaseOrderCopyText, purchaseOrderPrintMarkup } from './purchase-order-text'
import type { PurchaseOrder } from '../types/purchase-orders.types'

const order: PurchaseOrder = {
  id: 'o1', orderNumber: 'ORD-1', supplierId: 's1', supplierNameAr: 'مورد <أ>', storeLocationId: 'store1',
  storeNameAr: 'المخزن الرئيسي', status: 'PartiallyReceived', notes: 'ابعت <بسرعة>', createdAtUtc: '2026-12-30T00:00:00Z',
  updatedAtUtc: '2026-12-30T00:00:00Z', concurrencyToken: 1,
  lines: [{ id: 'l1', lineNumber: 1, productId: 'p1', productNameAr: 'صنف <ب>', barcode: '123', unitDefinitionId: 'box', unitNameAr: 'علبة', orderedQuantityText: '5', reservedQuantityText: '1', receivedQuantityText: '2', remainingQuantityText: '2', expectedPublicPriceText: '100', expectedDiscountPercentText: '20', sourceKind: 'Manual', allocations: [] }],
}

describe('purchase order copy/print', () => {
  it('copies remaining quantity and expected terms in plain Arabic', () => {
    const text = purchaseOrderCopyText(order)
    expect(text).toContain('طلبية نواقص ORD-1')
    expect(text).toContain('2 علبة')
    expect(text).toContain('خصم متوقع 20%')
  })
  it('escapes print markup', () => {
    const markup = purchaseOrderPrintMarkup(order)
    expect(markup).toContain('&lt;أ&gt;')
    expect(markup).toContain('&lt;ب&gt;')
    expect(markup).not.toContain('صنف <ب>')
  })
})
