import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test('real Chromium uploads and refreshes a sanitized SQL Server backup into PostgreSQL staging', async ({ page, request }) => {
  test.setTimeout(180_000)
  await assertDisposableDatabasePreflight(request)
  const fixturePath = process.env.PHARMACORE_LEGACY_E2E_FIXTURE_PATH
  if (!fixturePath) throw new Error('PHARMACORE_LEGACY_E2E_FIXTURE_PATH is required for the real LegacyImport refresh gate.')

  await loginOwner(page)
  await page.goto('/legacy-import')
  await page.locator('input[type="file"]').setInputFiles(fixturePath)
  await expect(page.getByRole('button', { name: 'فحص وتحديث البيانات' })).toBeEnabled()
  await expect(page.locator('#legacy-backup')).toContainText('sanitized-')
  await page.getByRole('button', { name: 'فحص وتحديث البيانات' }).click()

  await expect(page.getByText('تم فحص البيانات', { exact: true })).toBeVisible({ timeout: 120_000 })
  await expect(page.getByText('رقم الـ FILE:', { exact: false })).toBeVisible()
  await expect(page.getByText('الأحدث حسب وقت المصدر', { exact: false })).toBeVisible()
  await expect(page.getByText('دليل مراجعة فقط', { exact: false })).toBeVisible()

  const latest = await page.evaluate(async () => {
    const response = await fetch('/api/legacy-import/runs/latest', { credentials: 'include' })
    return await response.json() as { backupSetPosition: number; productRowCount: number; inventoryRowCount: number; isCurrentBaseline: boolean }
  })
  expect(latest.backupSetPosition).toBe(2)
  expect(latest.productRowCount).toBe(1)
  expect(latest.inventoryRowCount).toBe(1)
  expect(latest.isCurrentBaseline).toBe(true)
})
