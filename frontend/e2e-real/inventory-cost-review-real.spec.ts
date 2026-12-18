import { expect, test } from '@playwright/test'
import { mkdir } from 'node:fs/promises'
import path from 'node:path'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test('owner approves a verified opening cost and reviews its audited history', async ({ page, request }) => {
  test.setTimeout(120_000)
  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)
  const fixture = await page.evaluate(async () => {
    const suffix = `${Date.now()}-${crypto.randomUUID().slice(0, 8)}`
    const api = async <T>(path: string, body?: unknown): Promise<T> => {
      const response = await fetch(`/api${path}`, { method: body === undefined ? 'GET' : 'POST', credentials: 'include', headers: body === undefined ? undefined : { 'Content-Type': 'application/json' }, body: body === undefined ? undefined : JSON.stringify(body) })
      if (!response.ok) throw new Error(`fixture ${path} failed: ${response.status} ${await response.text()}`)
      return response.json() as Promise<T>
    }
    const productName = `صنف COST-REVIEW-${suffix}`
    const code = `COST-REVIEW-${suffix}`
    const product = await api<{ id: string }>('/products', { nameAr: productName, identifiers: [{ kind: 'ProductCode', rawValue: code }] })
    const unit = await api<{ id: string }>('/products/units', { nameAr: `وحدة تكلفة ${suffix}` })
    const packaging = await api<{ id: string; concurrencyToken: number }>(`/products/${product.id}/packaging`, { levels: [{ levelOrder: 1, unitDefinitionId: unit.id, unitsPerReferenceUnit: '1', sellable: true, purchasable: true }] })
    await api(`/products/${product.id}/packaging/${packaging.id}/approve`, { concurrencyToken: packaging.concurrencyToken, reason: 'تجهيز اختبار معزول لمراجعة التكلفة' })
    const store = await api<{ id: string; concurrencyToken: number }>('/inventory/stores', { code: `COST-REVIEW-${suffix}`, nameAr: `مخزن تكلفة ${suffix}` })
    await api(`/inventory/stores/${store.id}/activate`, { concurrencyToken: store.concurrencyToken, reason: 'تفعيل مخزن اختبار معزول' })
    const identity = await api<{ id: string }>('/inventory/stock-identities', { catalogProductId: product.id, storeLocationId: store.id, unitDefinitionId: unit.id, batchIdentityStatus: 'NotSupplied' })
    const baseline = await api<{ id: string; concurrencyToken: number }>('/inventory/opening-balances', { stockIdentityId: identity.id, unitDefinitionId: unit.id, sourceType: 'ManualModern', rawQuantityText: '12.375', mappingVersion: 'e2e-isolated-v1', idempotencyKey: `e2e-cost-review-${suffix}`, reason: 'رصيد افتتاحي لاختبار منفصل' })
    const approved = await api<{ concurrencyToken: number }>(`/inventory/opening-balances/${baseline.id}/approve`, { concurrencyToken: baseline.concurrencyToken, reason: 'اعتماد رصيد اختبار منفصل' })
    await api(`/inventory/opening-balances/${baseline.id}/activate`, { concurrencyToken: approved.concurrencyToken, reason: 'تفعيل رصيد اختبار منفصل' })
    return { productName, code, productId: product.id, stockIdentityId: identity.id }
  })
  const evidenceDir = path.resolve(process.cwd(), '../docs/modules/reports-analytics/evidence/2026-12-18')
  await mkdir(evidenceDir, { recursive: true })
  await page.setViewportSize({ width: 1440, height: 960 })
  await page.goto('/inventory/cost-review/opening')
  await expect(page.getByRole('heading', { name: 'مراجعة تكلفة رصيد البداية' })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'سجل اعتماد التكلفة' })).toBeVisible()
  const row = page.getByRole('row').filter({ hasText: fixture.productName })
  await expect(row).toBeVisible()
  await expect(row).toContainText('12 3/8')
  await page.screenshot({ path: path.join(evidenceDir, 'opening-cost-review-queue-1440.png'), fullPage: true })
  await page.setViewportSize({ width: 390, height: 844 })
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy()
  await expect(page.getByText(fixture.productName).last()).toBeVisible()
  await page.screenshot({ path: path.join(evidenceDir, 'opening-cost-review-queue-390.png'), fullPage: true })
  await page.setViewportSize({ width: 1440, height: 960 })
  await row.getByRole('button', { name: 'مراجعة' }).click()
  await page.getByLabel('إجمالي تكلفة الاستحواذ بالجنيه').fill('89.5000')
  await page.getByLabel('مرجع مستند التكلفة').fill('INV-COST-REVIEW-001')
  await page.getByLabel('سبب الاعتماد').fill('فاتورة شراء موثقة للمراجعة')
  const approved = page.waitForResponse(response => response.url().includes('/api/inventory/cost-review/opening/') && response.request().method() === 'POST')
  await page.getByRole('button', { name: 'اعتماد التكلفة', exact: true }).click()
  expect((await approved).ok()).toBeTruthy()
  await expect(page.getByRole('cell', { name: 'INV-COST-REVIEW-001', exact: true })).toBeVisible()
  await expect(page.getByText('89.5000 ج.م', { exact: true }).first()).toBeVisible()
  await page.screenshot({ path: path.join(evidenceDir, 'opening-cost-review-1440.png'), fullPage: true })
  await page.setViewportSize({ width: 390, height: 844 })
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy()
  await expect(page.getByText('INV-COST-REVIEW-001', { exact: true }).last()).toBeVisible()
  await page.screenshot({ path: path.join(evidenceDir, 'opening-cost-review-390.png'), fullPage: true })

  await page.goto(`/inventory/adjustments?productId=${fixture.productId}&stockIdentityId=${fixture.stockIdentityId}`)
  await expect(page.getByRole('heading', { name: /تعديل رصيد صنف/ })).toBeVisible()
  await page.getByPlaceholder(/مثال: 1 أو 2/).fill('1')
  await page.getByRole('button', { name: 'تأكيد خصم الكمية' }).click()
  await expect(page.getByText(/تم تسجيل التسوية/)).toBeVisible()
  const loss = await page.evaluate(async (stockIdentityId) => {
    const response = await fetch(`/api/inventory/movements?stockIdentityId=${stockIdentityId}&page=1&pageSize=10`, { credentials: 'include' })
    const body = await response.json() as { items: { lossReason?: string | null; exactQuantityNumerator?: string | null }[] }
    return body.items.find(item => item.lossReason !== null && item.lossReason !== undefined) ?? null
  }, fixture.stockIdentityId)
  expect(loss?.lossReason).toBe('ShortageWriteOff')
  expect(loss?.exactQuantityNumerator).toBe('-1')

})
