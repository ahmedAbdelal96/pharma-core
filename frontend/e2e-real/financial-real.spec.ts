import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test('real Chromium opens cash operations and legacy financial and sales history', async ({ page, request }) => {
  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)

  const businessTimeResponse = page.waitForResponse(response => response.url().includes('/api/platform/business-time'))
  await page.goto('/financial-operations')
  await expect(page.getByRole('heading', { name: 'الخزنة والحسابات' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'حركة خزنة' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'تحصيل عميل' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'دفعة مورد' })).toBeVisible()
  await expect(page.getByRole('button', { name: 'أرصدة ومطابقة' })).toBeVisible()
  await page.getByRole('button', { name: 'أرصدة ومطابقة' }).click()
  const businessTime = await (await businessTimeResponse).json() as { businessDate: string; timeZoneId: string }
  expect(businessTime.timeZoneId).toBe('Africa/Cairo')
  await expect(page.getByLabel('التاريخ')).toHaveValue(businessTime.businessDate)

  await page.goto('/financial-history')
  await expect(page.getByRole('heading', { name: 'الدليل المالي التاريخي' })).toBeVisible()
  await expect(page.getByText('دليل غير مُرحّل')).toBeVisible()

  await page.goto('/sales/history')
  await expect(page.getByRole('heading', { name: 'أرشيف فواتير البيع' })).toBeVisible()
  await expect(page.getByText('لا تخصم أو تزود المخزون ولا تنشئ تحصيلات')).toBeVisible()
})
