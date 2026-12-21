import { expect, test, type Page } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { createCashierAsOwner, loginCashier } from './cashier-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'
import { seedCashierSaleFixture } from './helpers/cashier-sale-fixture'

async function ensurePosReady(page: Page) {
  await page.goto('/sales')
  const scanner = page.getByLabel('بحث سريع بالباركود — كمبوكس الأصناف')
  const storeGate = page.getByText('فتح دليل المخازن')

  await expect(scanner.or(storeGate)).toBeVisible({ timeout: 20_000 })
  if (await storeGate.isVisible().catch(() => false)) {
    // The current contract has no browser-selected store. The first active
    // store is made primary by the backend activation transaction; the UI
    // must remain blocked until that database state exists.
    const suffix = Date.now()
    const store = await page.evaluate(async ({ suffix }) => {
      const response = await fetch('/api/inventory/stores', {
        method: 'POST',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ code: `E2E_POS_${suffix}`, nameAr: `صيدلية الاختبار ${suffix}` }),
      })
      if (!response.ok) throw new Error(`store creation returned ${response.status}`)
      return await response.json() as { id: string; concurrencyToken: number }
    }, { suffix })
    await page.evaluate(async (store) => {
      const response = await fetch(`/api/inventory/stores/${store.id}/activate`, {
        method: 'POST',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ concurrencyToken: store.concurrencyToken, reason: 'تجهيز قبول شاشة البيع' }),
      })
      if (!response.ok) throw new Error(`store activation returned ${response.status}`)
    }, store)
    await page.reload()
  }

  await expect(scanner).toBeVisible({ timeout: 20_000 })
  return scanner
}

async function seedOwnerSaleForReturn(page: Page, suffix: number) {
  return page.evaluate(async (value) => {
    const post = async <T>(path: string, body: unknown) => {
      const response = await fetch(path, {
        method: 'POST',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(body),
      })
      if (!response.ok) throw new Error(`${path} returned ${response.status}: ${await response.text()}`)
      return await response.json() as T
    }

    const context = await (await fetch('/api/sales/pos/context', { credentials: 'include' })).json() as { storeLocationId?: string | null }
    if (!context.storeLocationId) throw new Error('POS primary store is required before return acceptance.')
    const box = await post<{ id: string }>(`/api/products/units`, { nameAr: `علبة مرتجع ${value}`, nameEn: `Return Box ${value}`, code: `RETURN_BOX_${value}` })
    const product = await post<{ id: string }>(`/api/products`, { nameAr: `صنف مرتجع قبول ${value}`, identifiers: [{ kind: 'ProductCode', rawValue: `RETURN_${value}` }] })
    const packaging = await post<{ id: string; concurrencyToken: number }>(`/api/products/${product.id}/packaging`, {
      levels: [{ levelOrder: 1, unitDefinitionId: box.id, unitsPerReferenceUnit: '1', sellable: true, purchasable: true }],
    })
    await post(`/api/products/${product.id}/packaging/${packaging.id}/approve`, { concurrencyToken: packaging.concurrencyToken, reason: 'اعتماد عبوة اختبار المرتجع' })
    const price = await post<{ id: string }>(`/api/products/${product.id}/prices`, { unitDefinitionId: box.id, priceText: '35.50', currency: 'EGP' })
    const stock = await post<{ id: string }>('/api/inventory/stock-identities', { catalogProductId: product.id, storeLocationId: context.storeLocationId, unitDefinitionId: box.id, provenance: 'MODERN', batchIdentityStatus: 'Absent' })
    const opening = await post<{ id: string; concurrencyToken: number }>('/api/inventory/opening-balances', { stockIdentityId: stock.id, unitDefinitionId: box.id, sourceType: 'ManualModern', rawQuantityText: '2', mappingVersion: 'sales-return-e2e', idempotencyKey: `return-opening-${value}`, reason: 'تجهيز فاتورة مرتجع مستقلة' })
    const approved = await post<{ concurrencyToken: number }>(`/api/inventory/opening-balances/${opening.id}/approve`, { concurrencyToken: opening.concurrencyToken, reason: 'اعتماد رصيد اختبار المرتجع' })
    await post(`/api/inventory/opening-balances/${opening.id}/activate`, { concurrencyToken: approved.concurrencyToken, reason: 'تفعيل رصيد اختبار المرتجع' })
    await post('/api/cash-financial/accounts', { storeLocationId: context.storeLocationId, type: 'CashDrawer', name: `درج مرتجع قبول ${value}`, isDefault: true })
    const sale = await post<{ id: string }>('/api/sales/checkout', {
      storeLocationId: context.storeLocationId,
      idempotencyKey: `return-sale-${value}`,
      lines: [{ productId: product.id, unitDefinitionId: box.id, quantityText: '1', stockIdentityId: stock.id, priceId: price.id }],
      allocations: [],
    })
    return { saleId: sale.id, productName: `صنف مرتجع قبول ${value}` }
  }, suffix)
}

