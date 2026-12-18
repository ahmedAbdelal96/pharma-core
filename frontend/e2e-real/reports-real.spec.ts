import { expect, test } from '@playwright/test'
import { mkdir } from 'node:fs/promises'
import path from 'node:path'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test('real Chromium discovers and runs the three reporting reference workspaces', async ({ page, request }) => {
  test.setTimeout(240_000)
  const evidenceDir = path.resolve(process.cwd(), '../docs/modules/reports-analytics/evidence/2026-12-17')
  const evidencePath = (name: string) => path.join(evidenceDir, name)
  await mkdir(evidenceDir, { recursive: true })
  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)
  await page.setViewportSize({ width: 1440, height: 960 })
  await page.addInitScript(() => { window.print = () => undefined })
  const catalogResponse = page.waitForResponse(response => response.url().includes('/api/reports/catalog'))
  const preferencesResponse = page.waitForResponse(response => response.url().includes('/api/reports/preferences') && response.request().method() === 'GET')
  await page.goto('/reports')
  await expect(page.getByRole('heading', { name: 'مركز التقارير' })).toBeVisible()
  expect((await (await catalogResponse).json() as { id: string }[]).map(item => item.id)).toEqual(expect.arrayContaining(['sales.analysis', 'inventory.availability', 'sales.legacy-activity']))
  const preferencesResult = await preferencesResponse
  expect(preferencesResult.ok(), await preferencesResult.text()).toBeTruthy()
  const addSalesFavorite = page.getByRole('button', { name: 'إضافة تحليل المبيعات للمفضلة' })
  if (await addSalesFavorite.isVisible().catch(() => false)) {
    await expect(addSalesFavorite).toBeEnabled()
    const favoriteSaved = page.waitForResponse(response => response.url().includes('/api/reports/preferences') && response.request().method() === 'PUT')
    await addSalesFavorite.click()
    const favoriteResponse = await favoriteSaved
    expect(favoriteResponse.ok(), await favoriteResponse.text()).toBeTruthy()
  }
  await expect(page.getByRole('heading', { name: 'المفضلة' })).toBeVisible()
  await page.screenshot({ path: evidencePath('reports-center-1440.png'), fullPage: true })
  for (const width of [1920, 1440, 1366, 1280, 1024, 768, 390]) { await page.setViewportSize({ width, height: width < 500 ? 844 : 960 }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), `reports center overflow at ${width}px`).toBeTruthy() }
  await page.setViewportSize({ width: 1440, height: 960 })

  const salesResponse = page.waitForResponse(response => response.url().includes('/api/reports/sales-analysis?') && response.url().includes('from='))
  await page.getByRole('link', { name: /تحليل المبيعات/ }).first().click()
  const salesResult = await salesResponse
  expect(salesResult.ok(), `sales analysis returned HTTP ${salesResult.status()}`).toBeTruthy()
  const salesDataResponse = await page.context().request.get(salesResult.url())
  expect(salesDataResponse.ok(), `sales analysis retry returned HTTP ${salesDataResponse.status()}`).toBeTruthy()
  const salesData = await salesDataResponse.json() as { totalCount: number; previousTotalCount: number; dailyTotals: unknown[]; items: unknown[] }
  console.log(`REPORT_BROWSER_SALES url=${salesResult.url()} totalCount=${salesData.totalCount} previousTotalCount=${salesData.previousTotalCount}`)
  expect(salesData.totalCount).toBeGreaterThan(25)
  expect(salesData.previousTotalCount).toBeGreaterThan(0)
  expect(salesData.dailyTotals.length).toBeGreaterThan(1)
  expect(salesData.items.length).toBeGreaterThan(0)
  await expect(page.getByRole('heading', { name: 'تحليل المبيعات' })).toBeVisible()
  await expect(page.getByText('القيمة التجارية للفواتير')).toBeVisible()
  const weeklyResponse = page.waitForResponse(response => response.url().includes('/api/reports/sales-analysis?') && response.url().includes('groupBy=week'))
  await page.getByRole('button', { name: 'أسبوعي' }).click()
  expect((await weeklyResponse).ok()).toBeTruthy()
  await page.screenshot({ path: evidencePath('sales-analysis-1440.png'), fullPage: true })
  for (const dimension of ['BusinessDate', 'Customer', 'Store', 'Product', 'Employee', 'PaymentMethod']) {
    const groupsResponse = page.waitForResponse(response => response.url().includes('/api/reports/sales-analysis/groups?') && response.url().includes(`dimension=${dimension}`))
    await page.getByRole('combobox', { name: 'تجميع النتائج' }).click()
    await page.getByRole('option', { name: dimension === 'BusinessDate' ? 'حسب يوم العمل' : dimension === 'PaymentMethod' ? 'حسب طريقة الدفع' : `حسب ${dimension === 'Customer' ? 'العميل' : dimension === 'Store' ? 'المخزن' : dimension === 'Product' ? 'الصنف' : 'الموظف'}` }).click()
    const groupedResponse = await groupsResponse
    expect(groupedResponse.ok(), `sales grouping ${dimension}: ${groupedResponse.ok() ? '' : await groupedResponse.text()}`).toBeTruthy()
    const groupData = await groupedResponse.json() as { items: { label: string }[] }
    if (dimension === 'Product' && groupData.items.length) {
      const detailResponse = page.waitForResponse(response => response.url().includes('/api/reports/sales-analysis/groups/details?'))
      await page.getByRole('button', { name: `عرض تفاصيل ${groupData.items[0]!.label}` }).click()
      expect((await detailResponse).ok()).toBeTruthy()
      await page.screenshot({ path: evidencePath('sales-analysis-grouped-product-1440.png'), fullPage: true })
    }
  }
  const groupedSalesCsv = page.waitForEvent('download')
  await page.getByRole('button', { name: 'طباعة وتصدير' }).click()
  await page.getByRole('menuitem', { name: 'تصدير CSV' }).click()
  expect((await groupedSalesCsv).suggestedFilename()).toMatch(/^pharmacore-sales-analysis_grouped-\d{14}\.csv$/)
  await page.getByRole('combobox', { name: 'تجميع النتائج' }).click()
  await page.getByRole('option', { name: 'حسب الصنف' }).click()
  const groupedSalesPrintRequest = page.waitForResponse(response => response.url().includes('/api/reports/sales-analysis/groups?') && response.url().includes('dimension=Product') && response.url().includes('pageSize=100'))
  await page.getByRole('button', { name: 'طباعة وتصدير' }).click()
  await page.getByRole('menuitem', { name: 'طباعة التقرير كاملًا' }).click()
  expect((await groupedSalesPrintRequest).ok()).toBeTruthy()
  await page.emulateMedia({ media: 'print' })
  await expect(page.getByText('تحليل المبيعات حسب المجموعة')).toBeVisible()
  await page.screenshot({ path: evidencePath('sales-analysis-grouped-print-preview.png'), fullPage: true })
  await page.pdf({ path: evidencePath('sales-analysis-grouped.pdf'), format: 'A4', landscape: true, printBackground: true })
  await page.emulateMedia({ media: 'screen' })
  await page.getByRole('combobox', { name: 'تجميع النتائج' }).click()
  await page.getByRole('option', { name: 'الفواتير بالتفصيل' }).click()
  await page.getByText('خيارات العرض', { exact: true }).click()
  await page.getByRole('button', { name: 'اختيار أعمدة sales.analysis' }).click()
  const columnsDialog = page.getByRole('dialog', { name: 'أعمدة التقرير' })
  await columnsDialog.getByRole('button', { name: 'رقم الفاتورة' }).click()
  await columnsDialog.getByRole('button', { name: 'تم' }).click()
  await expect(page.getByRole('columnheader', { name: 'رقم الفاتورة' })).toHaveCount(0)
  await page.getByText('خيارات العرض', { exact: true }).click()
  await page.getByRole('button', { name: 'حفظ العرض' }).click()
  const savedViewName = `اختبار العرض ${Date.now()}`
  await page.getByLabel('اسم العرض').fill(savedViewName)
  const viewSaved = page.waitForResponse(response => response.url().includes('/api/reports/preferences') && response.request().method() === 'PUT')
  await page.getByRole('dialog').getByRole('button', { name: 'حفظ العرض' }).click()
  const viewResponse = await viewSaved
  expect(viewResponse.ok(), await viewResponse.text()).toBeTruthy()
  await expect(page.getByRole('combobox', { name: 'اختيار عرض محفوظ' })).toContainText(savedViewName)
  const savedPreferences = await viewResponse.json() as { savedViews: { visibleColumns: string[] }[] }
  expect(savedPreferences.savedViews[0]?.visibleColumns).not.toContain('number')
  const dailyResponse = page.waitForResponse(response => response.url().includes('/api/reports/sales-analysis?') && response.url().includes('groupBy=day'))
  await page.getByRole('button', { name: 'يومي' }).click()
  expect((await dailyResponse).ok()).toBeTruthy()
  await page.getByRole('button', { name: 'تطبيق', exact: true }).click()
  await expect(page.locator('[data-report-view-options]')).not.toHaveAttribute('open', '')
  await expect(page.getByRole('button', { name: 'أسبوعي' })).toHaveAttribute('aria-pressed', 'true')
  await expect(page.getByRole('columnheader', { name: 'رقم الفاتورة' })).toHaveCount(0)
  for (const width of [1920, 1440, 1366, 1280, 1024, 768, 390]) { await page.setViewportSize({ width, height: width < 500 ? 844 : 960 }); if (width === 390) { await page.screenshot({ path: evidencePath('sales-analysis-390.png'), fullPage: true }); await expect(page.locator('[aria-label="فواتير البيع"] article').first()).toBeVisible(); await expect(page.getByRole('link', { name: /فتح الفاتورة/ }).first()).toBeVisible() } expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), `sales analysis overflow at ${width}px`).toBeTruthy() }
  await page.setViewportSize({ width: 1440, height: 960 })
  const salesCsvResponse = page.waitForResponse(response => response.url().includes('/api/reports/sales-analysis/export.csv?'))
  const salesDownload = page.waitForEvent('download')
  const salesOutputButton = page.getByRole('button', { name: 'طباعة وتصدير' })
  await expect(salesOutputButton).toBeVisible()
  await salesOutputButton.click({ timeout: 5000 })
  await expect(page.getByRole('menuitem', { name: 'تصدير CSV' })).toBeVisible({ timeout: 5000 })
  await page.getByRole('menuitem', { name: 'تصدير CSV' }).click()
  const salesCsvResult = await salesCsvResponse
  expect(salesCsvResult.ok(), await salesCsvResult.text()).toBeTruthy()
  expect((await salesDownload).suggestedFilename()).toMatch(/^pharmacore-sales-analysis-\d{14}\.csv$/)
  const salesXlsxResponse = page.waitForResponse(response => response.url().includes('/api/reports/sales-analysis/export.xlsx?'))
  const workbookDownload = page.waitForEvent('download')
  await page.getByRole('button', { name: 'طباعة وتصدير' }).click()
  await page.getByRole('menuitem', { name: 'تصدير Excel' }).click()
  const salesXlsxResult = await salesXlsxResponse
  expect(salesXlsxResult.ok(), await salesXlsxResult.text()).toBeTruthy()
  const workbook = await workbookDownload
  expect(workbook.suggestedFilename()).toMatch(/^pharmacore-sales-analysis-\d{14}\.xlsx$/)
  const workbookPath = await workbook.path()
  expect(workbookPath).toBeTruthy()
  const workbookBytes = await (await import('node:fs/promises')).readFile(workbookPath!)
  expect(workbookBytes.subarray(0, 2).toString()).toBe('PK')
  const fullPrintRequest = page.waitForResponse(response => response.url().includes('/api/reports/sales-analysis?') && response.url().includes('pageSize=100'))
  await page.getByRole('button', { name: 'طباعة وتصدير' }).click()
  await page.getByRole('menuitem', { name: 'طباعة التقرير كاملًا' }).click()
  expect((await fullPrintRequest).ok()).toBeTruthy()
  await page.emulateMedia({ media: 'print' })
  await expect(page.getByText('PharmaCore · إدارة الصيدلية')).toBeVisible()
  await page.screenshot({ path: evidencePath('sales-analysis-print-preview.png'), fullPage: true })
  const printPdf = await page.pdf({ path: evidencePath('sales-analysis.pdf'), format: 'A4', landscape: true, printBackground: true })
  expect(printPdf.subarray(0, 5).toString()).toBe('%PDF-')
  expect(printPdf.toString('latin1').match(/\/Type\s*\/Page\b/g)?.length ?? 0).toBeGreaterThan(1)
  await page.emulateMedia({ media: 'screen' })

  const stockResponse = page.waitForResponse(response => response.url().includes('/api/reports/stock-availability?'))
  await page.goto('/reports/stock')
  const stockResult = await stockResponse
  expect(stockResult.ok()).toBeTruthy()
  const stockData = await stockResult.json() as { totalCount: number; sellableCount: number; items: { productNameAr: string; stockStatus: string; sellable: boolean; nonSellableReason: string | null; expiryDate: string | null }[] }
  expect(stockData.totalCount).toBeGreaterThan(5)
  expect(stockData.items.some(item => item.productNameAr.includes('باراسيتامول'))).toBeTruthy()
  const expiredPosition = stockData.items.find(item => item.nonSellableReason === 'Expired')
  expect(expiredPosition, 'fixture includes an expired physical stock position').toBeTruthy()
  expect(expiredPosition?.stockStatus).toBe('Available')
  expect(expiredPosition?.sellable).toBe(false)
  expect(stockData.sellableCount).toBeLessThan(stockData.totalCount)
  await expect(page.getByRole('heading', { name: 'الأرصدة والصلاحية' })).toBeVisible()
  await expect(page.getByRole('table')).toBeVisible()
  await page.screenshot({ path: evidencePath('stock-availability-1440.png'), fullPage: true })
  for (const dimension of ['Product', 'Store', 'Unit', 'ExpiryStatus']) {
    const groupsResponse = page.waitForResponse(response => response.url().includes('/api/reports/stock-availability/groups?') && response.url().includes(`dimension=${dimension}`))
    await page.getByRole('combobox', { name: 'تجميع النتائج' }).click()
    await page.getByRole('option', { name: dimension === 'Product' ? 'حسب الصنف' : dimension === 'Store' ? 'حسب المخزن' : dimension === 'Unit' ? 'حسب الوحدة' : 'حسب حالة الصلاحية' }).click()
    const groupedResponse = await groupsResponse
    expect(groupedResponse.ok(), `stock grouping ${dimension}`).toBeTruthy()
    const groupData = await groupedResponse.json() as { items: { label: string }[] }
    if (dimension === 'Product' && groupData.items.length) {
      const detailResponse = page.waitForResponse(response => response.url().includes('/api/reports/stock-availability/groups/details?'))
      await page.getByRole('button', { name: `عرض تفاصيل ${groupData.items[0]!.label}` }).click()
      expect((await detailResponse).ok()).toBeTruthy()
    }
  }
  const groupedStockExcel = page.waitForEvent('download')
  await page.getByRole('button', { name: 'طباعة وتصدير' }).click()
  await page.getByRole('menuitem', { name: 'تصدير Excel' }).click()
  expect((await groupedStockExcel).suggestedFilename()).toMatch(/^pharmacore-inventory-availability_grouped-\d{14}\.xlsx$/)
  const groupedStockPrintRequest = page.waitForResponse(response => response.url().includes('/api/reports/stock-availability/groups?') && response.url().includes('dimension=ExpiryStatus') && response.url().includes('pageSize=100'))
  await page.getByRole('button', { name: 'طباعة وتصدير' }).click()
  await page.getByRole('menuitem', { name: 'طباعة التقرير كاملًا' }).click()
  expect((await groupedStockPrintRequest).ok()).toBeTruthy()
  await page.emulateMedia({ media: 'print' })
  await expect(page.getByText('الأرصدة حسب المجموعة')).toBeVisible()
  await page.screenshot({ path: evidencePath('stock-availability-grouped-print-preview.png'), fullPage: true })
  await page.pdf({ path: evidencePath('stock-availability-grouped.pdf'), format: 'A4', landscape: true, printBackground: true })
  await page.emulateMedia({ media: 'screen' })
  await page.getByRole('combobox', { name: 'تجميع النتائج' }).click()
  await page.getByRole('option', { name: 'الأرصدة بالتفصيل' }).click()
  const stockPrintRequest = page.waitForResponse(response => response.url().includes('/api/reports/stock-availability?') && response.url().includes('pageSize=100'))
  await page.getByRole('button', { name: 'طباعة وتصدير' }).click()
  await page.getByRole('menuitem', { name: 'طباعة التقرير كاملًا' }).click()
  expect((await stockPrintRequest).ok()).toBeTruthy()
  await page.emulateMedia({ media: 'print' })
  await expect(page.getByText('PharmaCore · إدارة الصيدلية')).toBeVisible()
  await page.screenshot({ path: evidencePath('stock-availability-print-preview.png'), fullPage: true })
  await page.pdf({ path: evidencePath('stock-availability.pdf'), format: 'A4', landscape: true, printBackground: true })
  await page.emulateMedia({ media: 'screen' })
  for (const width of [1920, 1440, 1366, 1280, 1024, 768, 390]) { await page.setViewportSize({ width, height: width < 500 ? 844 : 960 }); if (width === 390) await page.screenshot({ path: evidencePath('stock-availability-390.png'), fullPage: true }); expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), `stock report overflow at ${width}px`).toBeTruthy() }
  await page.setViewportSize({ width: 1440, height: 960 })
  const stockWorkbookDownload = page.waitForEvent('download')
  await page.getByRole('button', { name: 'طباعة وتصدير' }).click()
  await page.getByRole('menuitem', { name: 'تصدير Excel' }).click()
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
  for (const dimension of ['SourceChronology', 'Product', 'Customer', 'Store', 'Actor']) {
    const groupsResponse = page.waitForResponse(response => response.url().includes('/api/reports/historical-sales/groups?') && response.url().includes(`dimension=${dimension}`))
    await page.getByRole('combobox', { name: 'تجميع النتائج' }).click()
    await page.getByRole('option', { name: dimension === 'SourceChronology' ? 'حسب وقت الإدخال' : dimension === 'Product' ? 'حسب الصنف المرتبط' : dimension === 'Customer' ? 'حسب العميل المرتبط' : dimension === 'Store' ? 'حسب المخزن المرتبط' : 'حسب الموظف المرتبط' }).click()
    const groupedResponse = await groupsResponse
    expect(groupedResponse.ok(), `historical grouping ${dimension}`).toBeTruthy()
    const groupData = await groupedResponse.json() as { items: { label: string }[] }
    if (dimension === 'SourceChronology' && groupData.items.length) {
      const detailResponse = page.waitForResponse(response => response.url().includes('/api/reports/historical-sales/groups/details?'))
      await page.getByRole('button', { name: `عرض تفاصيل ${groupData.items[0]!.label}` }).click()
      expect((await detailResponse).ok()).toBeTruthy()
    }
  }
  const groupedHistoryCsv = page.waitForEvent('download')
  await page.getByRole('button', { name: 'طباعة وتصدير' }).click()
  await page.getByRole('menuitem', { name: 'تصدير CSV' }).click()
  expect((await groupedHistoryCsv).suggestedFilename()).toMatch(/^pharmacore-sales-legacy-activity_grouped-\d{14}\.csv$/)
  const groupedHistoryPrintRequest = page.waitForResponse(response => response.url().includes('/api/reports/historical-sales/groups?') && response.url().includes('dimension=Actor') && response.url().includes('pageSize=100'))
  await page.getByRole('button', { name: 'طباعة وتصدير' }).click()
  await page.getByRole('menuitem', { name: 'طباعة التقرير كاملًا' }).click()
  expect((await groupedHistoryPrintRequest).ok()).toBeTruthy()
  await page.emulateMedia({ media: 'print' })
  await expect(page.getByText('نشاط المبيعات القديمة حسب المجموعة')).toBeVisible()
  await page.screenshot({ path: evidencePath('historical-sales-grouped-print-preview.png'), fullPage: true })
  await page.pdf({ path: evidencePath('historical-sales-grouped.pdf'), format: 'A4', landscape: true, printBackground: true })
  await page.emulateMedia({ media: 'screen' })
  await page.getByRole('combobox', { name: 'تجميع النتائج' }).click()
  await page.getByRole('option', { name: 'المستندات بالتفصيل' }).click()
  const historyPrintRequest = page.waitForResponse(response => response.url().includes('/api/reports/historical-sales?') && response.url().includes('pageSize=100'))
  await page.getByRole('button', { name: 'طباعة وتصدير' }).click()
  await page.getByRole('menuitem', { name: 'طباعة التقرير كاملًا' }).click()
  expect((await historyPrintRequest).ok()).toBeTruthy()
  await page.emulateMedia({ media: 'print' })
  await expect(page.getByText('PharmaCore · إدارة الصيدلية')).toBeVisible()
  await page.screenshot({ path: evidencePath('historical-sales-print-preview.png'), fullPage: true })
  await page.pdf({ path: evidencePath('historical-sales.pdf'), format: 'A4', landscape: true, printBackground: true })
  await page.emulateMedia({ media: 'screen' })
  const historyWorkbookDownload = page.waitForEvent('download')
  await page.getByRole('button', { name: 'طباعة وتصدير' }).click()
  await page.getByRole('menuitem', { name: 'تصدير Excel' }).click()
  expect((await historyWorkbookDownload).suggestedFilename()).toMatch(/^pharmacore-sales-legacy-activity-\d{14}\.xlsx$/)
  const historySourceId = (historyData.items[0] as { sourceRecordId: string }).sourceRecordId
  await page.getByRole('link', { name: `فتح سجل المصدر ${historySourceId}` }).click()
  await expect(page.getByRole('heading', { name: /فاتورة بيع تاريخية|مرتجع بيع تاريخي/ })).toBeVisible()
  await page.goto('/customers')
  const customerSalesLink = page.getByRole('link', { name: 'تحليل مبيعات عميل اختبار تقارير' })
  await expect(customerSalesLink).toBeVisible()
  const customerSalesResponse = page.waitForResponse(response => response.url().includes('/api/reports/sales-analysis?') && response.url().includes('customerId='))
  await customerSalesLink.click()
  const customerSalesResult = await customerSalesResponse
  expect(customerSalesResult.ok()).toBeTruthy()
  expect((await customerSalesResult.json() as { totalCount: number }).totalCount).toBe(10)
  const costingResponse = page.waitForResponse(response => response.url().includes('/api/reports/costing-summary?'))
  await page.goto('/reports/dashboard')
  const costingResult = await costingResponse
  expect(costingResult.ok(), await costingResult.text()).toBeTruthy()
  const costingData = await costingResult.json() as { saleLineCount: number; unknownCostLineCount: number; knownPhysicalInventoryValueText: string; saleCostCoverageComplete: boolean }
  expect(costingData.saleLineCount).toBeGreaterThan(0)
  expect(costingData.unknownCostLineCount).toBeGreaterThanOrEqual(0)
  expect(costingData.knownPhysicalInventoryValueText).toMatch(/^\d+(?:\.\d{1,4})?$/)
  await expect(page.getByRole('heading', { name: 'التكلفة وتغطية المخزون' })).toBeVisible()
  await expect(page.getByText(/مساهمة الربح متاحة في تقرير منفصل فقط عند اكتمال/)).toBeVisible()
  expect(costingData.saleCostCoverageComplete).toBe(false)
  await page.screenshot({ path: evidencePath('costing-summary-dashboard-1440.png'), fullPage: true })
  await page.goto('/reports/history')
  await expect(page.getByRole('heading', { name: 'نشاط المبيعات القديمة' })).toBeVisible()
  for (const width of [1920, 1440, 1366, 1280, 1024, 768, 390]) { await page.setViewportSize({ width, height: width < 500 ? 844 : 960 }); if (width === 1440 || width === 390) await page.screenshot({ path: evidencePath(`historical-sales-${width}.png`), fullPage: true }); if (width === 390) { await expect(page.getByText('فلاتر إضافية')).toBeVisible(); await expect(page.getByRole('combobox', { name: 'نوع المستند' })).not.toBeVisible(); await page.getByText('فلاتر إضافية').click(); await expect(page.getByRole('combobox', { name: 'نوع المستند' })).toBeVisible(); await page.getByText('فلاتر إضافية').click() } expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth), `historical report overflow at ${width}px`).toBeTruthy() }
  const heapBefore = await page.evaluate(() => (performance as Performance & { memory?: { usedJSHeapSize: number } }).memory?.usedJSHeapSize ?? null)
  const routeVisits = [
    ['/reports', 'مركز التقارير'],
    ['/reports/sales', 'تحليل المبيعات'],
    ['/reports/stock', 'الأرصدة والصلاحية'],
    ['/reports/history', 'نشاط المبيعات القديمة'],
  ] as const
  for (let cycle = 0; cycle < 2; cycle++) {
    for (const [route, heading] of routeVisits) {
      await page.goto(route)
      await expect(page.getByRole('heading', { name: heading })).toBeVisible()
    }
  }
  const heapAfter = await page.evaluate(() => (performance as Performance & { memory?: { usedJSHeapSize: number } }).memory?.usedJSHeapSize ?? null)
  console.log(`BROWSER_ROUTE_SESSION navigations=${routeVisits.length * 2} heapBeforeBytes=${heapBefore ?? 'unavailable'} heapAfterBytes=${heapAfter ?? 'unavailable'} database=isolated-pharmacore_test`)
})
