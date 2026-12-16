import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test('real Chromium discovers and runs the three reporting reference workspaces', async ({ page, request }, testInfo) => {
  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)
  await page.setViewportSize({ width: 1440, height: 960 })
  const catalogResponse = page.waitForResponse(response => response.url().includes('/api/reports/catalog'))
  await page.goto('/reports')
  await expect(page.getByRole('heading', { name: 'مركز التقارير' })).toBeVisible()
  expect((await (await catalogResponse).json() as { id: string }[]).map(item => item.id)).toEqual(expect.arrayContaining(['sales.analysis', 'inventory.availability', 'sales.legacy-activity']))
  await page.screenshot({ path: testInfo.outputPath('reports-center-1440.png'), fullPage: true })
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy()

  const salesResponse = page.waitForResponse(response => response.url().includes('/api/reports/sales-analysis?'))
  await page.getByRole('link', { name: /تحليل المبيعات/ }).first().click()
  expect((await salesResponse).ok()).toBeTruthy()
  await expect(page.getByRole('heading', { name: 'تحليل المبيعات' })).toBeVisible()
  await expect(page.getByText('إجمالي قيمة الفواتير المطابقة')).toBeVisible()
  await page.screenshot({ path: testInfo.outputPath('sales-analysis-1440.png'), fullPage: true })
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy()
  const salesDownload = page.waitForEvent('download')
  await page.getByRole('button', { name: 'تصدير CSV' }).click()
  expect((await salesDownload).suggestedFilename()).toMatch(/^pharmacore-sales-analysis-\d{14}\.csv$/)

  const stockResponse = page.waitForResponse(response => response.url().includes('/api/reports/stock-availability?'))
  await page.goto('/reports/stock')
  expect((await stockResponse).ok()).toBeTruthy()
  await expect(page.getByRole('heading', { name: 'الأرصدة والصلاحية' })).toBeVisible()
  await expect(page.getByRole('table')).toBeVisible()
  await page.screenshot({ path: testInfo.outputPath('stock-availability-1440.png'), fullPage: true })
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy()
  const expiryResponse = page.waitForResponse(response => response.url().includes('/api/reports/stock-availability?') && response.url().includes('expiringAfter='))
  await page.getByRole('button', { name: '30 يوم' }).click()
  expect((await expiryResponse).ok()).toBeTruthy()

  const historyResponse = page.waitForResponse(response => response.url().includes('/api/reports/historical-sales?'))
  await page.goto('/reports/history')
  expect((await historyResponse).ok()).toBeTruthy()
  await expect(page.getByRole('heading', { name: 'نشاط المبيعات القديمة' })).toBeVisible()
  await expect(page.getByText('وقت الإدخال لا يمثل تاريخ البيع')).toBeVisible()
  await page.screenshot({ path: testInfo.outputPath('historical-sales-1440.png'), fullPage: true })
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy()

  for (const width of [1024, 768, 390]) {
    await page.setViewportSize({ width, height: width < 500 ? 844 : 900 })
    await page.screenshot({ path: testInfo.outputPath(`historical-sales-${width}.png`), fullPage: true })
    expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy()
  }
})
