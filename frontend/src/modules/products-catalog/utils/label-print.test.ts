import { describe, expect, it } from 'vitest'
import { buildProductLabelsMarkup } from './label-print'
import type { ProductLabelQueueItem } from '../types/product-operations.types'

const item: ProductLabelQueueItem = {
  id: 'label-1', productId: 'p1', productNameAr: '<صنف>', productNameEn: 'Item & Co',
  unitDefinitionId: 'box', unitNameAr: 'علبة', priceText: '125', barcodeValue: '622100000001',
  barcodeMissing: false, barcodePrintable: true, expiryDate: '2028-05-01', batchReference: 'B<1>',
  quantity: 2, status: 'Pending', source: 'BulkPrice', createdAtUtc: '2026-12-30T00:00:00Z',
  pharmacyName: 'صيدلية <النور>', pharmacyPhone: '01012345678', itemCode: '7758', supplierCode: '1',
}

describe('product label print markup', () => {
  it('escapes text, repeats quantity, and includes real price/expiry/batch', () => {
    const markup = buildProductLabelsMarkup([item])
    expect(markup.match(/data-printable-kind="product-label"/g)).toHaveLength(2)
    expect(markup).toContain('&lt;صنف&gt;')
    expect(markup).toContain('125')
    expect(markup).toContain('05/28')
    expect(markup).toContain('7758')
    expect(markup).not.toContain('B&lt;1&gt;') // batch hidden in Ahmed default layout
    expect(markup).toContain('622100000001')
    expect(markup).not.toContain('<صنف>')
  })

  it('never invents a barcode when missing', () => {
    const markup = buildProductLabelsMarkup([{ ...item, quantity: 1, barcodeValue: null, barcodeMissing: true, barcodePrintable: false }])
    expect(markup).toContain('مفيش باركود قابل للطباعة')
    expect(markup).not.toContain('622100000001')
  })
})
