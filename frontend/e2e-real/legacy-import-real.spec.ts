import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test('real Chromium reaches the LegacyImport staging screen and PostgreSQL-backed backup listing', async ({ page, request }) => {
  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)
  await page.goto('/legacy-import')

  await expect(page.getByRole('heading', { name: 'تحديث بيانات الصيدلية' })).toBeVisible()
  const backupPicker = page.getByRole('combobox', { name: 'ملف النسخة الاحتياطية' })
  await expect(backupPicker).toBeVisible()

  const response = await page.evaluate(async () => {
    const result = await fetch('/api/legacy-import/backups', { credentials: 'include' })
    return { status: result.status, body: await result.json() as { fileName: string }[] }
  })
  expect(response.status).toBe(200)
  expect(Array.isArray(response.body)).toBe(true)
  if (response.body.length === 0) {
    await expect(page.getByText('مفيش نسخ احتياطية في المجلد', { exact: true })).toBeVisible()
  } else {
    await backupPicker.click()
    for (const backup of response.body) {
      await expect(page.getByRole('option').filter({ hasText: backup.fileName })).toBeVisible()
    }
  }
})
