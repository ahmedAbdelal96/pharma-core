import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test.describe.serial('Real Chromium Sales/POS acceptance', () => {
  test.beforeAll(async ({ request }) => { await assertDisposableDatabasePreflight(request) })

  test('opens the real POS store gate and never fabricates a sellable context', async ({ page }) => {
    await loginOwner(page)
    await page.goto('/sales')
    await expect(page.getByRole('heading', { name: 'شاشة البيع' })).toBeVisible()
    const blocked = page.getByText(/لا يمكن بدء البيع/)
    const scanner = page.getByLabel('بحث سريع بالباركود')
    if (await blocked.isVisible()) {
      await expect(page.getByText(/مخزن نشط|مخازن نشطة/)).toBeVisible()
    } else {
      await expect(scanner).toBeVisible()
      await scanner.fill('UNKNOWN-SALES-BARCODE')
      await scanner.press('Enter')
      await expect(page.getByText('لم يتم العثور على صنف بهذا الباركود.')).toBeVisible()
      await expect(scanner).toHaveValue('UNKNOWN-SALES-BARCODE')
    }
  })

  test('completes one real scanned cash sale through API, PostgreSQL, and Chromium', async ({ page }) => {
    await loginOwner(page)
    const initialContext = await page.evaluate(async () => await (await fetch('/api/sales/pos/context', { credentials: 'include' })).json() as { status: string; message: string; storeLocationId?: string | null })
    if (initialContext.message.includes('أكتر')) {
      test.skip(true, 'The disposable database already has multiple active stores; the POS store-context gate is correctly blocking selection.')
      return
    }
    const suffix = Date.now()
    const seeded = await page.evaluate(async ({ suffix, existingStoreId }) => {
      const post = async <T>(path: string, body: unknown) => {
        const response = await fetch(path, { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) })
        if (!response.ok) throw new Error(`${path} returned ${response.status}: ${await response.text()}`)
        return await response.json() as T
      }
      const box = await post<{ id: string }>('/api/products/units', { nameAr: `علبة بيع ${suffix}`, nameEn: `POS Box ${suffix}`, code: `POS_BOX_${suffix}` })
      const product = await post<{ id: string }>('/api/products', { nameAr: `صنف بيع واقعي ${suffix}`, identifiers: [{ kind: 'ProductCode', rawValue: `POS${suffix}` }] })
      const packaging = await post<{ id: string; concurrencyToken: number }>(`/api/products/${product.id}/packaging`, { levels: [{ levelOrder: 1, unitDefinitionId: box.id, unitsPerReferenceUnit: '1', sellable: true, purchasable: true }] })
      await post(`/api/products/${product.id}/packaging/${packaging.id}/approve`, { concurrencyToken: packaging.concurrencyToken, reason: 'تهيئة اختبار شاشة البيع' })
      await post(`/api/products/${product.id}/prices`, { unitDefinitionId: box.id, priceText: '10', currency: 'EGP' })
      let storeId = existingStoreId
      if (!storeId) {
        const store = await post<{ id: string; concurrencyToken: number }>('/api/inventory/stores', { code: `POS_${suffix}`, nameAr: `مخزن بيع ${suffix}` })
        await post(`/api/inventory/stores/${store.id}/activate`, { concurrencyToken: store.concurrencyToken, reason: 'تفعيل مخزن اختبار شاشة البيع' })
        storeId = store.id
      }
      const stock = await post<{ id: string }>('/api/inventory/stock-identities', { catalogProductId: product.id, storeLocationId: storeId, unitDefinitionId: box.id, provenance: 'MODERN', batchIdentityStatus: 'Absent' })
      const opening = await post<{ id: string; concurrencyToken: number }>('/api/inventory/opening-balances', { stockIdentityId: stock.id, unitDefinitionId: box.id, sourceType: 'ManualModern', rawQuantityText: '5', mappingVersion: 'sales-pos-e2e', idempotencyKey: `opening-${suffix}`, reason: 'رصيد اختبار شاشة البيع' })
      const approvedOpening = await post<{ concurrencyToken: number }>(`/api/inventory/opening-balances/${opening.id}/approve`, { concurrencyToken: opening.concurrencyToken, reason: 'اعتماد رصيد اختبار شاشة البيع' })
      await post(`/api/inventory/opening-balances/${opening.id}/activate`, { concurrencyToken: approvedOpening.concurrencyToken, reason: 'تفعيل رصيد اختبار شاشة البيع' })
      await post('/api/cash-financial/accounts', { storeLocationId: storeId, type: 'CashDrawer', name: `درج اختبار ${suffix}`, isDefault: true })
      const stockRead = await (await fetch(`/api/inventory/stock/${product.id}`, { credentials: 'include' })).json() as { item: { stockStatus: string; quantity: string | null }; historyStatus: string; historyMessage: string }
      return { barcode: `POS${suffix}`, stockStatus: stockRead.item.stockStatus, stockQuantity: stockRead.item.quantity, stockMessage: stockRead.historyMessage }
    }, { suffix, existingStoreId: initialContext.storeLocationId ?? null })

    expect(seeded.stockStatus, seeded.stockMessage).toBe('AVAILABLE')

    await page.goto('/sales')
    await expect(page.getByLabel('بحث سريع بالباركود')).toBeVisible()
    const scanner = page.getByLabel('بحث سريع بالباركود')
    await scanner.fill(seeded.barcode)
    await scanner.press('Enter')
    await expect(page.getByText(`صنف بيع واقعي ${suffix}`)).toBeVisible()
    await page.getByRole('button', { name: /تأكيد البيع/ }).click()
    await expect(page.getByText(/تم تسجيل البيع بنجاح/)).toBeVisible({ timeout: 30_000 })
  })
})
