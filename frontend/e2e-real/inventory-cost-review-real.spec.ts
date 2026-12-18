import { expect, test } from '@playwright/test'
import { mkdir } from 'node:fs/promises'
import path from 'node:path'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test('owner approves a verified opening cost and reviews its audited history', async ({ page, request }) => {
  test.setTimeout(120_000)
  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)
  const evidenceDir = path.resolve(process.cwd(), '../docs/modules/reports-analytics/evidence/2026-12-18')
  await mkdir(evidenceDir, { recursive: true })
  await page.setViewportSize({ width: 1440, height: 960 })
  await page.goto('/inventory/cost-review/opening')
  await expect(page.getByRole('heading', { name: 'مراجعة تكلفة رصيد البداية' })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'سجل اعتماد التكلفة' })).toBeVisible()
  const row = page.getByRole('row').filter({ hasText: 'صنف COST-REVIEW-BROWSER' })
  await expect(row).toBeVisible()
  await expect(row).toContainText('12 3/8')
  await page.screenshot({ path: path.join(evidenceDir, 'opening-cost-review-queue-1440.png'), fullPage: true })
  await page.setViewportSize({ width: 390, height: 844 })
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy()
  await expect(page.getByText('صنف COST-REVIEW-BROWSER').last()).toBeVisible()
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

  const position = await page.evaluate(async () => {
    const response = await fetch('/api/inventory/stock?search=COST-REVIEW-BROWSER&page=1&pageSize=10', { credentials: 'include' })
    const body = await response.json() as { items: { productId: string; stockIdentityId?: string; unitDefinitionId?: string }[] }
    const row = body.items[0]
    return row ? { productId: row.productId, stockIdentityId: row.stockIdentityId, unitDefinitionId: row.unitDefinitionId } : null
  })
  expect(position?.stockIdentityId).toBeTruthy()
  await page.goto(`/inventory/adjustments?productId=${position!.productId}&stockIdentityId=${position!.stockIdentityId}`)
  await expect(page.getByRole('heading', { name: /تعديل رصيد صنف/ })).toBeVisible()
  await page.getByPlaceholder(/مثال: 1 أو 2/).fill('1')
  await page.getByRole('button', { name: 'تأكيد خصم الكمية' }).click()
  await expect(page.getByText(/تم تسجيل التسوية/)).toBeVisible()
  const loss = await page.evaluate(async (stockIdentityId) => {
    const response = await fetch(`/api/inventory/movements?stockIdentityId=${stockIdentityId}&page=1&pageSize=10`, { credentials: 'include' })
    const body = await response.json() as { items: { lossReason?: string | null; exactQuantityNumerator?: string | null }[] }
    return body.items.find(item => item.lossReason !== null && item.lossReason !== undefined) ?? null
  }, position!.stockIdentityId)
  expect(loss?.lossReason).toBe('ShortageWriteOff')
  expect(loss?.exactQuantityNumerator).toBe('-1')

})
