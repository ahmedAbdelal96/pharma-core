import { expect, test } from '@playwright/test'
import { mkdir } from 'node:fs/promises'
import path from 'node:path'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test('owner reviews a real classified inventory loss on desktop and phone and exports the filtered result', async ({ page, request }) => {
  test.setTimeout(90_000)
  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)
  const fixture = await page.evaluate(async () => {
    const suffix = `${Date.now()}-${crypto.randomUUID().slice(0, 8)}`
    const api = async <T>(path: string, body?: unknown): Promise<T> => {
      const response = await fetch(`/api${path}`, { method: body === undefined ? 'GET' : 'POST', credentials: 'include', headers: body === undefined ? undefined : { 'Content-Type': 'application/json' }, body: body === undefined ? undefined : JSON.stringify(body) })
      if (!response.ok) throw new Error(`fixture ${path} failed: ${response.status} ${await response.text()}`)
      return response.json() as Promise<T>
    }
    const productNameAr = `صنف اختبار هالك فعلي ${suffix}`
    const product = await api<{ id: string }>('/products', { nameAr: productNameAr })
    const unit = await api<{ id: string }>('/products/units', { nameAr: `علبة هالك ${suffix}`, code: `LOSS_${suffix}` })
    const packaging = await api<{ id: string; concurrencyToken: number }>(`/products/${product.id}/packaging`, { levels: [{ levelOrder: 1, unitDefinitionId: unit.id, unitsPerReferenceUnit: '1', sellable: true, purchasable: true }] })
    await api(`/products/${product.id}/packaging/${packaging.id}/approve`, { concurrencyToken: packaging.concurrencyToken, reason: 'اعتماد عبوة اختبار الهالك' })
    const createdStore = await api<{ id: string; concurrencyToken: number }>('/inventory/stores', { code: `LOSS_STORE_${suffix}`, nameAr: `مخزن اختبار الهالك ${suffix}` })
    const store = await api<{ id: string; nameAr: string; isPrimary: boolean }>(`/inventory/stores/${createdStore.id}/activate`, { concurrencyToken: createdStore.concurrencyToken, reason: 'تجهيز مخزن مستقل لاختبار الهالك' })
    const identity = await api<{ id: string }>('/inventory/stock-identities', { catalogProductId: product.id, storeLocationId: store.id, unitDefinitionId: unit.id, batchIdentityStatus: 'NotSupplied' })
    const baseline = await api<{ id: string; concurrencyToken: number }>('/inventory/opening-balances', { stockIdentityId: identity.id, unitDefinitionId: unit.id, sourceType: 'ManualModern', rawQuantityText: '3', mappingVersion: 'e2e-loss-v1', idempotencyKey: `e2e-loss-opening-${suffix}`, reason: 'رصيد اختبار معزول لتقرير الهالك' })
    const approved = await api<{ concurrencyToken: number }>(`/inventory/opening-balances/${baseline.id}/approve`, { concurrencyToken: baseline.concurrencyToken, reason: 'اعتماد رصيد اختبار الهالك' })
    await api(`/inventory/opening-balances/${baseline.id}/activate`, { concurrencyToken: approved.concurrencyToken, reason: 'تفعيل رصيد اختبار الهالك' })
    return { productNameAr, productId: product.id, stockIdentityId: identity.id, storeId: store.id, storeNameAr: store.nameAr }
  })

  await page.goto(`/inventory/adjustments?productId=${fixture.productId}&stockIdentityId=${fixture.stockIdentityId}`)
  await expect(page.getByRole('heading', { name: /تعديل رصيد صنف/ })).toBeVisible()
  await page.getByPlaceholder(/مثال: 1 أو 2/).fill('1')
  await page.getByRole('button', { name: 'تأكيد خصم الكمية' }).click()
  await expect(page.getByText(/تم تسجيل التسوية/)).toBeVisible()
  const postedLoss = await page.evaluate(async (stockIdentityId) => {
    const response = await fetch(`/api/inventory/movements?stockIdentityId=${stockIdentityId}&page=1&pageSize=10`, { credentials: 'include' })
    if (!response.ok) throw new Error(`movement query failed: ${response.status} ${await response.text()}`)
    const body = await response.json() as { items: { id: string; lossReason?: string | null; exactQuantityNumerator?: string | null; exactQuantityDenominator?: string | null }[] }
    return body.items.find(item => item.lossReason !== null && item.lossReason !== undefined) ?? null
  }, fixture.stockIdentityId)
  expect(postedLoss).not.toBeNull()
  expect(postedLoss).toMatchObject({ lossReason: 'ShortageWriteOff', exactQuantityNumerator: '-1', exactQuantityDenominator: '1' })

  const evidence = path.resolve(process.cwd(), '../docs/modules/reports-analytics/evidence/2026-12-18')
  await mkdir(evidence, { recursive: true })
  await page.setViewportSize({ width: 1440, height: 960 })
  await page.goto('/reports/inventory-losses')
  const resultPromise = page.waitForResponse(response => response.url().includes('/api/reports/inventory-losses?') && response.url().includes(`storeId=${fixture.storeId}`))
  await page.getByRole('combobox', { name: 'المخزن' }).click()
  await page.getByRole('option', { name: fixture.storeNameAr, exact: true }).click()
  const response = await resultPromise
  expect(response.ok(), await response.text()).toBeTruthy()
  const result = await response.json() as { items: { movementId: string; productId: string; reason: string; productNameAr: string; quantityNumerator: string; quantityDenominator: string; costStatus: string }[]; totalCount: number; knownCostCount: number; unknownCostCount: number }
  expect(result.totalCount).toBe(1)
  expect(result.totalCount).toBe(result.knownCostCount + result.unknownCostCount)
  expect(result.items).toContainEqual(expect.objectContaining({ movementId: postedLoss!.id, productId: fixture.productId, productNameAr: fixture.productNameAr, quantityNumerator: '-1', quantityDenominator: '1', reason: 'ShortageWriteOff', costStatus: 'Unknown' }))
  await expect(page.getByRole('heading', { name: 'هالك المخزون' })).toBeVisible()
  await page.screenshot({ path: path.join(evidence, 'inventory-losses-1440.png'), fullPage: true })
  await page.setViewportSize({ width: 390, height: 844 })
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy()
  await expect(page.getByText(fixture.productNameAr).last()).toBeVisible()
  await page.screenshot({ path: path.join(evidence, 'inventory-losses-390.png'), fullPage: true })
  await page.getByRole('button', { name: /طباعة وتصدير/ }).click()
  const download = page.waitForEvent('download')
  await page.getByRole('menuitem', { name: 'تصدير CSV' }).click()
  expect((await download).suggestedFilename()).toMatch(/^pharmacore-inventory-losses-\d{14}\.csv$/)
  await page.getByRole('button', { name: /طباعة وتصدير/ }).click()
  const workbook = page.waitForEvent('download')
  await page.getByRole('menuitem', { name: 'تصدير Excel' }).click()
  expect((await workbook).suggestedFilename()).toMatch(/^pharmacore-inventory-losses-\d{14}\.xlsx$/)
})
