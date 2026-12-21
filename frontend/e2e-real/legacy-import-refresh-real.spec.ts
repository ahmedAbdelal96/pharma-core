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
  const uploadPromise = page.waitForResponse(response => response.url().includes('/api/legacy-import/upload') && response.request().method() === 'POST')
  await page.locator('input[type="file"]').setInputFiles(fixturePath)
  const uploadResponse = await uploadPromise
  expect(uploadResponse.ok(), `isolated source-copy upload failed: ${uploadResponse.status()} ${await uploadResponse.text()}`).toBeTruthy()
  await expect(page.locator('#legacy-backup')).toContainText('sanitized-')
  await expect(page.getByRole('button', { name: 'تحديث كل البيانات' })).toBeEnabled()
  await page.getByRole('button', { name: 'تحديث كل البيانات' }).click()

  await expect(page.getByRole('heading', { name: 'حالة آخر تحديث موحّد' })).toBeVisible({ timeout: 120_000 })
  await expect(page.getByRole('heading', { name: 'ملخص التحديث الموحّد' })).toBeVisible()
  await expect(page.getByText('مخزون المصدر:', { exact: false })).toBeVisible()

  const latest = await page.evaluate(async () => {
    const response = await fetch('/api/legacy-import/runs/latest', { credentials: 'include' })
    return await response.json() as { status: string; backupSetPosition: number; productRowCount: number; inventoryRowCount: number; isCurrentBaseline: boolean }
  })
  expect(latest.status).toBe('Completed')
  expect(latest.backupSetPosition).toBe(2)
  expect(latest.productRowCount).toBe(1)
  expect(latest.inventoryRowCount).toBe(1)
  expect(latest.isCurrentBaseline).toBe(true)
})
