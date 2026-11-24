import { expect, test, type Page } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { createCashierAsOwner, loginCashier } from './cashier-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

interface SeededSaleFixture {
  storeId: string
  productId: string
  unitId: string
  stockId: string
  priceId: string
  barcode: string
  productName: string
}

interface ApiResult<T = unknown> {
  status: number
  body: T | null
  text: string
}

async function api<T = unknown>(page: Page, path: string, init?: RequestInit): Promise<ApiResult<T>> {
  return page.evaluate(async ({ path, init }) => {
    const response = await fetch(path, { ...init, credentials: 'include' })
    const text = await response.text()
    let body: unknown = null
    try {
      body = text ? JSON.parse(text) : null
    } catch {
      body = null
    }
    return { status: response.status, body, text }
  }, { path, init }) as Promise<ApiResult<T>>
}

async function post<T>(page: Page, path: string, body: unknown): Promise<T> {
  const result = await api<T>(page, path, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(body),
  })
  if (result.status < 200 || result.status >= 300) {
    throw new Error(`${path} returned ${result.status}: ${result.text}`)
  }
  return result.body as T
}

async function seedSaleFixture(page: Page, suffix: string, openingQuantity = '2'): Promise<SeededSaleFixture> {
  const context = await api<{ storeLocationId?: string }> (page, '/api/sales/pos/context')
  let storeId = context.body?.storeLocationId
  if (!storeId) {
    const store = await post<{ id: string; concurrencyToken: number }>(page, '/api/inventory/stores', {
      code: `GAP_STORE_${suffix}`,
      nameAr: `صيدلية قبول فجوات ${suffix}`,
    })
    await post(page, `/api/inventory/stores/${store.id}/activate`, {
      concurrencyToken: store.concurrencyToken,
      reason: 'تجهيز مخزن الصيدلية الأساسي لقبول فجوات البيع',
    })
    storeId = store.id
  }
  if (!storeId) throw new Error('The primary pharmacy store is required for the POS gap fixture.')

  const barcode = `GAP_${suffix}`
  const productName = `صنف قبول فجوات ${suffix}`
  const unit = await post<{ id: string }>(page, '/api/products/units', {
    nameAr: `علبة فجوات ${suffix}`,
    nameEn: `Gap Box ${suffix}`,
    code: `GAP_BOX_${suffix}`,
  })
  const product = await post<{ id: string }>(page, '/api/products', {
    nameAr: productName,
    identifiers: [{ kind: 'ProductCode', rawValue: barcode }],
  })
  const packaging = await post<{ id: string; concurrencyToken: number }>(page, `/api/products/${product.id}/packaging`, {
    levels: [{ levelOrder: 1, unitDefinitionId: unit.id, unitsPerReferenceUnit: '1', sellable: true, purchasable: true }],
  })
  await post(page, `/api/products/${product.id}/packaging/${packaging.id}/approve`, {
    concurrencyToken: packaging.concurrencyToken,
    reason: 'اعتماد عبوة قبول فجوات التشغيل',
  })
  const price = await post<{ id: string }>(page, `/api/products/${product.id}/prices`, {
    unitDefinitionId: unit.id,
    priceText: '10',
    currency: 'EGP',
  })
  const stock = await post<{ id: string }>(page, '/api/inventory/stock-identities', {
    catalogProductId: product.id,
    storeLocationId: storeId,
    unitDefinitionId: unit.id,
    provenance: 'MODERN',
    batchIdentityStatus: 'Absent',
  })
  const opening = await post<{ id: string; concurrencyToken: number }>(page, '/api/inventory/opening-balances', {
    stockIdentityId: stock.id,
    unitDefinitionId: unit.id,
    sourceType: 'ManualModern',
    rawQuantityText: openingQuantity,
    mappingVersion: 'sales-pos-gap-e2e',
    idempotencyKey: `gap-opening-${suffix}`,
    reason: 'تجهيز قبول فجوات شاشة البيع',
  })
  const approved = await post<{ concurrencyToken: number }>(page, `/api/inventory/opening-balances/${opening.id}/approve`, {
    concurrencyToken: opening.concurrencyToken,
    reason: 'اعتماد رصيد قبول فجوات شاشة البيع',
  })
  await post(page, `/api/inventory/opening-balances/${opening.id}/activate`, {
    concurrencyToken: approved.concurrencyToken,
    reason: 'تفعيل رصيد قبول فجوات شاشة البيع',
  })
  await post(page, '/api/cash-financial/accounts', {
    storeLocationId: storeId,
    type: 'CashDrawer',
    name: `درج قبول فجوات ${suffix}`,
    isDefault: true,
  })
  return { storeId, productId: product.id, unitId: unit.id, stockId: stock.id, priceId: price.id, barcode, productName }
}

