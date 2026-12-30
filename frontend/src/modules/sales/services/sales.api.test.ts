import { beforeEach, describe, expect, it, vi } from 'vitest'

const apiClient = vi.hoisted(() => ({
  get: vi.fn(),
  post: vi.fn(),
  put: vi.fn(),
  delete: vi.fn(),
}))

vi.mock('@/common/api/api-client', () => ({ apiClient }))

import { salesApi } from './sales.api'

describe('sales API contracts', () => {
  beforeEach(() => {
    vi.clearAllMocks()
  })

  it('sends additional charges and heldSaleId on checkout', async () => {
    apiClient.post.mockResolvedValue({ id: 'sale-1' })
    const request = {
      storeLocationId: 'store-1',
      customerId: 'c1',
      idempotencyKey: 'key-1',
      additionalCharges: [{ description: 'حقنة', amountText: '20' }],
      heldSaleId: 'held-1',
      lines: [{ productId: 'p1', unitDefinitionId: 'box', quantityText: '1' }],
    }
    await salesApi.checkout(request)
    expect(apiClient.post).toHaveBeenCalledWith('/sales/checkout', request, { activity: 'user' })
  })

  it('uses held sale CRUD and complete endpoints', async () => {
    apiClient.get.mockResolvedValue([])
    apiClient.post.mockResolvedValue({ id: 'held-1', lines: [] })
    apiClient.put.mockResolvedValue({ id: 'held-1', lines: [] })
    apiClient.delete.mockResolvedValue(null)
    const heldRequest = {
      storeLocationId: 'store-1',
      paymentMethod: 'Credit' as const,
      additionalCharges: [{ description: 'خدمة', amountText: '30' }],
      idempotencyKey: 'held-key',
      lines: [],
    }
    await salesApi.heldSales()
    await salesApi.createHeldSale(heldRequest)
    await salesApi.updateHeldSale('held-1', heldRequest)
    await salesApi.cancelHeldSale('held-1')
    await salesApi.completeHeldSale('held-1', {
      idempotencyKey: 'key-1',
      customerId: 'c1',
      allocations: [{ method: 'Credit', amountText: '230' }],
    })
    expect(apiClient.get).toHaveBeenCalledWith('/sales/held', { activity: 'background' })
    expect(apiClient.post).toHaveBeenCalledWith('/sales/held', heldRequest, { activity: 'user' })
    expect(apiClient.put).toHaveBeenCalledWith('/sales/held/held-1', heldRequest, { activity: 'user' })
    expect(apiClient.delete).toHaveBeenCalledWith('/sales/held/held-1', { activity: 'user' })
    expect(apiClient.post).toHaveBeenCalledWith(
      '/sales/held/held-1/complete',
      expect.objectContaining({ idempotencyKey: 'key-1', customerId: 'c1' }),
      { activity: 'user' },
    )
  })

  it('searches returns by item/barcode and reads customer balance', async () => {
    apiClient.get
      .mockResolvedValueOnce({ product: null, invoices: [] })
      .mockResolvedValueOnce({ balanceText: '-500' })
    await salesApi.returnSearch('622300 123')
    const balance = await salesApi.customerBalance('c1')
    expect(apiClient.get).toHaveBeenNthCalledWith(
      1,
      '/sales/returns/search?search=622300+123',
      { activity: 'user' },
    )
    expect(apiClient.get).toHaveBeenNthCalledWith(
      2,
      '/cash-financial/customers/c1/balance',
      { activity: 'user' },
    )
    expect(balance).toMatchObject({ signedOwedText: '-500', creditText: '500' })
  })

  it('allows a return without invoice and without an explicit refund amount', async () => {
    apiClient.post.mockResolvedValue({ id: 'return-1', documentNumber: 3 })
    const request = {
      originalSaleId: null,
      storeLocationId: 'store-1',
      idempotencyKey: 'return-key',
      reason: 'مرتجع عميل',
      lines: [{
        originalSaleLineId: null,
        productId: 'p1',
        catalogProductId: 'p1',
        unitDefinitionId: 'strip',
        quantityText: '1',
        disposition: 'Quarantine' as const,
        refundAmountText: null,
        noRefund: false,
      }],
      refundMethod: 'CashDrawer' as const,
    }
    await salesApi.createReturn(request)
    expect(apiClient.post).toHaveBeenCalledWith('/sales/returns', request, { activity: 'user' })
  })
})
