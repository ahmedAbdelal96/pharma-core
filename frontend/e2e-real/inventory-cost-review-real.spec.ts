import { expect, test } from '@playwright/test'
import { mkdir } from 'node:fs/promises'
import path from 'node:path'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test('owner approves a verified opening cost and reviews its audited history', async ({ page, request }) => {
  test.setTimeout(120_000)
  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)
  const fixture = await page.evaluate(async () => {
    const suffix = `${Date.now()}-${crypto.randomUUID().slice(0, 8)}`
    const api = async <T>(path: string, body?: unknown): Promise<T> => {
      const response = await fetch(`/api${path}`, { method: body === undefined ? 'GET' : 'POST', credentials: 'include', headers: body === undefined ? undefined : { 'Content-Type': 'application/json' }, body: body === undefined ? undefined : JSON.stringify(body) })
      if (!response.ok) throw new Error(`fixture ${path} failed: ${response.status} ${await response.text()}`)
      return response.json() as Promise<T>
    }
    const productName = 'صنف تكلفة تجريبي'
    const code = `COST-REVIEW-${suffix}`
    const product = await api<{ id: string }>('/products', { nameAr: productName, identifiers: [{ kind: 'ProductCode', rawValue: code }] })
    const unit = await api<{ id: string }>('/products/units', { nameAr: 'علبة' })
    const packaging = await api<{ id: string; concurrencyToken: number }>(`/products/${product.id}/packaging`, { levels: [{ levelOrder: 1, unitDefinitionId: unit.id, unitsPerReferenceUnit: '1', sellable: true, purchasable: true }] })
    await api(`/products/${product.id}/packaging/${packaging.id}/approve`, { concurrencyToken: packaging.concurrencyToken, reason: 'تجهيز اختبار معزول لمراجعة التكلفة' })
    const stores = await api<{ items: { id: string; isPrimary: boolean }[] }>('/inventory/stores?page=1&pageSize=100')
    let store = stores.items.find(item => item.isPrimary)
    if (!store) {
      const created = await api<{ id: string; concurrencyToken: number }>('/inventory/stores', {
        code: `COST_REVIEW_${suffix}`,
        nameAr: `مخزن مراجعة التكلفة ${suffix}`,
      })
      store = await api<{ id: string; isPrimary: boolean }>(`/inventory/stores/${created.id}/activate`, {
        concurrencyToken: created.concurrencyToken,
        reason: 'إنشاء مخزن مستقل لاختبار مراجعة التكلفة',
      })
    }
    const identity = await api<{ id: string }>('/inventory/stock-identities', { catalogProductId: product.id, storeLocationId: store.id, unitDefinitionId: unit.id, batchIdentityStatus: 'Absent' })
    const sourceReference = `e2e-cost-review-${suffix}`
    const baseline = await api<{ id: string; concurrencyToken: number }>('/inventory/opening-balances', { stockIdentityId: identity.id, unitDefinitionId: unit.id, sourceType: 'ManualModern', rawQuantityText: '12.375', mappingVersion: 'e2e-isolated-v1', idempotencyKey: sourceReference, reason: 'رصيد افتتاحي لاختبار منفصل' })
    const approved = await api<{ concurrencyToken: number }>(`/inventory/opening-balances/${baseline.id}/approve`, { concurrencyToken: baseline.concurrencyToken, reason: 'اعتماد رصيد اختبار منفصل' })
    await api(`/inventory/opening-balances/${baseline.id}/activate`, { concurrencyToken: approved.concurrencyToken, reason: 'تفعيل رصيد اختبار منفصل' })
    const price = await api<{ id: string }>(`/products/${product.id}/prices`, { unitDefinitionId: unit.id, priceText: '12.0000', currency: 'EGP' })
    const accounts = await api<{ items: { isDefault: boolean; type: string; isActive: boolean }[] }>(`/cash-financial/accounts?storeLocationId=${store.id}&page=1&pageSize=100`)
    if (!accounts.items.some(item => item.type === 'CashDrawer' && item.isDefault && item.isActive))
      await api('/cash-financial/accounts', { storeLocationId: store.id, type: 'CashDrawer', name: `درج تكلفة ${suffix}`, isDefault: true })
    return { productName, code, sourceReference, baselineId: baseline.id, productId: product.id, stockIdentityId: identity.id, unitId: unit.id, storeId: store.id, priceId: price.id }
  })
  const evidenceDir = path.resolve(process.cwd(), '../docs/modules/reports-analytics/evidence/2026-12-18')
  await mkdir(evidenceDir, { recursive: true })
  await page.setViewportSize({ width: 1440, height: 960 })
  await page.goto('/inventory/cost-review/opening')
  await expect(page.getByRole('heading', { name: 'مراجعة تكلفة رصيد البداية' })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'سجل اعتماد التكلفة' })).toBeVisible()
  const row = page.getByRole('row').filter({ hasText: fixture.baselineId })
  await expect(row).toBeVisible()
  await expect(row).toContainText('12 3/8')
  await page.screenshot({ path: path.join(evidenceDir, 'opening-cost-review-queue-1440.png'), fullPage: true })
  await page.setViewportSize({ width: 390, height: 844 })
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy()
  await expect(page.getByText(fixture.productName).last()).toBeVisible()
  await page.screenshot({ path: path.join(evidenceDir, 'opening-cost-review-queue-390.png'), fullPage: true })
  await page.setViewportSize({ width: 1440, height: 960 })
  await row.getByRole('button', { name: 'مراجعة' }).click()
  await page.getByLabel('إجمالي تكلفة الاستحواذ بالجنيه').fill('89.5000')
  await page.getByLabel('مرجع مستند التكلفة').fill('INV-COST-REVIEW-001')
  await page.getByLabel('سبب الاعتماد').fill('فاتورة شراء موثقة للمراجعة')
  const approved = page.waitForResponse(response => response.url().includes('/api/inventory/cost-review/opening/') && response.request().method() === 'POST')
  await page.getByRole('button', { name: 'اعتماد التكلفة', exact: true }).click()
  expect((await approved).ok()).toBeTruthy()
  await expect(page.getByRole('cell', { name: 'INV-COST-REVIEW-001', exact: true }).first()).toBeVisible()
  await expect(page.getByText('89.5000 ج.م', { exact: true }).first()).toBeVisible()
  await page.screenshot({ path: path.join(evidenceDir, 'opening-cost-review-1440.png'), fullPage: true })
  await page.setViewportSize({ width: 390, height: 844 })
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy()
  await expect(page.getByText('INV-COST-REVIEW-001', { exact: true }).last()).toBeVisible()
  await page.screenshot({ path: path.join(evidenceDir, 'opening-cost-review-390.png'), fullPage: true })

  await page.setViewportSize({ width: 1440, height: 960 })
  const valuationResponsePromise = page.waitForResponse(response => response.url().includes('/api/reports/inventory-valuation?'))
  await page.goto('/reports/inventory-valuation')
  const valuationResponse = await valuationResponsePromise
  expect(valuationResponse.ok(), await valuationResponse.text()).toBeTruthy()
  const valuation = await valuationResponse.json() as { asOfBusinessDate: string; items: { productId: string; remainingQuantityNumerator: string; remainingQuantityDenominator: string; remainingValueText: string | null; sellable: boolean | null; nonSellableReason: string | null }[]; totalCount: number; knownValueText: string }
  const valuedLayer = valuation.items.find(item => item.productId === fixture.productId)
  expect(valuedLayer).toBeDefined()
  expect(valuedLayer?.remainingQuantityNumerator).toBe('99')
  expect(valuedLayer?.remainingQuantityDenominator).toBe('8')
  expect(valuedLayer?.remainingValueText).toBe('89.5000')
  expect(valuedLayer?.sellable).toBeTruthy()
  expect(valuedLayer?.nonSellableReason).toBeNull()
  await expect(page.getByRole('heading', { name: 'تقييم المخزون الحالي' })).toBeVisible()
  await expect(page.getByText('89.5000 ج.م', { exact: true }).first()).toBeVisible()
  await expect(page.getByText('قابل للبيع', { exact: true }).first()).toBeVisible()
  await page.screenshot({ path: path.join(evidenceDir, 'inventory-valuation-1440.png'), fullPage: true })
  await page.setViewportSize({ width: 390, height: 844 })
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy()
  await expect(page.getByText(fixture.productName).last()).toBeVisible()
  await page.screenshot({ path: path.join(evidenceDir, 'inventory-valuation-390.png'), fullPage: true })
  await page.setViewportSize({ width: 1440, height: 960 })
  await page.getByRole('button', { name: /طباعة وتصدير/ }).click()
  const valuationCsv = page.waitForEvent('download')
  await page.getByRole('menuitem', { name: 'تصدير CSV' }).click()
  expect((await valuationCsv).suggestedFilename()).toMatch(/^pharmacore-inventory-valuation-\d{14}\.csv$/)
  await page.getByRole('button', { name: /طباعة وتصدير/ }).click()
  const valuationXlsx = page.waitForEvent('download')
  await page.getByRole('menuitem', { name: 'تصدير Excel' }).click()
  expect((await valuationXlsx).suggestedFilename()).toMatch(/^pharmacore-inventory-valuation-\d{14}\.xlsx$/)
  await page.evaluate(() => { window.print = () => undefined })
  await page.getByRole('button', { name: /طباعة وتصدير/ }).click()
  await page.getByRole('menuitem', { name: 'طباعة التقرير كاملًا' }).click()
  await expect(page.locator('[aria-label="نسخة الطباعة: تقييم المخزون الحالي"]')).toBeAttached()
  await page.emulateMedia({ media: 'print' })
  await page.pdf({ path: path.join(evidenceDir, 'inventory-valuation.pdf'), format: 'A4', printBackground: true, preferCSSPageSize: true })
  await page.emulateMedia({ media: 'screen' })

  const historicalValuationResponsePromise = page.waitForResponse(response => response.url().includes('/api/reports/inventory-valuation?') && response.url().includes('asOfBusinessDate='))
  await page.getByLabel('تقييم حتى تاريخ').fill('2025-01-15')
  const historicalValuationResponse = await historicalValuationResponsePromise
  expect(historicalValuationResponse.ok(), await historicalValuationResponse.text()).toBeTruthy()
  const historicalValuation = await historicalValuationResponse.json() as { isHistorical: boolean; historicalValuationAvailable: boolean; totalCount: number; historicalValuationStatus: string }
  expect(historicalValuation.isHistorical).toBeTruthy()
  expect(historicalValuation.historicalValuationAvailable).toBeFalsy()
  expect(historicalValuation.totalCount).toBe(0)
  expect(historicalValuation.historicalValuationStatus).toContain('غير متاح')
  await expect(page.getByText(historicalValuation.historicalValuationStatus).first()).toBeVisible()
  await expect(page.getByRole('region', { name: 'ملخص التقييم الحالي' })).toHaveCount(0)
  await expect(page.getByText('0 ج.م', { exact: true })).toHaveCount(0)
  await page.screenshot({ path: path.join(evidenceDir, 'inventory-valuation-historical-unavailable-1440.png'), fullPage: true })
  await page.setViewportSize({ width: 390, height: 844 })
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy()
  await page.screenshot({ path: path.join(evidenceDir, 'inventory-valuation-historical-unavailable-390.png'), fullPage: true })
  await page.setViewportSize({ width: 1440, height: 960 })

  const saleResponse = await page.evaluate(async (fixture) => {
    const response = await fetch('/api/sales/checkout', { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ storeLocationId: fixture.storeId, idempotencyKey: `r1c-cogs-e2e-${crypto.randomUUID()}`, lines: [{ productId: fixture.productId, unitDefinitionId: fixture.unitId, stockIdentityId: fixture.stockIdentityId, priceId: fixture.priceId, quantityText: '1' }], allocations: [] }) })
    if (!response.ok) throw new Error(`fixture sale failed: ${response.status} ${await response.text()}`)
    return response.json()
  }, fixture)
  expect(saleResponse).toBeTruthy()

  await page.goto('/reports/cost-of-sales')
  await expect(page.getByRole('heading', { name: 'تكلفة البضاعة المباعة' })).toBeVisible()
  const businessDate = await page.evaluate(async () => {
    const response = await fetch('/api/platform/business-time', { credentials: 'include' })
    if (!response.ok) throw new Error(`business calendar failed: ${response.status}`)
    return (await response.json() as { businessDate: string }).businessDate
  })
  const scope = `from=${businessDate}&to=${businessDate}&storeId=${fixture.storeId}`
  const apiJson = async <T>(url: string): Promise<T> => {
    const response = await page.context().request.get(`${new URL(page.url()).origin}${url}`)
    if (!response.ok()) throw new Error(`${url} returned ${response.status()}: ${await response.text()}`)
    return response.json() as Promise<T>
  }
  type CostGroup = { key: string; label: string; knownCogsText: string; returnedCogsText: string; knownNetCogsText: string; returnedCommercialValueText: string; netCommercialSalesText: string; grossProfitText: string | null; grossMarginPercentText: string | null; profitabilityComplete: boolean }
  const invoiceGroupsBeforeReturn = await apiJson<{ items: CostGroup[] }>(`/api/reports/cost-of-sales/groups?${scope}&dimension=Invoice&page=1&pageSize=100`)
  const saleInvoice = invoiceGroupsBeforeReturn.items.find(item => item.key === saleResponse.id)
  expect(saleInvoice).toMatchObject({ knownCogsText: '7.2323', returnedCogsText: '0', knownNetCogsText: '7.2323' })
  const saleDetailsBeforeReturn = await apiJson<{ items: { knownCogsText: string | null; returnedCogsText: string }[]; totalCount: number }>(`/api/reports/cost-of-sales/groups/details?${scope}&dimension=Invoice&groupKey=${saleResponse.id}&page=1&pageSize=25`)
  expect(saleDetailsBeforeReturn.totalCount).toBe(1)
  expect(saleDetailsBeforeReturn.items[0]).toMatchObject({ knownCogsText: '7.2323', returnedCogsText: '0' })

  const returnResult = await page.evaluate(async ({ saleId, saleLineId }) => {
    const response = await fetch('/api/sales/returns', { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ originalSaleId: saleId, idempotencyKey: `r1c-cogs-return-e2e-${crypto.randomUUID()}`, reason: 'إرجاع كامل للتحقق من عكس التكلفة', lines: [{ originalSaleLineId: saleLineId, quantityText: '1', disposition: 'Available', noRefund: true }] }) })
    if (!response.ok) throw new Error(`fixture return failed: ${response.status} ${await response.text()}`)
    return response.json()
  }, { saleId: saleResponse.id as string, saleLineId: saleResponse.lines[0].id as string })
  expect(returnResult).toBeTruthy()
  await page.reload()
  const invoiceGroups = await apiJson<{ items: CostGroup[] }>(`/api/reports/cost-of-sales/groups?${scope}&dimension=Invoice&page=1&pageSize=100`)
  const returnedInvoice = invoiceGroups.items.find(item => item.key === saleResponse.id)
  expect(returnedInvoice).toMatchObject({ knownCogsText: '7.2323', returnedCogsText: '7.2323', knownNetCogsText: '0', returnedCommercialValueText: '12', netCommercialSalesText: '0', grossProfitText: '0', grossMarginPercentText: null, profitabilityComplete: true })
  const invoiceDetails = await apiJson<{ items: { knownCogsText: string | null; returnedCogsText: string }[]; totalCount: number }>(`/api/reports/cost-of-sales/groups/details?${scope}&dimension=Invoice&groupKey=${saleResponse.id}&page=1&pageSize=25`)
  expect(invoiceDetails.totalCount).toBe(1)
  expect(invoiceDetails.items[0]).toMatchObject({ knownCogsText: '7.2323', returnedCogsText: '7.2323' })
  await page.getByPlaceholder('ابحث في نتائج التقرير').fill(fixture.productName)
  await page.getByRole('combobox', { name: 'التجميع' }).click()
  const productGroupsPromise = page.waitForResponse(response => response.url().includes('/api/reports/cost-of-sales/groups?') && response.url().includes('dimension=Product'))
  await page.getByRole('option', { name: 'حسب الصنف' }).click()
  const productGroupsResponse = await productGroupsPromise
  expect(productGroupsResponse.ok(), await productGroupsResponse.text()).toBeTruthy()
  const productGroups = await productGroupsResponse.json() as { items: { key: string; label: string; knownCogsText: string; returnedCogsText: string }[]; totalGroupCount: number }
  expect(productGroups.items).toContainEqual(expect.objectContaining({ key: fixture.productId, label: fixture.productName, knownCogsText: '7.2323', returnedCogsText: '7.2323' }))
  const profitabilityResponsePromise = page.waitForResponse(response => response.url().includes('/api/reports/cost-of-sales/groups?') && response.url().includes('dimension=Product'))
  await page.goto('/reports/profitability')
  const profitabilityResponse = await profitabilityResponsePromise
  expect(profitabilityResponse.ok(), await profitabilityResponse.text()).toBeTruthy()
  await expect(page.getByRole('heading', { name: 'الربحية الإجمالية' })).toBeVisible()
  await expect(page.getByPlaceholder('ابحث في نتائج التقرير')).toBeVisible()
  await page.getByPlaceholder('ابحث في نتائج التقرير').fill(fixture.productName)
  await expect(page.getByText('مساهمة الربح الإجمالية').locator('..')).toBeVisible()
  await page.screenshot({ path: path.join(evidenceDir, 'gross-profitability-1440.png'), fullPage: true })
  await page.setViewportSize({ width: 390, height: 844 })
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy()
  await expect(page.locator('article').filter({ hasText: 'مساهمة الربح' }).first()).toBeVisible()
  await page.screenshot({ path: path.join(evidenceDir, 'gross-profitability-390.png'), fullPage: true })
  await page.setViewportSize({ width: 1440, height: 960 })
  await page.getByRole('button', { name: /طباعة وتصدير/ }).click()
  const profitabilityCsv = page.waitForEvent('download')
  await page.getByRole('menuitem', { name: 'تصدير CSV' }).click()
  expect((await profitabilityCsv).suggestedFilename()).toMatch(/^pharmacore-sales-cogs_grouped-\d{14}\.csv$/)
  await page.getByRole('button', { name: /طباعة وتصدير/ }).click()
  const profitabilityXlsx = page.waitForEvent('download')
  await page.getByRole('menuitem', { name: 'تصدير Excel' }).click()
  expect((await profitabilityXlsx).suggestedFilename()).toMatch(/^pharmacore-sales-cogs_grouped-\d{14}\.xlsx$/)
  await page.evaluate(() => { window.print = () => undefined })
  await page.getByRole('button', { name: /طباعة وتصدير/ }).click()
  await page.getByRole('menuitem', { name: 'طباعة التقرير كاملًا' }).click()
  await expect(page.locator('[aria-label="نسخة الطباعة: الربحية الإجمالية"]')).toBeAttached()
  await page.emulateMedia({ media: 'print' })
  await page.pdf({ path: path.join(evidenceDir, 'gross-profitability.pdf'), format: 'A4', printBackground: true, preferCSSPageSize: true })
  await page.emulateMedia({ media: 'screen' })
  await page.goto('/reports/cost-of-sales')
  await expect(page.getByRole('heading', { name: 'تكلفة البضاعة المباعة' })).toBeVisible()
  await expect(page.getByText(/التغطية مكتملة|لا يمثل إجمالي تكلفة السطور غير المحسومة/).first()).toBeVisible()
  await page.getByPlaceholder('ابحث في نتائج التقرير').fill(fixture.productName)
  await page.getByRole('combobox', { name: 'التجميع' }).click()
  await page.getByRole('option', { name: 'حسب الصنف' }).click()
  await expect(page.getByRole('heading', { name: 'تكلفة البيع حسب الصنف' })).toBeVisible()
  await page.screenshot({ path: path.join(evidenceDir, 'cost-of-sales-1440.png'), fullPage: true })
  await page.setViewportSize({ width: 390, height: 844 })
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBeTruthy()
  await expect(page.getByText('تكلفة البيع المعروفة').first()).toBeVisible()
  await expect(page.locator('article').filter({ hasText: 'صافي التكلفة المعروف' }).getByText('عكس تكلفة المرتجع').first()).toBeVisible()
  const productDetailsPromise = page.waitForResponse(response => response.url().includes('/api/reports/cost-of-sales/groups/details?') && response.url().includes('dimension=Product'))
  await page.getByRole('button', { name: 'تفاصيل السطور' }).first().click()
  const productDetailsResponse = await productDetailsPromise
  expect(productDetailsResponse.ok(), await productDetailsResponse.text()).toBeTruthy()
  await expect(page.getByRole('region', { name: `تفاصيل ${fixture.productName}` }).getByText('عكس المرتجع')).toBeVisible()
  await page.evaluate(() => window.scrollTo(0, 0))
  await page.screenshot({ path: path.join(evidenceDir, 'cost-of-sales-390.png'), fullPage: true })
  await page.setViewportSize({ width: 1440, height: 960 })
  await page.getByRole('button', { name: /طباعة وتصدير/ }).click()
  const cogsCsv = page.waitForEvent('download')
  await page.getByRole('menuitem', { name: 'تصدير CSV' }).click()
  expect((await cogsCsv).suggestedFilename()).toMatch(/^pharmacore-sales-cogs_grouped-\d{14}\.csv$/)
  await page.getByRole('button', { name: /طباعة وتصدير/ }).click()
  const cogsXlsx = page.waitForEvent('download')
  await page.getByRole('menuitem', { name: 'تصدير Excel' }).click()
  expect((await cogsXlsx).suggestedFilename()).toMatch(/^pharmacore-sales-cogs_grouped-\d{14}\.xlsx$/)
  await page.evaluate(() => { window.print = () => undefined })
  await page.getByRole('button', { name: /طباعة وتصدير/ }).click()
  await page.getByRole('menuitem', { name: 'طباعة التقرير كاملًا' }).click()
  await expect(page.locator('[aria-label="نسخة الطباعة: تكلفة البضاعة المباعة"]')).toBeAttached()
  await page.emulateMedia({ media: 'print' })
  await page.pdf({ path: path.join(evidenceDir, 'cost-of-sales.pdf'), format: 'A4', printBackground: true, preferCSSPageSize: true })
  await page.emulateMedia({ media: 'screen' })

  await page.goto('/reports/dashboard')
  await expect(page.getByRole('link', { name: 'تحليل مساهمة الربح' })).toBeVisible()

  await page.goto(`/inventory/adjustments?productId=${fixture.productId}&stockIdentityId=${fixture.stockIdentityId}`)
  await expect(page.getByRole('heading', { name: /تعديل رصيد صنف/ })).toBeVisible()
  await page.getByPlaceholder(/مثال: 1 أو 2/).fill('1')
  await page.getByRole('button', { name: 'تأكيد خصم الكمية' }).click()
  await expect(page.getByText(/تم تسجيل التسوية/)).toBeVisible()
  const loss = await page.evaluate(async (stockIdentityId) => {
    const response = await fetch(`/api/inventory/movements?stockIdentityId=${stockIdentityId}&page=1&pageSize=10`, { credentials: 'include' })
    const body = await response.json() as { items: { lossReason?: string | null; exactQuantityNumerator?: string | null }[] }
    return body.items.find(item => item.lossReason !== null && item.lossReason !== undefined) ?? null
  }, fixture.stockIdentityId)
  expect(loss?.lossReason).toBe('ShortageWriteOff')
  expect(loss?.exactQuantityNumerator).toBe('-1')

})
