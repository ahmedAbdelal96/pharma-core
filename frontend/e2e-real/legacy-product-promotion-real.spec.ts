import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test('real Chromium promotes the verified product snapshot idempotently without activating legacy prices or packaging', async ({ page, request }) => {
  test.setTimeout(30 * 60 * 1000)
  const backupName = process.env.PHARMACORE_LEGACY_E2E_BACKUP_NAME
  test.skip(!backupName, 'Set PHARMACORE_LEGACY_E2E_BACKUP_NAME for the isolated LocalDB product-promotion rehearsal.')
  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)
  await page.goto('/legacy-import')

  const backupPicker = page.getByRole('combobox', { name: 'آخر نسخة احتياطية' })
  await backupPicker.click()
  const search = page.getByPlaceholder('دور باسم الملف...')
  await search.fill(backupName!)
  await page.getByRole('option', { name: new RegExp(backupName!.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')) }).click()
  await page.getByRole('button', { name: 'فحص وتحديث البيانات' }).click()
  await expect(page.getByText('تم فحص البيانات', { exact: true })).toBeVisible({ timeout: 10 * 60 * 1000 })

  const run = await page.evaluate(async () => {
    const response = await fetch('/api/legacy-import/runs/latest', { credentials: 'include' })
    if (!response.ok) throw new Error(`Latest source snapshot request failed: ${response.status}`)
    return await response.json() as { id: string; productRowCount: number; inventoryRowCount: number; isCurrentBaseline: boolean }
  })
  expect(run.isCurrentBaseline).toBe(true)
  expect(run.productRowCount).toBeGreaterThan(0)
  expect(run.inventoryRowCount).toBeGreaterThanOrEqual(0)

  const promote = page.getByRole('button', { name: 'إدخال وتحديث الأصناف' })
  await promote.click()
  await expect(page.getByText('مصدرها', { exact: true })).toBeVisible({ timeout: 20 * 60 * 1000 })
  await expect(page.getByText(String(run.productRowCount), { exact: true }).first()).toBeVisible()
  await expect(page.getByText(/تعريفات عبوات مفعّلة: 0 · أسعار بيع مفعّلة: 0/)).toBeVisible()
  await expect(page.getByText('الأصناف المستوردة ظاهرة في دليل الأصناف كمسودات', { exact: false })).toBeVisible()

  await promote.click()
  await expect(page.getByText('الاستيراد اتراجع قبل كده؛ مفيش أصناف جديدة اتعملت.', { exact: true })).toBeVisible({ timeout: 5 * 60 * 1000 })
})
