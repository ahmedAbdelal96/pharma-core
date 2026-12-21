import type { Page } from '@playwright/test'

export interface CashierSaleFixture {
  barcode: string
  productName: string
  storeId: string
  productId: string
  unitId: string
  stockIdentityId: string
  priceId: string
}

export async function seedCashierSaleFixture(page: Page, suffix: string): Promise<CashierSaleFixture> {
  return page.evaluate(async value => {
    const post = async <T>(path: string, body: unknown): Promise<T> => {
      const response = await fetch(`/api${path}`, { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) })
      if (!response.ok) throw new Error(`fixture POST ${path} failed: ${response.status} ${await response.text()}`)
      return await response.json() as T
    }
    const get = async <T>(path: string): Promise<T> => {
      const response = await fetch(`/api${path}`, { credentials: 'include' })
      if (!response.ok) throw new Error(`fixture GET ${path} failed: ${response.status} ${await response.text()}`)
      return await response.json() as T
    }
    const context = await get<{ storeLocationId?: string | null }>('/sales/pos/context')
    let storeId = context.storeLocationId
    if (!storeId) {
      const draft = await post<{ id: string; concurrencyToken: number }>('/inventory/stores', { code: `CASHIER_${value}`, nameAr: `مخزن اختبار كاشير ${value}` })
      const store = await post<{ id: string }>('/inventory/stores/' + draft.id + '/activate', { concurrencyToken: draft.concurrencyToken, reason: 'تجهيز اختبار كاشير مستقل' })
      storeId = store.id
    }
    if (!storeId) throw new Error('A primary POS store is required for the isolated cashier fixture.')

    const productName = `صنف بيع اختبار مستقل ${value}`
    const barcode = `CASHIER_${value}`
    const unit = await post<{ id: string }>('/products/units', { nameAr: `علبة بيع ${value}`, code: `CASHIER_UNIT_${value}` })
    const product = await post<{ id: string }>('/products', { nameAr: productName, identifiers: [{ kind: 'ProductCode', rawValue: barcode }] })
    const packaging = await post<{ id: string; concurrencyToken: number }>(`/products/${product.id}/packaging`, { levels: [{ levelOrder: 1, unitDefinitionId: unit.id, unitsPerReferenceUnit: '1', sellable: true, purchasable: true }] })
    await post(`/products/${product.id}/packaging/${packaging.id}/approve`, { concurrencyToken: packaging.concurrencyToken, reason: 'اعتماد عبوة كاشير مستقلة' })
    const price = await post<{ id: string }>(`/products/${product.id}/prices`, { unitDefinitionId: unit.id, priceText: '35.50', currency: 'EGP' })
    const stock = await post<{ id: string }>('/inventory/stock-identities', { catalogProductId: product.id, storeLocationId: storeId, unitDefinitionId: unit.id, batchIdentityStatus: 'Absent' })
    const opening = await post<{ id: string; concurrencyToken: number }>('/inventory/opening-balances', { stockIdentityId: stock.id, unitDefinitionId: unit.id, sourceType: 'ManualModern', rawQuantityText: '3', mappingVersion: 'cashier-sale-fixture-v1', idempotencyKey: `cashier-fixture-opening-${value}`, reason: 'رصيد مستقل لقبول شاشة البيع' })
    const approved = await post<{ concurrencyToken: number }>(`/inventory/opening-balances/${opening.id}/approve`, { concurrencyToken: opening.concurrencyToken, reason: 'اعتماد رصيد كاشير مستقل' })
    await post(`/inventory/opening-balances/${opening.id}/activate`, { concurrencyToken: approved.concurrencyToken, reason: 'تفعيل رصيد كاشير مستقل' })

    const accounts = await get<{ items: { type: string; isDefault: boolean; isActive: boolean }[] }>(`/cash-financial/accounts?storeLocationId=${storeId}&page=1&pageSize=100`)
    for (const type of ['CashDrawer', 'InstaPay', 'Wallet']) {
      if (!accounts.items.some(account => account.type === type && account.isDefault && account.isActive)) {
        await post('/cash-financial/accounts', { storeLocationId: storeId, type, name: `${type} ${value}`, isDefault: true })
      }
    }
    return { barcode, productName, storeId, productId: product.id, unitId: unit.id, stockIdentityId: stock.id, priceId: price.id }
  }, suffix)
}
