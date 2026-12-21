import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test('real Chromium refreshes an isolated source copy and promotes the verified product snapshot idempotently', async ({ page, request }) => {
  test.setTimeout(30 * 60 * 1000)
  const fixturePath = process.env.PHARMACORE_LEGACY_E2E_FIXTURE_PATH
  if (!fixturePath) throw new Error('PHARMACORE_LEGACY_E2E_FIXTURE_PATH is required for the isolated LocalDB promotion rehearsal.')

  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)
  await page.goto('/legacy-import')

  const uploadPromise = page.waitForResponse((response) =>
    response.url().includes('/api/legacy-import/upload') && response.request().method() === 'POST'
  )
  await page.locator('input[type="file"]').setInputFiles(fixturePath)
  const uploadResponse = await uploadPromise
  expect(uploadResponse.ok(), `isolated source-copy upload failed: ${uploadResponse.status()} ${await uploadResponse.text()}`).toBeTruthy()
  await expect(page.locator('#legacy-backup')).toContainText('sanitized-')

  await page.getByRole('button', { name: 'تحديث كل البيانات' }).click()
  await expect(page.getByRole('heading', { name: 'حالة آخر تحديث موحّد' })).toBeVisible({ timeout: 10 * 60 * 1000 })
  await expect(page.getByText('اكتمل', { exact: true })).toBeVisible({ timeout: 10 * 60 * 1000 })

  const run = await page.evaluate(async () => {
    const response = await fetch('/api/legacy-import/runs/latest', { credentials: 'include' })
    if (!response.ok) throw new Error(`Latest source snapshot request failed: ${response.status}`)
    return await response.json() as { id: string; productRowCount: number; inventoryRowCount: number; isCurrentBaseline: boolean }
  })
  expect(run.isCurrentBaseline).toBe(true)
  expect(run.productRowCount).toBeGreaterThan(0)
  expect(run.inventoryRowCount).toBeGreaterThanOrEqual(0)

  await page.getByText(/أدوات الصيانة المتقدمة/).click()
  await expect(page.getByText('تجهيز كتالوج المنتجات')).toBeVisible()
  const promote = page.getByRole('button', { name: 'تجهيز وتحديث المنتجات المؤهلة' })
  await promote.click()
  await expect(page.getByText(/تم تجهيز 0 منتج وفق بيانات المصدر الصريحة|النسخة اتراجعت قبل كده/)).toBeVisible({ timeout: 20 * 60 * 1000 })
  await expect(page.getByText(String(run.productRowCount), { exact: true }).first()).toBeVisible()
  await expect(page.getByText('قاموس الوحدات', { exact: true })).toBeVisible()
  await expect(page.getByText('عبوات أساسية معتمدة', { exact: true })).toBeVisible()
  await expect(page.getByText('استثناءات تحتاج قرار', { exact: true })).toBeVisible()

  await promote.click()
  await expect(page.getByText('النسخة اتراجعت قبل كده؛ تم الحفاظ على ربطها ومراجعاتها السابقة.', { exact: true })).toBeVisible({ timeout: 5 * 60 * 1000 })
})
