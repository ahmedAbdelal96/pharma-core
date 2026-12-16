import { expect, test } from '@playwright/test'
import { mkdir } from 'node:fs/promises'
import path from 'node:path'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test('real Chromium discovers and runs the three reporting reference workspaces', async ({ page, request }) => {
  test.setTimeout(90_000)
  const evidenceDir = path.resolve(process.cwd(), '../docs/modules/reports-analytics/evidence/2026-12-17')
  const evidencePath = (name: string) => path.join(evidenceDir, name)
  await mkdir(evidenceDir, { recursive: true })
  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)
  await page.setViewportSize({ width: 1440, height: 960 })
  const catalogResponse = page.waitForResponse(response => response.url().includes('/api/reports/catalog'))
  await page.goto('/reports')
  await expect(page.getByRole('heading', { name: 'مركز التقارير' })).toBeVisible()
  expect((await (await catalogResponse).json() as { id: string }[]).map(item => item.id)).toEqual(expect.arrayContaining(['sales.analysis', 'inventory.availability', 'sales.legacy-activity']))
  if (await page.getByRole('button', { name: 'إضافة تحليل المبيعات للمفضلة' }).isVisible().catch(() => false)) {
    const favoriteSaved = page.waitForResponse(response => response.url().includes('/api/reports/preferences') && response.request().method() === 'PUT')
    await page.getByRole('button', { name: 'إضافة تحليل المبيعات للمفضلة' }).click()
    const favoriteResponse = await favoriteSaved
    expect(favoriteResponse.ok(), await favoriteResponse.text()).toBeTruthy()
  }
  await expect(page.getByRole('heading', { name: 'تقاريرك المفضلة' })).toBeVisible()
  await page.screenshot({ path: evidencePath('reports-center-1440.png'), fullPage: true })
  for (const width of [1920, 1440, 1366, 1280, 1024, 768, 390]) { await page.setViewportSize({ width, height: width < 500 ? 844 : 960 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), `reports center overflow at ${width}px`).toBeTruthy() }
  await page.setViewportSize({ width: 1440, height: 960 })

  const salesResponse = page.waitForResponse(response => response.url().includes('/api/reports/sales-analysis?'))
  await page.getByRole('link', { name: /تحليل المبيعات/ }).first().click()
  const salesResult = await salesResponse
  expect(salesResult.ok()).toBeTruthy()
  const salesData = await salesResult.json() as { totalCount: number; previousTotalCount: number; dailyTotals: unknown[]; items: unknown[] }
  expect(salesData.totalCount).toBeGreaterThan(25)
  expect(salesData.previousTotalCount).toBeGreaterThan(0)
  expect(salesData.dailyTotals.length).toBeGreaterThan(1)
  expect(salesData.items.length).toBeGreaterThan(0)
  await expect(page.getByRole('heading', { name: 'تحليل المبيعات' })).toBeVisible()
  await expect(page.getByText('قيمة الفواتير التجارية')).toBeVisible()
  const weeklyResponse = page.waitForResponse(response => response.url().includes('/api/reports/sales-analysis?') && response.url().includes('groupBy=week'))
  await page.getByRole('button', { name: 'أسبوعي' }).click()
  expect((await weeklyResponse).ok()).toBeTruthy()
  await page.screenshot({ path: evidencePath('sales-analysis-1440.png'), fullPage: true })
  await page.getByRole('button', { name: 'اختيار أعمدة sales.analysis' }).click()
  const columnsDialog = page.getByRole('dialog', { name: 'أعمدة التقرير' })
  await columnsDialog.getByRole('button', { name: 'رقم الفاتورة' }).click()
  await columnsDialog.getByRole('button', { name: 'تم' }).click()
  await expect(page.getByRole('columnheader', { name: 'رقم الفاتورة' })).toHaveCount(0)
  await page.getByRole('button', { name: 'حفظ الفلاتر' }).click()
  const savedViewName = `اختبار العرض ${Date.now()}`
  await page.getByLabel('اسم العرض').fill(savedViewName)
  const viewSaved = page.waitForResponse(response => response.url().includes('/api/reports/preferences') && response.request().method() === 'PUT')
  await page.getByRole('button', { name: 'حفظ العرض' }).click()
  const viewResponse = await viewSaved
  expect(viewResponse.ok(), await viewResponse.text()).toBeTruthy()
  await expect(page.getByLabel('اختيار عرض محفوظ')).toContainText(savedViewName)
  const savedPreferences = await viewResponse.json() as { savedViews: { visibleColumns: string[] }[] }
  expect(savedPreferences.savedViews[0]?.visibleColumns).not.toContain('number')
  const dailyResponse = page.waitForResponse(response => response.url().includes('/api/reports/sales-analysis?') && response.url().includes('groupBy=day'))
  await page.getByRole('button', { name: 'يومي' }).click()
  expect((await dailyResponse).ok()).toBeTruthy()
  await page.getByRole('button', { name: 'عرض', exact: true }).click()
  await expect(page.getByRole('button', { name: 'أسبوعي' })).toHaveAttribute('aria-pressed', 'true')
  await expect(page.getByRole('columnheader', { name: 'رقم الفاتورة' })).toHaveCount(0)
  for (const width of [1920, 1440, 1366, 1280, 1024, 768, 390]) { await page.setViewportSize({ width, height: width < 500 ? 844 : 960 }); if (width === 390) await page.screenshot({ path: evidencePath('sales-analysis-390.png'), fullPage: true }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), `sales analysis overflow at ${width}px`).toBeTruthy() }
  await page.setViewportSize({ width: 1440, height: 960 })
  const salesDownload = page.waitForEvent('download')
  await page.getByRole('button', { name: 'تصدير CSV' }).click()
  expect((await salesDownload).suggestedFilename()).toMatch(/^pharmacore-sales-analysis-\d{14}\.csv$/)
  const workbookDownload = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Excel' }).click()
  const workbook = await workbookDownload
  expect(workbook.suggestedFilename()).toMatch(/^pharmacore-sales-analysis-\d{14}\.xlsx$/)
  const workbookPath = await workbook.path()
  expect(workbookPath).toBeTruthy()
  const workbookBytes = await (await import('node:fs/promises')).readFile(workbookPath!)
  expect(workbookBytes.subarray(0, 2).toString()).toBe('PK')
  const printPdf = await page.pdf({ format: 'A4', landscape: true, printBackground: true })
  expect(printPdf.subarray(0, 5).toString()).toBe('%PDF-')
  expect(printPdf.toString('latin1').match(/\/Type\s*\/Page\b/g)?.length ?? 0).toBeGreaterThan(0)
  await page.emulateMedia({ media: 'print' })
  await expect(page.getByText('PharmaCore · إدارة الصيدلية')).toBeVisible()
  await page.screenshot({ path: evidencePath('sales-analysis-print-preview.png'), fullPage: true })
  await page.emulateMedia({ media: 'screen' })

  const stockResponse = page.waitForResponse(response => response.url().includes('/api/reports/stock-availability?'))
  await page.goto('/reports/stock')
  const stockResult = await stockResponse
  expect(stockResult.ok()).toBeTruthy()
  const stockData = await stockResult.json() as { totalCount: number; items: { productNameAr: string }[] }
  expect(stockData.totalCount).toBeGreaterThan(5)
  expect(stockData.items.some(item => item.productNameAr.includes('باراسيتامول'))).toBeTruthy()
  await expect(page.getByRole('heading', { name: 'الأرصدة والصلاحية' })).toBeVisible()
  await expect(page.getByRole('table')).toBeVisible()
  await page.screenshot({ path: evidencePath('stock-availability-1440.png'), fullPage: true })
  for (const width of [1920, 1440, 1366, 1280, 1024, 768, 390]) { await page.setViewportSize({ width, height: width < 500 ? 844 : 960 }); if (width === 390) await page.screenshot({ path: evidencePath('stock-availability-390.png'), fullPage: true }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), `stock report overflow at ${width}px`).toBeTruthy() }
  await page.setViewportSize({ width: 1440, height: 960 })
  const stockWorkbookDownload = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Excel' }).click()
  expect((await stockWorkbookDownload).suggestedFilename()).toMatch(/^pharmacore-inventory-availability-\d{14}\.xlsx$/)
  const expiryResponse = page.waitForResponse(response => response.url().includes('/api/reports/stock-availability?') && response.url().includes('expiringAfter='))
  await page.getByRole('button', { name: '30 يوم' }).click()
  expect((await expiryResponse).ok()).toBeTruthy()

  const historyResponse = page.waitForResponse(response => response.url().includes('/api/reports/historical-sales?'))
  const coverageResponse = page.waitForResponse(response => response.url().includes('/api/reports/historical-sales/coverage'))
  await page.goto('/reports/history')
  const coverageResult = await coverageResponse
  expect(coverageResult.ok()).toBeTruthy()
  const coverage = await coverageResult.json() as { firstInsertedDate: string | null; lastInsertedDate: string | null; documentsWithSourceDate: number }
  expect(coverage.documentsWithSourceDate).toBe(3)
  expect(coverage.lastInsertedDate).toBe('2026-11-14')
  const historyResult = await historyResponse
  expect(historyResult.ok()).toBeTruthy()
  const historyData = await historyResult.json() as { totalCount: number; totalLineCount: number; items: unknown[] }
  expect(historyData.totalCount).toBe(3)
  expect(historyData.totalLineCount).toBe(3)
  expect(historyData.items.length).toBeGreaterThan(0)
  await expect(page.getByRole('heading', { name: 'نشاط المبيعات القديمة' })).toBeVisible()
  await expect(page.getByText('وقت الإدخال لا يمثل تاريخ البيع')).toBeVisible()
  await page.screenshot({ path: evidencePath('historical-sales-1440.png'), fullPage: true })
  const historyWorkbookDownload = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Excel' }).click()
  expect((await historyWorkbookDownload).suggestedFilename()).toMatch(/^pharmacore-sales-legacy-activity-\d{14}\.xlsx$/)
  const historySourceId = (historyData.items[0] as { sourceRecordId: string }).sourceRecordId
  await page.getByRole('link', { name: `فتح سجل المصدر ${historySourceId}` }).click()
  await expect(page.getByRole('heading', { name: /فاتورة بيع تاريخية|مرتجع بيع تاريخي/ })).toBeVisible()
  await page.goto('/reports/history')
  await expect(page.getByRole('heading', { name: 'نشاط المبيعات القديمة' })).toBeVisible()
  for (const width of [1920, 1440, 1366, 1280, 1024, 768, 390]) { await page.setViewportSize({ width, height: width < 500 ? 844 : 960 }); if (width === 1440 || width === 390) await page.screenshot({ path: evidencePath(`historical-sales-${width}.png`), fullPage: true }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), `historical report overflow at ${width}px`).toBeTruthy() }
})
