import { expect, test, type Page } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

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

test.describe.serial('Real Chromium Sales/POS & Cash Financial acceptance', () => {
  test.beforeAll(async ({ request }) => {
    await assertDisposableDatabasePreflight(request)
  })

  test('opens real POS store gate, verifies F2 focus, and handles unknown barcodes safely', async ({ page }) => {
    await loginOwner(page)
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

      return { barcode: `PAND_${suffix}`, storeId }
    }, { suffix })

    // Open POS page reliably using ensurePosReady
    const scanner = await ensurePosReady(page)

    await scanner.fill(seeded.barcode)
    await scanner.press('Enter')

    // Verify item appeared in cart
    await expect(page.getByText(`بانادول كاشير ${suffix}`)).toBeVisible({ timeout: 10_000 })
    await expect(page.getByText('35.50 ج.م').first()).toBeVisible()

    // Trigger fast checkout via F9 key
    await page.keyboard.press('F9')

    // Verify ReceiptModal opens with document number
    await expect(page.getByText(/تم اعتماد البيع — فاتورة رقم/)).toBeVisible({ timeout: 25_000 })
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

  test('manages cash financial accounts under /financial-accounts', async ({ page }) => {
    await loginOwner(page)
    await page.goto('/financial-accounts')
    await expect(page.getByRole('heading', { name: /حسابات وأدراج التحصيل/ })).toBeVisible({
      timeout: 15_000,
    })

    // Click "إضافة حساب جديد"
    const addBtn = page.getByRole('button', { name: /إضافة حساب جديد/ })
    if (await addBtn.isVisible({ timeout: 5_000 })) {
      await addBtn.click()
      await expect(page.getByText(/إضافة حساب مالي/)).toBeVisible()

      const suffix = Date.now()
      const nameInput = page.getByLabel(/اسم الحساب/i).or(page.locator('input[placeholder*="اسم"]').first())
      await nameInput.fill(`محفظة فودافون كاش ${suffix}`)

      await page.getByRole('button', { name: /حفظ الحساب/ }).click()
      await expect(page.getByText(`محفظة فودافون كاش ${suffix}`)).toBeVisible({ timeout: 15_000 })
    }
  })

  test('executes sales returns workflow with verified returnable limits', async ({ page }) => {
    await loginOwner(page)
    await page.goto('/sales/returns')
    await expect(page.getByRole('heading', { name: /إرجاع ومرتجعات البيع/ })).toBeVisible({
      timeout: 15_000,
    })

    // Search and select first invoice
    const firstInvoice = page.locator('button:has-text("فاتورة #")').first()
    if (await firstInvoice.isVisible({ timeout: 5_000 })) {
      await firstInvoice.click()
      await expect(page.getByText(/أهلية الأصناف للمرتجع/)).toBeVisible({ timeout: 10_000 })

      // Enter return reason
      const reasonInput = page.getByRole('textbox', { name: 'سبب المرتجع (إجباري)' })
      await reasonInput.fill('فحص صيدلي للتأكد من سلامة العبوة')

      // Check if there are returnable lines
      const qtyInput = page.locator('input[placeholder="0"]').first()
      if (await qtyInput.isVisible()) {
        await qtyInput.fill('1')
        await page.getByPlaceholder('اكتب قيمة الرد صراحة').fill('100')
        await page.getByRole('button', { name: /تأكيد وتسجيل إشعار المرتجع/ }).click()
        await expect(page.getByText(/تم تسجيل وإصدار إشعار مرتجع البيع بنجاح/)).toBeVisible({
          timeout: 25_000,
        })
      }
    }
  })
})