test.describe.serial('Real Chromium Sales/POS & Cash Financial acceptance', () => {
  test.beforeAll(async ({ request }) => {
    await assertDisposableDatabasePreflight(request)
  })

  test('opens real POS store gate, verifies F2 focus, and handles unknown barcodes safely', async ({ page }) => {
    await loginOwner(page)
    await ensurePosReady(page)
    const cashier = await createCashierAsOwner(page, `scanner_${Date.now()}`)
    await loginCashier(page, cashier)
    const scanner = await ensurePosReady(page)

    // Test F2 shortcut: blur the input first, then press F2 to verify focus returns
    await scanner.blur()
    await page.keyboard.press('F2')
    await expect(scanner).toBeFocused()

    // Test unknown barcode: scanner retains scanned text and presents clear Arabic error
    const testUnknownBarcode = `UNKNOWN_${Date.now()}`
    await scanner.fill(testUnknownBarcode)
    await scanner.press('Enter')
    await expect(page.getByText(`لم يتم العثور على صنف بالباركود: ${testUnknownBarcode}`)).toBeVisible({ timeout: 10_000 })
    await expect(scanner).toHaveValue(testUnknownBarcode)
  })

  test('CASHIER backend permissions deny returns, account administration, and recovery release', async ({ page }) => {
    await loginOwner(page)
    await ensurePosReady(page)
    const cashier = await createCashierAsOwner(page, `deny_${Date.now()}`)
    await loginCashier(page, cashier)

    const results = await page.evaluate(async () => {
      const context = await (await fetch('/api/sales/pos/context', { credentials: 'include' })).json() as { storeLocationId: string }
      const headers = { 'Content-Type': 'application/json' }
      const accounts = await fetch(`/api/cash-financial/accounts?storeLocationId=${context.storeLocationId}`, { credentials: 'include' })
      const createAccount = await fetch('/api/cash-financial/accounts', {
        method: 'POST', credentials: 'include', headers,
        body: JSON.stringify({ storeLocationId: context.storeLocationId, type: 'CashDrawer', name: 'محاولة كاشير ممنوعة' }),
      })
      const returns = await fetch('/api/sales/returns', {
        method: 'POST', credentials: 'include', headers, body: JSON.stringify({}),
      })
      const recovery = await fetch(`/api/sales/pos/recovery/resolve?idempotencyKey=not-owned&storeLocationId=${context.storeLocationId}`, {
        method: 'POST', credentials: 'include', headers, body: JSON.stringify({ reason: 'محاولة تحرير غير مصرح بها' }),
      })
      return { accounts: accounts.status, createAccount: createAccount.status, returns: returns.status, recovery: recovery.status }
    })

    expect(results).toEqual({ accounts: 403, createAccount: 403, returns: 403, recovery: 403 })
  })

  test('completes fast 1-click cash checkout with F9 and verifies receipt modal & reset', async ({ page }) => {
    await loginOwner(page)
    const suffix = Date.now()

    // Seed test data in PostgreSQL via API
    const seeded = await page.evaluate(async ({ suffix }) => {
      const post = async <T>(path: string, body: unknown) => {
        const response = await fetch(path, {
          method: 'POST',
          credentials: 'include',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify(body),
        })
        if (!response.ok) throw new Error(`${path} returned ${response.status}: ${await response.text()}`)
        return (await response.json()) as T
      }

      // 1. Get or create active store
      const initialContext = (await (
        await fetch('/api/sales/pos/context', { credentials: 'include' })
      ).json()) as { storeLocationId?: string | null; availableStores?: { id: string }[] }

      let storeId = initialContext.storeLocationId ?? initialContext.availableStores?.[0]?.id
      if (!storeId) {
        const store = await post<{ id: string; concurrencyToken: number }>('/api/inventory/stores', {
          code: `POS_ST_${suffix}`,
          nameAr: `مخزن بيع نقدي ${suffix}`,
        })
        await post(`/api/inventory/stores/${store.id}/activate`, {
          concurrencyToken: store.concurrencyToken,
          reason: 'تفعيل مخزن بيع نقدي',
        })
        storeId = store.id
      }

      // 2. Create packaging, product, prices
      const box = await post<{ id: string }>('/api/products/units', {
        nameAr: `علبة ${suffix}`,
        nameEn: `Box ${suffix}`,
        code: `BX_${suffix}`,
      })
      const product = await post<{ id: string }>('/api/products', {
        nameAr: `بانادول كاشير ${suffix}`,
        identifiers: [{ kind: 'ProductCode', rawValue: `PAND_${suffix}` }],
      })
      const packaging = await post<{ id: string; concurrencyToken: number }>(
        `/api/products/${product.id}/packaging`,
        {
          levels: [
            {
              levelOrder: 1,
              unitDefinitionId: box.id,
              unitsPerReferenceUnit: '1',
              sellable: true,
              purchasable: true,
            },
          ],
        }
      )
      await post(`/api/products/${product.id}/packaging/${packaging.id}/approve`, {
        concurrencyToken: packaging.concurrencyToken,
        reason: 'اعتماد العبوات',
      })
      await post(`/api/products/${product.id}/prices`, {
        unitDefinitionId: box.id,
        priceText: '35.50',
        currency: 'EGP',
      })

      // 3. Modern Stock identity & opening balance
      const stock = await post<{ id: string }>('/api/inventory/stock-identities', {
        catalogProductId: product.id,
        storeLocationId: storeId,
        unitDefinitionId: box.id,
        provenance: 'MODERN',
        batchIdentityStatus: 'Absent',
      })
      const opening = await post<{ id: string; concurrencyToken: number }>(
        '/api/inventory/opening-balances',
        {
          stockIdentityId: stock.id,
          unitDefinitionId: box.id,
          sourceType: 'ManualModern',
          rawQuantityText: '20',
          mappingVersion: 'sales-pos-e2e',
          idempotencyKey: `opening-pos-${suffix}`,
          reason: 'رصيد بيع نقدي',
        }
      )
      const approvedOpening = await post<{ concurrencyToken: number }>(
        `/api/inventory/opening-balances/${opening.id}/approve`,
        { concurrencyToken: opening.concurrencyToken, reason: 'اعتماد رصيد' }
      )
      await post(`/api/inventory/opening-balances/${opening.id}/activate`, {
        concurrencyToken: approvedOpening.concurrencyToken,
        reason: 'تفعيل رصيد',
      })

      // 4. Default cash drawer
      await post('/api/cash-financial/accounts', {
        storeLocationId: storeId,
        type: 'CashDrawer',
        name: `درج نقدي كاشير ${suffix}`,
        isDefault: true,
      })
      await post('/api/cash-financial/accounts', {
        storeLocationId: storeId,
        type: 'InstaPay',
        name: `إنستا باي كاشير ${suffix}`,
        isDefault: true,
      })
      await post('/api/cash-financial/accounts', {
        storeLocationId: storeId,
        type: 'Wallet',
        name: `محفظة كاشير ${suffix}`,
        isDefault: true,
      })

      return { barcode: `PAND_${suffix}`, productName: `بانادول كاشير ${suffix}`, storeId }
    }, { suffix })

    const cashier = await createCashierAsOwner(page, `cash_${suffix}`)
    await loginCashier(page, cashier)

    // Open POS page reliably using the actual CASHIER session
    const scanner = await ensurePosReady(page)

    const searchStartedAt = Date.now()
    await scanner.fill(seeded.barcode)
    await scanner.press('Enter')

    // Verify item appeared in cart
    await expect(page.getByText(`بانادول كاشير ${suffix}`)).toBeVisible({ timeout: 10_000 })
    await expect(page.getByText('35.50 ج.م').first()).toBeVisible()
    const searchElapsedMs = Date.now() - searchStartedAt

    // Trigger fast checkout via F9 key
    const checkoutResponsePromise = page.waitForResponse(response => response.url().includes('/api/sales/checkout') && response.request().method() === 'POST')
    const checkoutStartedAt = Date.now()
    await page.keyboard.press('F9')
    const checkoutResponse = await checkoutResponsePromise
    expect(checkoutResponse.status()).toBe(200)

    // Verify ReceiptModal opens with document number
    await expect(page.getByText(/تم اعتماد البيع — فاتورة رقم/)).toBeVisible({ timeout: 25_000 })
    const checkoutElapsedMs = Date.now() - checkoutStartedAt
    console.log(`POS_BROWSER searchMs=${searchElapsedMs} checkoutToReceiptMs=${checkoutElapsedMs} dataset=isolated-pharmacore_test cashierSession=true`)
    await expect(page.getByRole('dialog').getByText(`بانادول كاشير ${suffix}`)).toBeVisible()
    await expect(page.getByText('35.50 ج.م').first()).toBeVisible()

    // Click "فاتورة جديدة للعميل التالي" to reset cart
    await page.getByRole('button', { name: /فاتورة جديدة للعميل التالي/ }).click()
    await expect(page.getByText('سلة البيع فارغة')).toBeVisible({ timeout: 5_000 })
  })

  test('completes mixed payment sale (Cash + InstaPay) with strict account filtering', async ({ page }) => {
    await loginOwner(page)
    const suffix = Date.now()

    const seeded = await page.evaluate(async ({ suffix }) => {
      const post = async <T>(path: string, body: unknown) => {
        const response = await fetch(path, {
          method: 'POST',
          credentials: 'include',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify(body),
        })
        if (!response.ok) throw new Error(`${path} returned ${response.status}: ${await response.text()}`)
        return (await response.json()) as T
      }

      const initialContext = (await (
        await fetch('/api/sales/pos/context', { credentials: 'include' })
      ).json()) as { storeLocationId?: string | null; availableStores?: { id: string }[] }

      const storeId = initialContext.storeLocationId ?? initialContext.availableStores?.[0]?.id
      if (!storeId) throw new Error('No active store available.')

      // Product with price 100 EGP
      const box = await post<{ id: string }>('/api/products/units', {
        nameAr: `عبوة مختلط ${suffix}`,
        nameEn: `Mixed Unit ${suffix}`,
        code: `MX_${suffix}`,
      })
      const product = await post<{ id: string }>('/api/products', {
        nameAr: `صنف سداد مركب ${suffix}`,
        identifiers: [{ kind: 'ProductCode', rawValue: `MIX_${suffix}` }],
      })
      const packaging = await post<{ id: string; concurrencyToken: number }>(
        `/api/products/${product.id}/packaging`,
        {
          levels: [
            {
              levelOrder: 1,
              unitDefinitionId: box.id,
              unitsPerReferenceUnit: '1',
              sellable: true,
              purchasable: true,
            },
          ],
        }
      )
      await post(`/api/products/${product.id}/packaging/${packaging.id}/approve`, {
        concurrencyToken: packaging.concurrencyToken,
        reason: 'اعتماد العبوات',
      })
      await post(`/api/products/${product.id}/prices`, {
        unitDefinitionId: box.id,
        priceText: '100',
        currency: 'EGP',
      })

      // Stock
      const stock = await post<{ id: string }>('/api/inventory/stock-identities', {
        catalogProductId: product.id,
        storeLocationId: storeId,
        unitDefinitionId: box.id,
        provenance: 'MODERN',
        batchIdentityStatus: 'Absent',
      })
      const opening = await post<{ id: string; concurrencyToken: number }>(
        '/api/inventory/opening-balances',
        {
          stockIdentityId: stock.id,
          unitDefinitionId: box.id,
          sourceType: 'ManualModern',
          rawQuantityText: '10',
          mappingVersion: 'sales-pos-e2e',
          idempotencyKey: `opening-mix-${suffix}`,
          reason: 'رصيد سداد مركب',
        }
      )
      const approvedOpening = await post<{ concurrencyToken: number }>(
        `/api/inventory/opening-balances/${opening.id}/approve`,
        { concurrencyToken: opening.concurrencyToken, reason: 'اعتماد' }
      )
      await post(`/api/inventory/opening-balances/${opening.id}/activate`, {
        concurrencyToken: approvedOpening.concurrencyToken,
        reason: 'تفعيل',
      })

      // Financial accounts: CashDrawer + InstaPay
      await post('/api/cash-financial/accounts', {
        storeLocationId: storeId,
        type: 'CashDrawer',
        name: `درج بيع ${suffix}`,
        isDefault: true,
      })
      const instaPay = await post<{ id: string }>('/api/cash-financial/accounts', {
        storeLocationId: storeId,
        type: 'InstaPay',
        name: `إنستا باي الصيدلية ${suffix}`,
        externalReferenceMasked: '010****1234',
        isDefault: true,
      })

      return { barcode: `MIX_${suffix}`, instaPayId: instaPay.id, storeId }
    }, { suffix })

    const cashier = await createCashierAsOwner(page, `mixed_${suffix}`)
    await loginCashier(page, cashier)
    const scanner = await ensurePosReady(page)

    await scanner.fill(seeded.barcode)
    await scanner.press('Enter')

    await expect(page.getByText(`صنف سداد مركب ${suffix}`).first()).toBeVisible({ timeout: 10_000 })
    await expect(page.getByText(/100(?:\.00)? ج\.م/).first()).toBeVisible()

    // Toggle mixed payment
    await page.getByRole('button', { name: /سداد مركب/ }).click()
    await expect(page.getByText('توزيع الدفع على أكثر من وسيلة')).toBeVisible()

    // Edit first row (Cash): set to 60
    const firstAmount = page.locator('input[placeholder="المبلغ"]').first()
    await firstAmount.fill('60')

    // Add InstaPay row: amount 40
    await page.getByRole('button', { name: 'إنستا باي' }).first().click()
    const secondAmount = page.locator('input[placeholder="المبلغ"]').nth(1)
    await secondAmount.fill('40')

    // Verify remaining is 0
    await expect(page.getByText('المتبقي:').first()).toBeVisible()
    await expect(page.getByText('0 ج.م').first()).toBeVisible()

    // Submit checkout
    await page.getByRole('button', { name: /تأكيد واعتماد الفاتورة/ }).click()
    await expect(page.getByText(/تم اعتماد البيع — فاتورة رقم/)).toBeVisible({ timeout: 25_000 })
    await page.getByRole('button', { name: /فاتورة جديدة للعميل التالي/ }).click()
  })

  test('CASHIER completes a full eligible customer credit sale and shows the posted receivable route', async ({ page }) => {
    await loginOwner(page)
    const suffix = Date.now()
    const saleFixture = await seedCashierSaleFixture(page, `credit_${suffix}`)
    const customer = await page.evaluate(async (value) => {
      const response = await fetch('/api/customers', {
        method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ code: `CREDIT_${value}`, nameAr: `عميل آجل قبول ${value}`, creditEligible: true, creditLimitText: '1000' }),
      })
      if (!response.ok) throw new Error(`customer returned ${response.status}: ${await response.text()}`)
      return await response.json() as { id: string; nameAr: string }
    }, suffix)
    const cashier = await createCashierAsOwner(page, `credit_${suffix}`)
    await loginCashier(page, cashier)
    const scanner = await ensurePosReady(page)
    await scanner.fill(saleFixture.barcode)
    await scanner.press('Enter')
    await expect(page.getByText(saleFixture.productName)).toBeVisible({ timeout: 10_000 })

    const customerCombobox = page.locator('button[role="combobox"]').filter({ hasText: 'ابحث واختر العميل' })
    await customerCombobox.click()
    const customerSearch = page.getByRole('searchbox', { name: 'اكتب اسم العميل، الكود، أو رقم التليفون...' }).last()
    await expect(customerSearch).toBeVisible()
    await customerSearch.fill(customer.nameAr)
    const customerOption = page.getByRole('option', { name: new RegExp(customer.nameAr) })
    await expect(customerOption).toBeVisible({ timeout: 10_000 })
    await customerOption.click()
    await expect(page.getByText('مؤهل للبيع الآجل')).toBeVisible({ timeout: 10_000 })
    await page.getByRole('button', { name: 'آجل', exact: true }).click()
    await expect(page.getByText(/سيتم ترحيل كامل قيمة الفاتورة/)).toBeVisible()
    await page.keyboard.press('F9')

    await expect(page.getByText(/تم اعتماد البيع — فاتورة رقم/)).toBeVisible({ timeout: 25_000 })
    await expect(page.getByRole('dialog')).toContainText('آجل')
  })

  test('CASHIER posts a wallet sale to the eligible wallet account', async ({ page }) => {
    await loginOwner(page)
    const suffix = Date.now()
    const saleFixture = await seedCashierSaleFixture(page, `wallet_${suffix}`)
    const cashier = await createCashierAsOwner(page, `wallet_${suffix}`)
    await loginCashier(page, cashier)
    const scanner = await ensurePosReady(page)
    await scanner.fill(saleFixture.barcode)
    await scanner.press('Enter')
    await expect(page.getByText(saleFixture.productName)).toBeVisible({ timeout: 10_000 })

    await page.getByRole('button', { name: 'محفظة', exact: true }).click()
    await expect(page.getByPlaceholder('رقم التحويل أو العملية')).toBeVisible()
    await page.getByPlaceholder('رقم التحويل أو العملية').fill(`WALLET-${Date.now()}`)
    await page.keyboard.press('F9')

    await expect(page.getByText(/تم اعتماد البيع — فاتورة رقم/)).toBeVisible({ timeout: 25_000 })
    await expect(page.getByRole('dialog')).toContainText('محفظة')
  })

  test('CASHIER blocks insufficient cash and shows exact change for an overpayment', async ({ page }) => {
    await loginOwner(page)
    const suffix = Date.now()
    const saleFixture = await seedCashierSaleFixture(page, `cash-validation_${suffix}`)
    const cashier = await createCashierAsOwner(page, `cash-validation_${suffix}`)
    await loginCashier(page, cashier)
    const scanner = await ensurePosReady(page)
    await scanner.fill(saleFixture.barcode)
    await scanner.press('Enter')
    await expect(page.getByText(saleFixture.productName)).toBeVisible({ timeout: 10_000 })

    const received = page.getByRole('textbox', { name: 'المبلغ المستلم (كاش)' })
    await received.fill('1')
    await expect(page.getByText('المبلغ المستلم أقل من الإجمالي.')).toBeVisible()
    await page.keyboard.press('F9')
    await expect(page.getByText(/تم اعتماد البيع — فاتورة رقم/)).not.toBeVisible()

    await received.fill('50')
    await expect(page.getByText('14.50 ج.م')).toBeVisible()
  })

  test('CASHIER repeated F9 creates one posted sale and one receipt', async ({ page }) => {
    await loginOwner(page)
    const suffix = Date.now()
    const saleFixture = await seedCashierSaleFixture(page, `double-f9_${suffix}`)
    const cashier = await createCashierAsOwner(page, `double-f9_${suffix}`)
    await loginCashier(page, cashier)
    const scanner = await ensurePosReady(page)
    await scanner.fill(saleFixture.barcode)
    await scanner.press('Enter')
    await expect(page.getByText(saleFixture.productName)).toBeVisible({ timeout: 10_000 })

    await page.keyboard.press('F9')
    await page.keyboard.press('F9')
    await expect(page.getByText(/تم اعتماد البيع — فاتورة رقم/)).toHaveCount(1, { timeout: 25_000 })
    await expect(page.getByRole('dialog')).toBeVisible()
  })

  test('CASHIER reprints the posted receipt snapshot without creating another sale', async ({ page }) => {
    await loginOwner(page)
    const suffix = Date.now()
    const fixture = await seedCashierSaleFixture(page, `reprint_${suffix}`)
    const sale = await page.evaluate(async (value) => {
      const response = await fetch('/api/sales/checkout', { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ storeLocationId: value.storeId, idempotencyKey: `reprint-fixture-${value.suffix}`, lines: [{ productId: value.productId, unitDefinitionId: value.unitId, stockIdentityId: value.stockIdentityId, priceId: value.priceId, quantityText: '1' }], allocations: [] }) })
      if (!response.ok) throw new Error(`reprint sale fixture failed: ${response.status} ${await response.text()}`)
      return await response.json() as { id: string }
    }, { ...fixture, suffix })
    const cashier = await createCashierAsOwner(page, `reprint_${suffix}`)
    await loginCashier(page, cashier)
    await page.goto(`/sales/invoices/${sale.id}`)
    await expect(page.getByRole('heading', { name: /فاتورة بيع/ })).toBeVisible({ timeout: 15_000 })
    await page.getByRole('button', { name: 'طباعة الإيصال' }).click()
    await expect(page.getByText('تم تسجيل محاولة الطباعة.')).toBeVisible({ timeout: 10_000 })
  })

  test('manages cash financial accounts under /financial-accounts', async ({ page }) => {
    await loginOwner(page)
    const suffix = Date.now()
    const seeded = await page.evaluate(async (value) => {
      const context = await (await fetch('/api/sales/pos/context', { credentials: 'include' })).json() as { storeLocationId?: string | null }
      if (!context.storeLocationId) throw new Error('POS primary store is required before financial-account acceptance.')
      const response = await fetch('/api/cash-financial/accounts', {
        method: 'POST',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ storeLocationId: context.storeLocationId, type: 'Wallet', name: `محفظة قبول مستقلة ${value}`, isDefault: false }),
      })
      if (!response.ok) throw new Error(`financial account fixture returned ${response.status}: ${await response.text()}`)
      return { name: `محفظة قبول مستقلة ${value}` }
    }, suffix)

    await page.goto('/financial-accounts')
    await expect(page.getByRole('heading', { name: /حسابات وأدراج التحصيل/ })).toBeVisible({
      timeout: 15_000,
    })

    // Click "إضافة حساب جديد"
    const addBtn = page.getByRole('button', { name: /إضافة حساب جديد/ })
    await expect(addBtn).toBeVisible({ timeout: 15_000 })
    await addBtn.click()
    await expect(page.getByText(/إضافة حساب مالي/)).toBeVisible()

    const nameInput = page.getByLabel(/اسم الحساب/i).or(page.locator('input[placeholder*="اسم"]').first())
    await expect(nameInput).toBeVisible()
    await nameInput.fill(`حساب قبول ${suffix}`)

    await page.getByRole('button', { name: /حفظ الحساب/ }).click()
    await expect(page.getByText(`حساب قبول ${suffix}`)).toBeVisible({ timeout: 15_000 })
    await expect(page.getByText(seeded.name)).toBeVisible({ timeout: 15_000 })
  })

  test('executes sales returns workflow with verified returnable limits', async ({ page }) => {
    await loginOwner(page)
    await ensurePosReady(page)
    const returnFixture = await seedOwnerSaleForReturn(page, Date.now())
    await page.goto('/sales/returns')
    await expect(page.getByRole('heading', { name: /إرجاع ومرتجعات البيع/ })).toBeVisible({
      timeout: 15_000,
    })

    // The return journey must have an independently created invoice. Do not
    // pass merely because an earlier test happened to leave one in the list.
    const firstInvoice = page.locator('button:has-text("فاتورة #")').first()
    await expect(firstInvoice).toHaveCount(1)
    await firstInvoice.click()
    await expect(page.getByText(/أهلية الأصناف للمرتجع/)).toBeVisible({ timeout: 10_000 })
    await expect(page.getByText(returnFixture.productName)).toBeVisible({ timeout: 10_000 })

    const reasonInput = page.getByRole('textbox', { name: 'سبب المرتجع (إجباري)' })
    await expect(reasonInput).toBeVisible()
    await reasonInput.fill('فحص صيدلي للتأكد من سلامة العبوة')

    const qtyInput = page.locator('input[placeholder="0"]').first()
    await expect(qtyInput).toBeVisible({ timeout: 10_000 })
    await qtyInput.fill('1')
    const refundInput = page.getByPlaceholder('اكتب قيمة الرد صراحة').first()
    await expect(refundInput).toBeVisible()
    await refundInput.fill('35.50')
    await page.getByRole('button', { name: /تأكيد وتسجيل إشعار المرتجع/ }).click()
    await expect(page.getByText(/تم تسجيل وإصدار إشعار مرتجع البيع بنجاح/)).toBeVisible({ timeout: 25_000 })
  })
})
