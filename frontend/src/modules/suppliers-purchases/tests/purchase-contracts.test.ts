import { afterEach, describe, expect, it, vi } from 'vitest'
import { purchasesApi } from '../services/purchases.api'
import { productsApi } from '@/modules/products-catalog'
import type { SavePurchaseRequest } from '../types/purchases.types'

const request: SavePurchaseRequest = {
  supplierId: 'sup-1',
  storeLocationId: 'store-1',
  supplierInvoiceNumber: 'INV-77',
  invoiceDate: '2026-12-30',
  paymentMode: 'Credit',
  paidAmount: '0',
  idempotencyKey: 'key-1',
  lines: [{
    catalogProductId: 'prod-1',
    unitDefinitionId: 'unit-box',
    quantityText: '10',
    bonusQuantityText: '2',
    expiryDate: '2028-05-01',
    publicPrice: '100',
    discountPercent: '20',
  }],
}

function stubFetch() {
  const calls: { url: string; method: string; body?: string }[] = []
  vi.stubGlobal('fetch', vi.fn(async (url: string, init?: RequestInit) => {
    calls.push({ url, method: init?.method ?? 'GET', body: typeof init?.body === 'string' ? init.body : undefined })
    return { ok: true, status: 200, headers: new Headers(), json: async () => ({ id: 'purch-1', items: [] }) }
  }))
  return calls
}

describe('fast purchase API contracts', () => {
  afterEach(() => vi.unstubAllGlobals())

  it('uses save / hold / delete-held / update-posted endpoints with decimal-text money', async () => {
    const calls = stubFetch()
    await purchasesApi.save(request)
    await purchasesApi.hold(request)
    await purchasesApi.deleteHeld('purch-9')
    await purchasesApi.updatePosted('purch-9', request)
    expect(calls.map((call) => `${call.method} ${call.url}`)).toEqual([
      'POST /api/purchases/save',
      'POST /api/purchases/hold',
      'DELETE /api/purchases/purch-9/held',
      'PUT /api/purchases/purch-9/posted',
    ])
    const body = JSON.parse(calls[0].body!)
    expect(body.paymentMode).toBe('Credit')
    expect(body.paidAmount).toBe('0')
    expect(body.supplierInvoiceNumber).toBe('INV-77')
    expect(body.lines[0]).toMatchObject({ publicPrice: '100', discountPercent: '20', bonusQuantityText: '2', expiryDate: '2028-05-01' })
  })

  it('looks up supplier items by supplier and search text', async () => {
    const calls = stubFetch()
    await purchasesApi.supplierProductLookup('sup-1', 'بارا')
    expect(calls[0].method).toBe('GET')
    expect(calls[0].url).toContain('/api/purchases/supplier-product-lookup?supplierId=sup-1')
    expect(calls[0].url).toContain(`search=${encodeURIComponent('بارا')}`)
  })

  it('quick-creates a product with expiry flag and derived/manual unit prices', async () => {
    const calls = stubFetch()
    await productsApi.quickCreate({
      nameAr: 'صنف سريع',
      barcode: '6221001',
      isExpiryTracked: true,
      publicPrice: '100',
      units: [
        { unitDefinitionId: 'unit-box', unitsPerReferenceUnit: '1', priceText: '100', priceKind: 'Manual', baseUnitDefinitionId: null },
        { unitDefinitionId: 'unit-strip', unitsPerReferenceUnit: '3', priceText: '33.3333', priceKind: 'Derived', baseUnitDefinitionId: 'unit-box' },
      ],
    })
    expect(calls[0].method).toBe('POST')
    expect(calls[0].url).toBe('/api/products/quick')
    const body = JSON.parse(calls[0].body!)
    expect(body.isExpiryTracked).toBe(true)
    expect(body.units[1]).toMatchObject({ priceKind: 'Derived', baseUnitDefinitionId: 'unit-box' })
  })
})
