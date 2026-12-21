import { expect, test } from '@playwright/test'
import { mkdir } from 'node:fs/promises'
import path from 'node:path'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

function addMoney(left: string, right: string) {
  const units = (value: string) => {
    const [whole, fraction = ''] = value.split('.')
    return BigInt(whole) * 10_000n + BigInt((fraction + '0000').slice(0, 4))
  }
  const sum = units(left) + units(right)
  const whole = sum / 10_000n
  const fraction = String(sum % 10_000n).padStart(4, '0').replace(/0+$/, '')
  return fraction ? `${whole}.${fraction}` : String(whole)
}

test('owner verifies Sales, Inventory, and historical reports against this test’s own source rows', async ({ page, request }) => {
  test.setTimeout(180_000)
  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)
  const baselineOperating = await page.evaluate(async () => {
    const businessTime = await (await fetch('/api/platform/business-time', { credentials: 'include' })).json() as { businessDate: string }
    const year = Number(businessTime.businessDate.slice(0, 4))
    const month = Number(businessTime.businessDate.slice(5, 7))
    const result = await (await fetch(`/api/reports/operating-result?year=${year}&month=${month}&page=1&pageSize=25`, { credentials: 'include' })).json() as { current: { grossSalesText: string; salesDiscountsText: string; netSalesText: string } }
    return { businessDate: businessTime.businessDate, current: result.current }
  })
  const fixture = await page.evaluate(async () => {
    const suffix = `${Date.now()}-${crypto.randomUUID().slice(0, 8)}`
    const api = async <T>(path: string, body?: unknown): Promise<T> => {
      const response = await fetch(`/api${path}`, { method: body === undefined ? 'GET' : 'POST', credentials: 'include', headers: body === undefined ? undefined : { 'Content-Type': 'application/json' }, body: body === undefined ? undefined : JSON.stringify(body) })
      if (!response.ok) throw new Error(`fixture ${path} failed: ${response.status} ${await response.text()}`)
      return response.json() as Promise<T>
    }
    const storeDraft = await api<{ id: string; concurrencyToken: number }>('/inventory/stores', { code: `REPORT_${suffix}`, nameAr: `مخزن اختبار التقارير ${suffix}` })
    const store = await api<{ id: string; nameAr: string; concurrencyToken: number }>(`/inventory/stores/${storeDraft.id}/activate`, { concurrencyToken: storeDraft.concurrencyToken, reason: 'مخزن مستقل لاختبار تقارير التشغيل' })
    await api(`/inventory/stores/${store.id}/set-primary`, { concurrencyToken: store.concurrencyToken, reason: 'تجهيز مخزن تقارير معزول للبيع الاختباري' })
    const unit = await api<{ id: string }>('/products/units', { nameAr: `علبة تقرير ${suffix}`, code: `REPORT_UNIT_${suffix}` })
    const product = await api<{ id: string }>('/products', { nameAr: `صنف تقرير مستقل ${suffix}`, identifiers: [{ kind: 'ProductCode', rawValue: `REPORT_PRODUCT_${suffix}` }] })
    const packaging = await api<{ id: string; concurrencyToken: number }>(`/products/${product.id}/packaging`, { levels: [{ levelOrder: 1, unitDefinitionId: unit.id, unitsPerReferenceUnit: '1', sellable: true, purchasable: true }] })
    await api(`/products/${product.id}/packaging/${packaging.id}/approve`, { concurrencyToken: packaging.concurrencyToken, reason: 'اعتماد عبوة اختبار التقارير' })
    const price = await api<{ id: string }>(`/products/${product.id}/prices`, { unitDefinitionId: unit.id, priceText: '12.0000', currency: 'EGP' })
    const stock = await api<{ id: string }>('/inventory/stock-identities', { catalogProductId: product.id, storeLocationId: store.id, unitDefinitionId: unit.id, batchIdentityStatus: 'Absent' })
    const opening = await api<{ id: string; concurrencyToken: number }>('/inventory/opening-balances', { stockIdentityId: stock.id, unitDefinitionId: unit.id, sourceType: 'ManualModern', rawQuantityText: '4', mappingVersion: 'reports-real-e2e-v1', idempotencyKey: `reports-opening-${suffix}`, reason: 'رصيد مستقل لاختبار تقارير المخزون' })
    const approved = await api<{ concurrencyToken: number }>(`/inventory/opening-balances/${opening.id}/approve`, { concurrencyToken: opening.concurrencyToken, reason: 'اعتماد رصيد اختبار التقارير' })
    await api(`/inventory/opening-balances/${opening.id}/activate`, { concurrencyToken: approved.concurrencyToken, reason: 'تفعيل رصيد اختبار التقارير' })
    await api('/cash-financial/accounts', { storeLocationId: store.id, type: 'CashDrawer', name: `درج تقرير مستقل ${suffix}`, isDefault: true })
    const sale = await api<{ id: string; lines: { id: string }[] }>('/sales/checkout', { storeLocationId: store.id, idempotencyKey: `reports-sale-${suffix}`, lines: [{ productId: product.id, unitDefinitionId: unit.id, stockIdentityId: stock.id, priceId: price.id, quantityText: '1' }], allocations: [] })
    return { storeId: store.id, storeNameAr: store.nameAr, productId: product.id, productNameAr: `صنف تقرير مستقل ${suffix}`, saleId: sale.id }
  })

  const evidenceDir = path.resolve(process.cwd(), '../docs/modules/reports-analytics/evidence/2026-12-21')
  await mkdir(evidenceDir, { recursive: true })
  await page.setViewportSize({ width: 1440, height: 960 })
  await page.goto('/reports/sales')
  const salesResponsePromise = page.waitForResponse(response => response.url().includes('/api/reports/sales-analysis?') && response.url().includes(`storeId=${fixture.storeId}`))
  await page.getByRole('combobox', { name: 'المخزن' }).click()
  await page.getByRole('option').filter({ hasText: fixture.storeNameAr }).click()
  const salesResponse = await salesResponsePromise
  expect(salesResponse.ok(), await salesResponse.text()).toBeTruthy()
  const sales = await salesResponse.json() as { items: { id: string; documentNumber: number; lineCount: number; totalText: string }[]; totalCount: number; totalValueText: string }
  expect(sales.totalCount).toBe(1)
  expect(sales.items).toContainEqual(expect.objectContaining({ id: fixture.saleId, lineCount: 1, totalText: '12' }))
  expect(sales.totalValueText).toBe('12')
  await expect(page.getByText(String(sales.items.find(item => item.id === fixture.saleId)!.documentNumber), { exact: true }).first()).toBeVisible()
  await page.getByRole('combobox', { name: 'تجميع النتائج' }).click()
  const productGroupsPromise = page.waitForResponse(response => response.url().includes('/api/reports/sales-analysis/groups?') && response.url().includes('dimension=Product'))
  await page.getByRole('option', { name: 'حسب الصنف' }).click()
  const productGroupsResponse = await productGroupsPromise
  expect(productGroupsResponse.ok(), await productGroupsResponse.text()).toBeTruthy()
  const groups = await productGroupsResponse.json() as { items: { key: string; label: string }[]; totalGroupCount: number }
  expect(groups.totalGroupCount).toBe(1)
  expect(groups.items).toContainEqual(expect.objectContaining({ key: fixture.productId, label: fixture.productNameAr }))
  const salesCsv = page.waitForEvent('download')
  await page.getByRole('button', { name: 'طباعة وتصدير' }).click()
  await page.getByRole('menuitem', { name: 'تصدير CSV' }).click()
  expect((await salesCsv).suggestedFilename()).toMatch(/^pharmacore-sales-analysis_grouped-\d{14}\.csv$/)
  await page.screenshot({ path: path.join(evidenceDir, 'sales-analysis-1440.png'), fullPage: true })

  await page.goto('/reports/stock')
  const stockResponsePromise = page.waitForResponse(response => response.url().includes('/api/reports/stock-availability?') && response.url().includes(`storeId=${fixture.storeId}`))
  await page.getByRole('combobox', { name: 'المخزن' }).click()
  await page.getByRole('option').filter({ hasText: fixture.storeNameAr }).click()
  const stockResponse = await stockResponsePromise
  expect(stockResponse.ok(), await stockResponse.text()).toBeTruthy()
  const stock = await stockResponse.json() as { items: { productId: string; productNameAr: string; exactNumerator: string; exactDenominator: string }[]; totalCount: number; availableCount: number; sellableCount: number }
  expect(stock.totalCount).toBe(1)
  expect(stock.availableCount).toBe(1)
  expect(stock.sellableCount).toBe(1)
  expect(stock.items).toContainEqual(expect.objectContaining({ productId: fixture.productId, productNameAr: fixture.productNameAr, exactNumerator: '3', exactDenominator: '1' }))
  await expect(page.getByText(fixture.productNameAr).first()).toBeVisible()
  await page.screenshot({ path: path.join(evidenceDir, 'stock-availability-1440.png'), fullPage: true })

  const historyResponsePromise = page.waitForResponse(response => response.url().includes('/api/reports/historical-sales?'))
  await page.goto('/reports/history')
  await expect(page.getByRole('heading', { name: 'نشاط المبيعات القديمة' })).toBeVisible()
  const historyResponse = await historyResponsePromise
  expect(historyResponse.ok(), await historyResponse.text()).toBeTruthy()
  const history = await historyResponse.json() as { totalCount: number; items: unknown[] }
  // This operational-sale fixture is deliberately separate from legacy source evidence.
  // An empty archive is valid and must not fabricate history from modern invoices.
  expect(history.totalCount).toBe(0)
  expect(history.items).toHaveLength(0)
  await expect(page.getByText('مفيش مستندات مطابقة').first()).toBeVisible()
  await page.setViewportSize({ width: 390, height: 844 })
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy()
  await page.screenshot({ path: path.join(evidenceDir, 'historical-sales-390.png'), fullPage: true })

  const year = Number(baselineOperating.businessDate.slice(0, 4))
  const month = Number(baselineOperating.businessDate.slice(5, 7))
  const operatingResponsePromise = page.waitForResponse(response => response.url().includes('/api/reports/operating-result?') && response.url().includes(`year=${year}`) && response.url().includes(`month=${month}`))
  const operatingEvidenceDir = path.resolve(process.cwd(), '../docs/modules/reports-analytics/evidence/2026-12-21')
  await mkdir(operatingEvidenceDir, { recursive: true })
  await page.setViewportSize({ width: 1440, height: 960 })
  await page.goto('/reports/operating-result')
  await expect(page.getByRole('heading', { name: 'نتيجة التشغيل الشهرية' })).toBeVisible()
  const operatingResponse = await operatingResponsePromise
  expect(operatingResponse.ok(), await operatingResponse.text()).toBeTruthy()
  const operating = await operatingResponse.json() as { current: { grossSalesText: string; salesDiscountsText: string; netSalesText: string; operatingResultText: string | null; operatingResultComplete: boolean } }
  expect(operating.current.grossSalesText).toBe(addMoney(baselineOperating.current.grossSalesText, '12'))
  expect(operating.current.salesDiscountsText).toBe(baselineOperating.current.salesDiscountsText)
  expect(operating.current.netSalesText).toBe(addMoney(baselineOperating.current.netSalesText, '12'))
  expect(operating.current.operatingResultText).toBeNull()
  expect(operating.current.operatingResultComplete).toBeFalsy()
  await expect(page.getByText(`${operating.current.netSalesText} ج.م`).first()).toBeVisible()
  await page.screenshot({ path: path.join(operatingEvidenceDir, 'operating-result-1440.png'), fullPage: true })

  const csvDownload = page.waitForEvent('download')
  await page.getByRole('button', { name: 'طباعة وتصدير' }).click()
  await page.getByRole('menuitem', { name: 'تصدير CSV' }).click()
  expect((await csvDownload).suggestedFilename()).toMatch(/^pharmacore-financial-operating-result-\d{14}\.csv$/)
  const excelDownload = page.waitForEvent('download')
  await page.getByRole('button', { name: 'طباعة وتصدير' }).click()
  await page.getByRole('menuitem', { name: 'تصدير Excel' }).click()
  expect((await excelDownload).suggestedFilename()).toMatch(/^pharmacore-financial-operating-result-\d{14}\.xlsx$/)

  await page.setViewportSize({ width: 390, height: 844 })
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy()
  await expect(page.getByRole('heading', { name: 'نتيجة التشغيل الشهرية' })).toBeVisible()
  await page.screenshot({ path: path.join(operatingEvidenceDir, 'operating-result-390.png'), fullPage: true })
  await page.getByRole('button', { name: 'طباعة وتصدير' }).click()
  await page.getByRole('menuitem', { name: 'طباعة التقرير كاملًا' }).click()
  await expect(page.getByLabel('نسخة الطباعة: نتيجة التشغيل الشهرية')).toBeAttached()
  await page.emulateMedia({ media: 'print' })
  await page.pdf({ path: path.join(operatingEvidenceDir, 'operating-result-a4.pdf'), format: 'A4', printBackground: true, preferCSSPageSize: true })
  await page.emulateMedia({ media: 'screen' })
  await page.setViewportSize({ width: 1440, height: 960 })
  const dashboardOperatingPromise = page.waitForResponse(response => response.url().includes('/api/reports/operating-result?'))
  await page.goto('/reports/dashboard')
  await dashboardOperatingPromise
  await expect(page.getByRole('link', { name: 'فتح تقرير نتيجة التشغيل الشهري' })).toBeVisible()
})