function checkoutPayload(fixture: SeededSaleFixture, idempotencyKey: string, quantityText = '1') {
  return {
    storeLocationId: fixture.storeId,
    idempotencyKey,
    lines: [{ productId: fixture.productId, unitDefinitionId: fixture.unitId, stockIdentityId: fixture.stockId, priceId: fixture.priceId, quantityText }],
    allocations: [],
  }
}

test.describe.serial('Real Chromium Sales/POS remaining acceptance gates', () => {
  test.beforeAll(async ({ request }) => {
    await assertDisposableDatabasePreflight(request)
  })

  test('recovers a committed checkout after the browser loses the HTTP response', async ({ page }, testInfo) => {
    await loginOwner(page)
    const fixture = await seedSaleFixture(page, `recovery_${Date.now()}`)
    await page.goto('/sales')
    const scanner = page.getByLabel('بحث سريع بالباركود — كمبوكس الأصناف')
    await expect(scanner).toBeVisible({ timeout: 20_000 })

    let committedSale: { id: string; recoveryKey: string } | undefined
    await page.route('**/api/sales/checkout', async (route) => {
      const response = await route.fetch()
      expect(response.status()).toBe(200)
      const body = await response.json() as { id: string; recoveryKey: string }
      committedSale = { id: body.id, recoveryKey: body.recoveryKey }
      await route.abort('failed')
    })

    await scanner.fill(fixture.barcode)
    await scanner.press('Enter')
    await expect(page.getByText(fixture.productName)).toBeVisible({ timeout: 15_000 })
    await page.keyboard.press('F9')
    await expect(page.getByText('حالة عملية البيع غير مؤكدة')).toBeVisible({ timeout: 20_000 })
    await expect.poll(() => committedSale?.id ?? '').not.toBe('')
    expect(await page.evaluate(() => sessionStorage.getItem('pharmacore_pos_checkout_in_flight'))).not.toBeNull()
    await page.screenshot({ path: testInfo.outputPath('sales-recovery-uncertain.png'), fullPage: true })

    await page.unroute('**/api/sales/checkout')
    await page.reload()
    await expect(page.getByRole('heading', { name: /تم اعتماد البيع — فاتورة رقم/ })).toBeVisible({ timeout: 20_000 })
    await expect(page.getByText('تم تسجيل واعتماد الفاتورة بنجاح في قاعدة البيانات')).toBeVisible()
    expect(await page.evaluate(() => sessionStorage.getItem('pharmacore_pos_checkout_in_flight'))).toBeNull()

    const recovery = await api<{ status: string; sale?: { id: string; financialMovementIds: string[]; lines: { inventoryMovementId: string | null }[] } }>(
      page,
      `/api/sales/pos/recovery?idempotencyKey=${encodeURIComponent(committedSale!.recoveryKey)}&storeLocationId=${fixture.storeId}`,
    )
    expect(recovery.status).toBe(200)
    expect(recovery.body?.status).toBe('POSTED')
    expect(recovery.body?.sale?.id).toBe(committedSale!.id)
    expect(recovery.body?.sale?.financialMovementIds).toHaveLength(1)
    expect(recovery.body?.sale?.lines[0]?.inventoryMovementId).toBeTruthy()

    const stock = await api<{ positions?: { exactQuantityNumerator?: string | null; exactQuantityDenominator?: string | null }[] }>(page, `/api/inventory/stock/${fixture.productId}`)
    expect(stock.status).toBe(200)
    expect(stock.body?.positions?.[0]?.exactQuantityNumerator).toBe('1')
    expect(stock.body?.positions?.[0]?.exactQuantityDenominator).toBe('1')
  })

  test('serializes two real cashier browsers competing for the last sellable unit', async ({ page, browser }) => {
    await loginOwner(page)
    const fixture = await seedSaleFixture(page, `last_${Date.now()}`, '1')
    const cashierA = await createCashierAsOwner(page, `gap_a_${Date.now()}`)
    const cashierB = await createCashierAsOwner(page, `gap_b_${Date.now()}`)
    const contextA = await browser.newContext()
    const contextB = await browser.newContext()
    const pageA = await contextA.newPage()
    const pageB = await contextB.newPage()
    try {
      await loginCashier(pageA, cashierA)
      await loginCashier(pageB, cashierB)
      await Promise.all([pageA.goto('/sales'), pageB.goto('/sales')])
      const [first, second] = await Promise.all([
        pageA.evaluate(async (payload) => {
          const response = await fetch('/api/sales/checkout', { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload) })
          return { status: response.status, body: await response.text() }
        }, checkoutPayload(fixture, `last-a-${Date.now()}`)),
        pageB.evaluate(async (payload) => {
          const response = await fetch('/api/sales/checkout', { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(payload) })
          return { status: response.status, body: await response.text() }
        }, checkoutPayload(fixture, `last-b-${Date.now()}`)),
      ])

      const results = [first, second]
      expect(results.filter((result) => result.status === 200)).toHaveLength(1)
      expect(results.filter((result) => result.status === 409 || result.status === 422)).toHaveLength(1)
      const winner = results.find((result) => result.status === 200)
      expect(winner?.body).toContain('financialMovementIds')

      const stock = await api<{ positions?: { exactQuantityNumerator?: string | null; exactQuantityDenominator?: string | null }[] }>(page, `/api/inventory/stock/${fixture.productId}`)
      expect(stock.status).toBe(200)
      expect(stock.body?.positions?.[0]?.exactQuantityNumerator).toBe('0')
      expect(stock.body?.positions?.[0]?.exactQuantityDenominator).toBe('1')
    } finally {
      await contextA.close()
      await contextB.close()
    }
  })

  test('keeps the posted sale intact when print-attempt recording fails', async ({ page }) => {
    await loginOwner(page)
    const fixture = await seedSaleFixture(page, `print_${Date.now()}`)
    const sale = await post<{ id: string; lines: { inventoryMovementId: string | null }[] }>(page, '/api/sales/checkout', checkoutPayload(fixture, `print-sale-${Date.now()}`))
    await page.goto(`/sales/invoices/${sale.id}`)
    await expect(page.getByRole('heading', { name: /فاتورة بيع/ })).toBeVisible({ timeout: 15_000 })
    await page.route(`**/api/sales/${sale.id}/print-attempts`, async (route) => {
      await route.abort('failed')
    })
    await page.getByRole('button', { name: 'طباعة الإيصال' }).click()
    await expect(page.getByText('تم فتح الطباعة لكن تعذر تسجيل المحاولة.')).toBeVisible({ timeout: 10_000 })
    const detail = await api<{ sale: { id: string; lines: { inventoryMovementId: string | null }[] } }>(page, `/api/sales/${sale.id}`)
    expect(detail.status).toBe(200)
    expect(detail.body?.sale.id).toBe(sale.id)
    expect(detail.body?.sale.lines[0]?.inventoryMovementId).toBe(sale.lines[0]?.inventoryMovementId)
  })

  test('collects two customer receivables from the real Customers screen with explicit allocations', async ({ page }) => {
    await loginOwner(page)
    const suffix = `collection_${Date.now()}`
    const fixture = await seedSaleFixture(page, suffix, '3')
    const customer = await post<{ id: string; nameAr: string; code: string }>(page, '/api/customers', {
      code: `C_${suffix}`,
      nameAr: `عميل تحصيل قبول ${suffix}`,
      creditEligible: true,
      creditLimitText: '100',
    })
    const firstSale = await post<{ receivableId: string }>(page, '/api/sales/checkout', {
      ...checkoutPayload(fixture, `collection-sale-a-${suffix}`),
      customerId: customer.id,
      allocations: [{ method: 'Credit', amountText: '10' }],
    })
    const secondSale = await post<{ receivableId: string }>(page, '/api/sales/checkout', {
      ...checkoutPayload(fixture, `collection-sale-b-${suffix}`),
      customerId: customer.id,
      allocations: [{ method: 'Credit', amountText: '10' }],
    })
    expect(firstSale.receivableId).toBeTruthy()
    expect(secondSale.receivableId).toBeTruthy()

    await page.goto('/customers')
    const customerSearch = page.getByPlaceholder('ابحث باسم العميل أو الكود أو رقم الهاتف...')
    await customerSearch.fill(customer.code)
    const customerRow = page.locator('tr').filter({ hasText: customer.nameAr })
    await expect(customerRow).toBeVisible({ timeout: 15_000 })
    await customerRow.getByRole('button', { name: 'الحساب الآجل' }).click()
    await expect(page.getByRole('heading', { name: /حساب وفواتير العميل/ })).toBeVisible({ timeout: 15_000 })

    const allocations = page.locator('input[placeholder="0.00"]')
    await expect(allocations).toHaveCount(2)
    await allocations.nth(0).fill('10')
    await allocations.nth(1).fill('10')
    await page.getByRole('button', { name: 'تأكيد تحصيل 20 ج.م' }).click()
    await expect(page.getByText('تم تسجيل التحصيل بنجاح بمبلغ 20 ج.م')).toBeVisible({ timeout: 15_000 })

    const receivables = await api<{ items: { id: string; outstandingAmountText: string; allocations: unknown[] }[] }>(page, `/api/cash-financial/customers/${customer.id}/receivables?page=1&pageSize=25`)
    expect(receivables.status).toBe(200)
    expect(receivables.body?.items.filter((item) => [firstSale.receivableId, secondSale.receivableId].includes(item.id)).every((item) => item.outstandingAmountText === '0')).toBeTruthy()
    expect(receivables.body?.items.filter((item) => [firstSale.receivableId, secondSale.receivableId].includes(item.id)).reduce((total, item) => total + item.allocations.length, 0)).toBe(2)
  })
})
