import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test('real Chromium reaches the LegacyImport staging screen and PostgreSQL-backed backup listing', async ({ page, request }) => {
  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)
  await page.goto('/legacy-import')

  await expect(page.getByRole('heading', { name: 'تحديث بيانات الصيدلية' })).toBeVisible()
  await expect(page.getByRole('combobox', { name: 'ملف النسخة الاحتياطية' })).toBeVisible()
  await expect(page.getByText('مفيش نسخ احتياطية في المجلد', { exact: true })).toBeVisible()

  const response = await page.evaluate(async () => {
    const result = await fetch('/api/legacy-import/backups', { credentials: 'include' })
    return { status: result.status, body: await result.json() as unknown }
  })
  expect(response.status).toBe(200)
  expect(response.body).toEqual([])
})
