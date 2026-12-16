import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test('real Chromium renders reports, applies time grouping, and exports filtered sales', async ({ page, request }) => {
  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)
  const businessTimeResponse = page.waitForResponse(response => response.url().includes('/api/platform/business-time'))
  await page.goto('/reports')
  const businessTime = await (await businessTimeResponse).json() as { businessDate: string; timeZoneId: string }
  expect(businessTime.timeZoneId).toBe('Africa/Cairo')
  await expect(page.getByRole('heading', { name: 'التقارير ومتابعة الصيدلية' })).toBeVisible()
  await expect(page.getByLabel('إلى تاريخ')).toHaveValue(businessTime.businessDate)
  await expect(page.getByText('فواتير البيع المرحلة')).toBeVisible()
  await expect(page.getByText('الرصيد حسب المخزن والصلاحية')).toBeVisible()
  const weeklyResponse = page.waitForResponse(response => response.url().includes('/api/reports/dashboard') && response.url().includes('bucket=week'))
  await page.getByRole('button', { name: 'أسبوعي' }).click()
  expect((await weeklyResponse).ok()).toBeTruthy()
  const downloadPromise = page.waitForEvent('download')
  await page.getByRole('button', { name: 'تصدير المبيعات CSV' }).click()
  const download = await downloadPromise
  expect(download.suggestedFilename()).toMatch(/^pharmacore-sales-\d{8}-\d{8}\.csv$/)
})
