import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test.describe('R5 authenticated shortage workflow', () => {
  test.beforeAll(async ({ request }) => assertDisposableDatabasePreflight(request))

  test('shows an exact manual requirement and carries it into the existing purchase form', async ({ page }) => {
    await loginOwner(page)
    const suffix = Date.now()
    const fixture = await page.evaluate(async suffixValue => {
      const post = async <T>(path: string, method: string, body?: unknown): Promise<T> => {
        const response = await fetch(path, { method, credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: body === undefined ? undefined : JSON.stringify(body) })
        if (!response.ok) throw new Error(`${path} ${response.status}: ${await response.text()}`)
        return response.status === 204 ? undefined as T : await response.json() as T
      }
      const unit = await post<{ id: string }>('/api/products/units', 'POST', { nameAr: `علبة نقص ${suffixValue}` })
      const product = await post<{ id: string }>('/api/products', 'POST', { nameAr: `صنف نقص ${suffixValue}`, identifiers: [{ kind: 'ProductCode', rawValue: `SHORT-${suffixValue}` }] })
      const draft = await post<{ id: string; concurrencyToken: number }>(`/api/products/${product.id}/packaging`, 'POST', { levels: [{ levelOrder: 1, unitDefinitionId: unit.id, unitsPerReferenceUnit: '1', sellable: true, purchasable: true }] })
      await post(`/api/products/${product.id}/packaging/${draft.id}/approve`, 'POST', { concurrencyToken: draft.concurrencyToken, reason: 'تعريف وحدة اختبار النواقص' })
      await post(`/api/products/${product.id}/prices`, 'POST', { unitDefinitionId: unit.id, priceText: '12.50', currency: 'EGP' })
      const store = await post<{ id: string; concurrencyToken: number }>('/api/inventory/stores', 'POST', { code: `SH-${suffixValue}`, nameAr: `مخزن نقص ${suffixValue}` })
      await post(`/api/inventory/stores/${store.id}/activate`, 'POST', { concurrencyToken: store.concurrencyToken, reason: 'تفعيل مخزن الاختبار' })
      const minimum = await fetch('/api/inventory/minimum-stock', { method: 'PUT', credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ productId: product.id, storeId: store.id, unitDefinitionId: unit.id, minimumQuantityText: '2', targetQuantityText: '5' }) })
      if (!minimum.ok) throw new Error(`minimum ${minimum.status}: ${await minimum.text()}`)
      const shortage = await post<{ item: { id: string } }>('/api/inventory/shortages', 'POST', { productId: product.id, storeId: store.id, unitDefinitionId: unit.id, requestedQuantityText: '1.5', idempotencyKey: `browser-${suffixValue}` })
      return { productName: `صنف نقص ${suffixValue}`, shortageId: shortage.item.id }
    }, suffix)

    await page.goto('/inventory/shortages')
    await expect(page.getByRole('heading', { name: 'النواقص' })).toBeVisible()
    await page.getByPlaceholder('ابحث في النواقص').fill(fixture.productName)
    await expect(page.getByText(fixture.productName).first()).toBeVisible()
    await page.getByRole('button', { name: 'تحضير مسودة شراء' }).first().click()
    await expect(page).toHaveURL(/\/purchases\/new$/)
    await expect(page.getByRole('heading', { name: 'تسجيل فاتورة مشتريات جديدة' })).toBeVisible()
    await expect(page.getByText(fixture.productName)).toBeVisible()
    expect(fixture.shortageId).toBeTruthy()

    await page.goto('/sales')
    await page.getByRole('button', { name: 'بحث في الدليل' }).click()
    await page.getByPlaceholder(/ابحث بالاسم التجاري/).fill(fixture.productName)
    await expect(page.getByText(fixture.productName).first()).toBeVisible()
    await page.getByRole('row').filter({ hasText: fixture.productName }).getByRole('button', { name: 'تسجيل كنقص' }).click()
    const quantityInput = page.getByRole('textbox', { name: 'الكمية المطلوبة من الصنف' })
    await quantityInput.fill('2.5')
    await expect(quantityInput).toHaveValue('2.5')
    const posShortageRequest = page.waitForRequest(request => request.url().includes('/api/inventory/shortages/pos'))
    const posShortageResponse = page.waitForResponse(response => response.url().includes('/api/inventory/shortages/pos') && response.status() === 201)
    await page.getByRole('button', { name: 'تسجيل النقص', exact: true }).click()
    const sent = (await posShortageRequest).postDataJSON() as { requestedQuantityText: string }
    const posBody = await (await posShortageResponse).json() as { item: { source: string; requestedQuantityText: string } }
    expect(sent.requestedQuantityText).toBe('2.5')
    expect(posBody.item.source).toBe('Pos')
    expect(posBody.item.requestedQuantityText).toBe('5/2')

    await page.goto('/inventory/expiry')
    await expect(page.getByRole('heading', { name: /الصلاحية/ })).toBeVisible()
    await page.goto('/reports/slow-moving')
    await expect(page.getByRole('heading', { name: 'الأصناف بطيئة الحركة' })).toBeVisible()
    await expect(page.getByRole('combobox', { name: 'فترة المراجعة' }).first()).toBeVisible()
  })
})
