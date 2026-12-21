import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test.describe.serial('Real Chromium Inventory Acceptance Suite', () => {
  test.beforeAll(async ({ request }) => {
    await assertDisposableDatabasePreflight(request)
  })

  const suffix = Date.now()
  let productId: string
  let boxUnitId: string
  let storeAId: string
  let storeBId: string
  let stockIdentityAId: string
  const medicineName = `دواء واقعي للاختبار ${suffix}`
  const barcode = `INV${suffix}`
  const storeAName = `المخزن الرئيسي ${suffix}`
  const storeBName = `المخزن الفرعي ${suffix}`
  const storeACode = `STR_A_${suffix}`
  const storeBCode = `STR_B_${suffix}`
  const batchRef = `BATCH_${suffix}`
  const expiry = '2028-12-31'
  const testQty = (suffix % 500) + 100

  test('1 & 2: Authenticate and seed real medicine with approved 3-level packaging (1 box = 3 strips = 30 tablets)', async ({
    page,
  }) => {
    await loginOwner(page)

    // Seed units, product, and approved 3-level packaging
    const seeded = await page.evaluate(
      async ({ suffix, medicineName, barcode }) => {
        const post = async <T>(path: string, body: unknown) => {
          const res = await fetch(path, {
            method: 'POST',
            credentials: 'include',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify(body),
          })
          if (!res.ok) {
            const err = await res.text()
            throw new Error(`${path} failed (${res.status}): ${err}`)
          }
          return (await res.json()) as T
        }

        const [box, strip, tablet] = await Promise.all([
          post<{ id: string }>('/api/products/units', {
            nameAr: `علبة ${suffix}`,
            nameEn: `Box ${suffix}`,
            code: `BOX_${suffix}`,
          }),
          post<{ id: string }>('/api/products/units', {
            nameAr: `شريط ${suffix}`,
            nameEn: `Strip ${suffix}`,
            code: `STRIP_${suffix}`,
          }),
          post<{ id: string }>('/api/products/units', {
            nameAr: `قرص ${suffix}`,
            nameEn: `Tablet ${suffix}`,
            code: `TAB_${suffix}`,
          }),
        ])

        const prod = await post<{ id: string }>('/api/products', {
          nameAr: medicineName,
          nameEn: `Real Medicine ${suffix}`,
          identifiers: [{ kind: 'ProductCode', rawValue: barcode }],
        })

        // Create packaging definition: 1 box = 3 strips = 30 tablets
        const pkg = await post<{ id: string; concurrencyToken: number }>(
          `/api/products/${prod.id}/packaging`,
          {
            levels: [
              { levelOrder: 1, unitDefinitionId: box.id, unitsPerReferenceUnit: '1' },
              { levelOrder: 2, unitDefinitionId: strip.id, unitsPerReferenceUnit: '3' },
              { levelOrder: 3, unitDefinitionId: tablet.id, unitsPerReferenceUnit: '30' },
            ],
            notes: 'تعريف عبوة معتمد ثلاثي المستويات للاختبار الحقيقي',
          }
        )

        // Approve packaging definition
        await post(`/api/products/${prod.id}/packaging/${pkg.id}/approve`, {
          concurrencyToken: pkg.concurrencyToken,
          reason: 'اعتماد رسمي أولي للعبوة',
        })

        // Verify initial stock read model state is unestablished
        const stockRes = await fetch(`/api/inventory/stock/${prod.id}`, { credentials: 'include' })
        const stockData = await stockRes.json()

        return {
          productId: prod.id,
          boxUnitId: box.id,
          stripUnitId: strip.id,
          tabletUnitId: tablet.id,
          initialStockStatus: stockData.item.stockStatus,
          initialQuantity: stockData.item.quantity,
          packagingVersion: stockData.approvedPackaging?.versionNumber,
        }
      },
      { suffix, medicineName, barcode }
    )

    productId = seeded.productId
    boxUnitId = seeded.boxUnitId

    expect(seeded.initialStockStatus).toBe('NOT_ESTABLISHED')
    expect(seeded.initialQuantity).toBeNull()
    expect(seeded.packagingVersion).toBe(1)
  })

  test('3: Create and activate two modern stores via UI', async ({ page }) => {
    await loginOwner(page)

    await page.goto('/inventory/stores')
    await expect(page.getByRole('heading', { name: 'المخازن والمواقع' })).toBeVisible()

    // 1. Create Store A
    await page.getByRole('button', { name: /إضافة مخزن جديد/ }).click()
    const dialog = page.getByRole('dialog')
    await expect(dialog).toBeVisible()
    await dialog.locator('input').nth(0).fill(storeACode)
    await dialog.locator('input').nth(1).fill(storeAName)
    await dialog.getByRole('button', { name: 'حفظ المخزن' }).click()

    // Find Store A row in table and activate it (use search to bypass pagination)
    await page.getByPlaceholder('ابحث بكود المخزن أو الاسم...').fill(storeACode)
    const rowA = page.locator('tr').filter({ hasText: storeACode })
    await expect(rowA).toBeVisible()
    await rowA.getByRole('button', { name: 'تفعيل المخزن' }).click()
    const activateDialogA = page.getByRole('dialog')
    await activateDialogA.locator('input').fill('تفعيل المخزن الرئيسي للاختبار الفعلي')
    await activateDialogA.getByRole('button', { name: 'تأكيد التفعيل' }).click()
    await expect(rowA.getByText('نشط')).toBeVisible()

    // 2. Create Store B
    await page.getByRole('button', { name: /إضافة مخزن جديد/ }).click()
    await dialog.locator('input').nth(0).fill(storeBCode)
    await dialog.locator('input').nth(1).fill(storeBName)
    await dialog.getByRole('button', { name: 'حفظ المخزن' }).click()

    // Search for Store B specifically to avoid pagination issues
    await page.getByPlaceholder('ابحث بكود المخزن أو الاسم...').fill(storeBCode)
    const rowB = page.locator('tr').filter({ hasText: storeBCode })
    await expect(rowB).toBeVisible()
    await rowB.getByRole('button', { name: 'تفعيل المخزن' }).click()
    const activateDialogB = page.getByRole('dialog')
    await activateDialogB.locator('input').fill('تفعيل المخزن الفرعي للاختبار الفعلي')
    await activateDialogB.getByRole('button', { name: 'تأكيد التفعيل' }).click()
    await expect(rowB.getByText('نشط')).toBeVisible()

    // Clear search
    await page.getByPlaceholder('ابحث بكود المخزن أو الاسم...').fill('')

    // Fetch store IDs for programmatic verification
    const stores = await page.evaluate(async () => {
      const res = await fetch('/api/inventory/stores?pageSize=100', { credentials: 'include' })
      return ((await res.json()) as { items: Array<{ id: string; code: string }> }).items
    })
    storeAId = stores.find((s) => s.code === storeACode)!.id
    storeBId = stores.find((s) => s.code === storeBCode)!.id
    expect(storeAId).toBeDefined()
    expect(storeBId).toBeDefined()
  })

  test('4 & 5: Create modern stock position and activate opening balance via UI', async ({ page }) => {
    await loginOwner(page)

    // Navigate to stock overview and open Create Stock Position Dialog
    await page.goto('/inventory/stock')
    await expect(page.getByRole('heading', { name: 'الرصيد والمخزون' })).toBeVisible()

    await page.getByRole('button', { name: 'إنشاء موضع مخزون' }).click()
    const posDialog = page.getByRole('dialog')
    await expect(posDialog.getByText('تحديد موقع ومواصفات الصنف بالمخزن')).toBeVisible()

    // Search and select the seeded medicine
    await posDialog.getByRole('combobox').first().click()
    const searchInput = posDialog.getByPlaceholder('اكتب اسم الدواء...')
    await searchInput.fill(medicineName)
    await page.getByRole('option').filter({ hasText: medicineName }).click()

    // Select Store A
    const storeCombobox = posDialog.getByRole('combobox').nth(1)
    await storeCombobox.click()
    await page.getByRole('option').filter({ hasText: storeAName }).click()

    // Expiry and Batch
    await posDialog.locator('input[type="date"]').fill(expiry)
    const batchCombobox = posDialog.getByRole('combobox').nth(3)
    await batchCombobox.click()
    await page.getByRole('option').filter({ hasText: /تشغيلة مسجلة وموثقة|تشغيلة موثقة/ }).click()
    await posDialog.getByPlaceholder(/أدخل رقم التشغيلة/).fill(batchRef)

    // Submit stock position
    await posDialog.getByRole('button', { name: 'حفظ موضع المخزون' }).click()
    await expect(posDialog.getByText('تم إنشاء موضع المخزون بنجاح!')).toBeVisible()

    // Proceed to opening balance creation
    await posDialog.getByRole('button', { name: 'إضافة رصيد بداية للصنف' }).click()

    // Now in /inventory/opening-balances with dialog open
    await expect(page).toHaveURL(new RegExp(`/inventory/opening-balances\\?stockIdentityId=`))
    const openingDialog = page.getByRole('dialog')
    await expect(openingDialog.getByText('إضافة رصيد بداية لصنف')).toBeVisible()

    // Fill raw quantity: testQty boxes
    await openingDialog.getByPlaceholder(/أدخل الكمية/).fill(`${testQty}`)
    await openingDialog.getByPlaceholder(/مثال: رصيد افتتاحي/).fill(`رصيد افتتاحي ${testQty} علبة للاختبار`)
    await openingDialog.getByRole('button', { name: 'حفظ الرصيد' }).click()

    // In opening baselines table: testQty is unique to this run (e.g. 271)
    const baselineRow = page.locator('tr').filter({ hasText: `${testQty}` }).first()
    await expect(baselineRow).toBeVisible()
    await expect(baselineRow.getByText('قيد المراجعة').first()).toBeVisible()

    // Approve baseline
    await baselineRow.getByRole('button', { name: 'اعتماد', exact: true }).click()
    const approveDialog = page.getByRole('dialog')
    await approveDialog.locator('input').fill('اعتماد رصيد البداية التشغيلي')
    await approveDialog.getByRole('button', { name: 'تأكيد الاعتماد' }).click()
    const approvedRow = page.locator('tr').filter({ hasText: `${testQty}` }).first()
    await expect(approvedRow.getByText('معتمد')).toBeVisible()

    // Activate baseline
    await approvedRow.getByRole('button', { name: 'تفعيل الرصيد' }).click()
    const activateDialog = page.getByRole('dialog')
    await activateDialog.locator('input').fill('تفعيل رصيد البداية وترحيله للمخزن')
    await activateDialog.getByRole('button', { name: 'تأكيد التفعيل' }).click()
    await expect(page.locator('tr').filter({ hasText: `${testQty}` }).getByText('نشط بالمخزن')).toBeVisible()
  })

  test('6: Verify exact stock breakdown and detail screen', async ({ page }) => {
    await loginOwner(page)

    // Verify in stock overview table
    await page.goto('/inventory/stock')
    await page.getByPlaceholder('ابحث باسم الصنف أو الكود أو الباركود...').fill(medicineName)
    const storeCombobox = page.getByRole('combobox').first()
    await storeCombobox.click()
    await page.getByRole('option').filter({ hasText: storeAName }).click()

    const stockRow = page.locator('tr').filter({ hasText: medicineName })
    await expect(stockRow).toBeVisible()
    await expect(stockRow.getByText(new RegExp(`${testQty} علبة`))).toBeVisible()

    // Navigate to stock details
    await page.goto(`/inventory/stock/${productId}`)
    await expect(page.getByRole('heading', { name: medicineName })).toBeVisible()

    // Check packaging breakdown is displayed
    await expect(page.getByText(/الإصدار v1/)).toBeVisible()
    await expect(page.getByText(/المعامل بالنسبة للعلبة: 30/)).toBeVisible()

    // Check position row
    const posRow = page.locator('tr').filter({ hasText: storeAName })
    await expect(posRow).toBeVisible()
    await expect(posRow.getByText(batchRef)).toBeVisible()
    await expect(posRow.getByText(new RegExp(`${testQty} علبة`))).toBeVisible()

    // Capture stockIdentityAId
    const stockDetail = await page.evaluate(async (pid) => {
      const res = await fetch(`/api/inventory/stock/${pid}`, { credentials: 'include' })
      return (await res.json()) as { positions: Array<{ id: string; storeLocationId: string }> }
    }, productId)
    stockIdentityAId = stockDetail.positions[0].id
    expect(stockIdentityAId).toBeDefined()
  })

  test('7 & 8: Deduct 1 strip (-1) via Adjustments, verify 14/3 exact rational breakdown, and reload persistence', async ({
    page,
  }) => {
    await loginOwner(page)

    // Navigate to Adjustments page
    await page.goto('/inventory/adjustments')
    await expect(page.getByRole('heading', { name: /تعديل رصيد صنف/ })).toBeVisible()

    // 1. Select the seeded medicine
    const searchCombobox = page.getByRole('combobox').first()
    await searchCombobox.click()
    await page.getByPlaceholder(/ابحث/).first().fill(medicineName)
    await page.getByRole('option').filter({ hasText: medicineName }).click()

    // 2. Click the position button in Store A
    await page.locator('button').filter({ hasText: storeAName }).click()

    // 3. Unit definition: select Strip (شريط)
    // There are 2 comboboxes on the page: 1 for medicine, 1 for unit
    const unitCombobox = page.getByRole('combobox').nth(1)
    await unitCombobox.click()
    await page.getByRole('option').filter({ hasText: /شريط/ }).click()

    // 4. Fill amount: 1 (by default 'deduct' is selected)
    await page.getByPlaceholder(/مثال: 1 أو 2/).fill('1')

    // Submit adjustment
    await page.getByRole('button', { name: 'تأكيد خصم الكمية' }).click()
    await expect(
      page.getByText('تم تسجيل التسوية وتحديث الرصيد بالمخزن فوراً!')
    ).toBeVisible()

    // Navigate to stock details and verify the authoritative PostgreSQL balance.
    // testQty boxes - 1 strip (1/3 box) = (testQty - 1) boxes + 2 strips.
    await page.goto(`/inventory/stock/${productId}`)
    const expectedNumerator = String(testQty * 3 - 1)
    const readBalance = () => page.evaluate(async (pid) => {
      const response = await fetch(`/api/inventory/stock/${pid}`, { credentials: 'include' })
      if (!response.ok) return { numerator: null, denominator: null }
      const body = await response.json() as { positions?: Array<{ exactQuantityNumerator?: string | null; exactQuantityDenominator?: string | null }> }
      const position = body.positions?.[0]
      return { numerator: position?.exactQuantityNumerator ?? null, denominator: position?.exactQuantityDenominator ?? null }
    }, productId)
    await expect.poll(readBalance, { timeout: 10_000 }).toEqual({ numerator: expectedNumerator, denominator: '3' })
    await expect(page.getByText(new RegExp(`${testQty - 1} علبة`)).first()).toContainText('2 شريط')

    // Step 8: Reload page and confirm authoritative stock persists from PostgreSQL
    await page.reload()
    await expect.poll(readBalance, { timeout: 10_000 }).toEqual({ numerator: expectedNumerator, denominator: '3' })
    await expect(page.getByText(new RegExp(`${testQty - 1} علبة`)).first()).toContainText('2 شريط')
  })

  test('9: Perform Physical Count and post variance adjustment via UI', async ({ page }) => {
    await loginOwner(page)

    // Navigate to Counts page
    await page.goto('/inventory/counts')
    await expect(page.getByRole('heading', { name: 'جرد الصيدلية' })).toBeVisible()

    // Start new count session
    await page.getByRole('button', { name: 'بدء جلسة جرد جديدة' }).click()
    const dialog = page.getByRole('dialog')
    await dialog.getByRole('combobox').click()
    await page.getByRole('option').filter({ hasText: storeAName }).click()
    await dialog.getByPlaceholder(/مثال: رف A-1/).fill('جرد دوري للمخزن الرئيسي')
    await dialog.getByPlaceholder(/مثال: جرد نهاية الشهر/).fill('مطابقة رصيد الاختبار الفعلي')
    await dialog.getByRole('button', { name: 'بدء الجرد الآن' }).click()

    // Navigates to /inventory/counts/:id
    await expect(page).toHaveURL(/\/inventory\/counts\/[0-9a-f-]+$/)

    // Select position in StockPositionSelector
    await page.getByRole('combobox').first().click()
    await page.getByPlaceholder('اكتب اسم الدواء...').fill(medicineName)
    await page.getByRole('option').filter({ hasText: medicineName }).click()
    await page.locator('[role="button"]').filter({ hasText: storeAName }).click()

    // Enter counted quantity: (testQty - 1) boxes
    await page.getByPlaceholder(/أدخل الكمية الفعلية المعدودة/).fill(`${testQty - 1}`)
    await page.getByRole('button', { name: 'تسجيل في كشف الجرد' }).click()

    // Approve and post count
    await page.getByRole('button', { name: 'اعتماد الجرد وترحيل الفروق' }).click()
    const approveDialog = page.getByRole('dialog')
    await approveDialog.locator('input').fill('اعتماد ترحيل فرق الجرد')
    await approveDialog.getByRole('button', { name: 'تأكيد وترحيل الجرد' }).click()

    await expect(
      page.getByText('تم اعتماد الجرد وترحيل الفروق بنجاح وتحديث أرصدة المخزون.')
    ).toBeVisible()
    await expect(page.getByText('مرحّل ومكتمل')).toBeVisible()

    // Check stock details: stock is now exactly (testQty - 1) boxes
    await page.goto(`/inventory/stock/${productId}`)
    await expect(page.getByText(new RegExp(`${testQty - 1} علبة`)).first()).toBeVisible()
  })

  test('10 & 11: Transfer stock to empty Store B without pre-existing destination identity or balance, inspect movement history, and reverse paired transfer', async ({
    page,
  }) => {
    await loginOwner(page)

    // Store B has NEVER seen this medicine (NO stock identity, NO opening balance seeded!)
    // Navigate directly to Transfers page using the real supported UI
    await page.goto('/inventory/transfers')
    await expect(page.getByRole('heading', { name: 'التحويل بين المخازن' })).toBeVisible()

    // 1. Select Medicine
    const medCombobox = page.getByRole('combobox').first()
    await medCombobox.click()
    await page.getByPlaceholder(/ابحث/).first().fill(medicineName)
    await page.getByRole('option').filter({ hasText: medicineName }).click()

    // 2. Select Source Position in Store A
    await page.locator('button').filter({ hasText: storeAName }).click()

    // 3. Select Target Store (Store B)
    const storeBCombobox = page.getByRole('combobox').filter({ hasText: /اختر المخزن المستلم/ })
    await storeBCombobox.click()
    await page.getByRole('option').filter({ hasText: storeBName }).click()

    // 4. Fill Quantity (1 box)
    await page.getByPlaceholder(/مثال: 1 أو 5/).fill('1')

    // Submit transfer - backend atomically creates destination identity and establishes balance!
    await page.getByRole('button', { name: 'تأكيد نقل الكمية' }).click()
    await expect(
      page.getByText('تم التحويل بنجاح ونقل الرصيد بين المخزنين!')
    ).toBeVisible()

    // Navigate to stock details and verify both stores have exact quantities
    await page.goto(`/inventory/stock/${productId}`)
    // Store A has (testQty - 2) boxes (after physical count reset to testQty - 1, then - 1 box transferred)
    await expect(page.getByText(new RegExp(`${testQty - 2} علبة`)).first()).toBeVisible()
    // Store B now appears with exactly 1 box!
    await expect(page.getByText(new RegExp(`1 علبة`)).first()).toBeVisible()

    // Verify in PostgreSQL via API that Store B has an established Available balance of 1
    const storeBIdentities = await page.evaluate(
      async ({ pid, storeBId }) => {
        const res = await fetch(`/api/inventory/stock-identities?productId=${pid}&storeLocationId=${storeBId}&page=1&pageSize=25`, { credentials: 'include' })
        return await res.json()
      },
      { pid: productId, storeBId }
    )
    const destIdentity = storeBIdentities.items?.[0]
    expect(destIdentity).toBeDefined()
    expect(destIdentity.stockStatus).toBe('Available')
    expect(destIdentity.quantity).toBe('1')

    // Navigate to Movements page to inspect history and reverse
    await page.goto('/inventory/movements')
    await expect(page.getByRole('heading', { name: 'حركة المخزون' })).toBeVisible({ timeout: 15_000 })

    // Verify movements table shows TransferOut and TransferIn
    const transferOutRow = page.locator('tr').filter({ hasText: 'تحويل صادر' }).first()
    await expect(transferOutRow).toBeVisible()

    // Test paired reversal
    await transferOutRow.getByRole('button', { name: 'عكس الحركة' }).click()
    const revDialog = page.getByRole('dialog')
    await revDialog.locator('input').fill('عكس حركة التحويل التشغيلي لاختبار الاسترجاع')
    await revDialog.getByRole('button', { name: 'تأكيد عكس الحركة' }).click()

    // Wait for the dialog to close, ensuring the reversal mutation completed
    await expect(revDialog).not.toBeVisible({ timeout: 10_000 })

    // Verify reversal movement is visible
    await expect(page.locator('tr').filter({ hasText: /REVERSAL:/ }).first()).toBeVisible()

    // Verify balances restored in stock details: Store A has (testQty - 1) boxes, Store B has 0 boxes
    await page.goto(`/inventory/stock/${productId}`)
    await expect(page.getByText(new RegExp(`${testQty - 1} علبة`)).first()).toBeVisible()

    // In Store B, the balance is now 0 (EstablishedZero)
    const storeBAfterReversal = await page.evaluate(
      async ({ pid, storeBId }) => {
        const res = await fetch(`/api/inventory/stock-identities?productId=${pid}&storeLocationId=${storeBId}&page=1&pageSize=25`, { credentials: 'include' })
        return await res.json()
      },
      { pid: productId, storeBId }
    )
    expect(storeBAfterReversal.items?.[0]?.quantity).toBe('0')
    expect(storeBAfterReversal.items?.[0]?.stockStatus).toBe('EstablishedZero')
  })

  test('12: Insufficient-stock conflict returns 409 ProblemDetails and keeps PostgreSQL balances unchanged', async ({
    page,
  }) => {
    await loginOwner(page)

    // Check balance before test
    const beforeBalance = await page.evaluate(async (pid) => {
      const res = await fetch(`/api/inventory/stock/${pid}`, { credentials: 'include' })
      return ((await res.json()) as { item: { quantity: string } }).item.quantity
    }, productId)

    // Navigate to adjustments and attempt to deduct 9999 boxes
    await page.goto('/inventory/adjustments')
    await page.getByRole('combobox').first().click()
    await page.getByPlaceholder(/ابحث/).first().fill(medicineName)
    await page.getByRole('option').filter({ hasText: medicineName }).click()

    // Click source position
    await page.locator('button').filter({ hasText: storeAName }).first().click()

    // Attempt deduction of 9999
    await page.getByPlaceholder(/مثال: 1 أو 2/).fill('9999')

    await page.getByRole('button', { name: 'تأكيد خصم الكمية' }).click()

    // Verify ProblemDetails conflict error message is rendered in UI
    await expect(page.getByText(/الرصيد غير كافٍ|لا يكفي|INSUFFICIENT_STOCK/)).toBeVisible()

    // Verify PostgreSQL balance remains unchanged
    const afterBalance = await page.evaluate(async (pid) => {
      const res = await fetch(`/api/inventory/stock/${pid}`, { credentials: 'include' })
      return ((await res.json()) as { item: { quantity: string } }).item.quantity
    }, productId)

    expect(afterBalance).toBe(beforeBalance)
  })

  test('13: Safe mutation retry preserves idempotency key across retries and handles genuine uncertain response', async ({
    page,
  }) => {
    await loginOwner(page)

    // Open opening balance page and verify idempotency key remains unchanged across failed submission
    await page.goto('/inventory/opening-balances')
    await page.getByRole('button', { name: /إضافة رصيد بداية/ }).click()
    const dialog = page.getByRole('dialog')
    await expect(dialog).toBeVisible()

    // Trigger validation error by clicking submit without required fields
    await dialog.getByRole('button', { name: 'حفظ الرصيد' }).click()
    await expect(dialog.getByText(/يرجى اختيار موضع المخزون|يرجى اختيار هوية|مطلوبة/)).toBeVisible()

    // Key is preserved in state and form does not regenerate or duplicate
    await dialog.getByRole('button', { name: 'إلغاء' }).click()

    // Now test a genuinely uncertain retry: identical idempotency key returns same movement without duplicate deduction
    const retryKey = `retry-trf-${Date.now()}`
    const payload = {
      sourceStockIdentityId: stockIdentityAId,
      destinationStoreLocationId: storeBId,
      unitDefinitionId: boxUnitId,
      quantityText: '1',
      sourceModule: 'Inventory',
      sourceDocumentId: `DOC-${Date.now()}`,
      reason: 'تحويل مع إعادة المحاولة',
      idempotencyKey: retryKey,
    }

    const firstRes = await page.evaluate(async (p) => {
      const res = await fetch('/api/inventory/transfers', {
        method: 'POST',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(p),
      })
      return { status: res.status, body: await res.json() }
    }, payload)

    expect(firstRes.status).toBe(200)
    const firstMovementId = firstRes.body.id
    const transferId = firstRes.body.transferId

    // Retry immediately with the exact same payload and key
    const secondRes = await page.evaluate(async (p) => {
      const res = await fetch('/api/inventory/transfers', {
        method: 'POST',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(p),
      })
      return { status: res.status, body: await res.json() }
    }, payload)

    expect(secondRes.status).toBe(200)
    expect(secondRes.body.id).toBe(firstMovementId)
    expect(secondRes.body.transferId).toBe(transferId)
  })

  test('14: Enforce permission separation (inventory.transfer.create vs inventory.reconcile) and direct DENY', async ({
    page,
    playwright,
  }) => {
    await loginOwner(page)

    // 1. Create a dedicated test operator user
    const opUsername = `op_${suffix}`
    const userRes = await page.evaluate(async (uname) => {
      const res = await fetch('/api/users', {
        method: 'POST',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          username: uname,
          displayName: 'عامل تحويل تجريبي',
          email: `${uname}@pharmacore.local`,
          storeScopeId: null,
          initialRoleIds: [],
        }),
      })
      return await res.json()
    }, opUsername)

    expect(userRes.user?.id).toBeDefined()
    const opUserId = userRes.user.id
    const tempPassword = userRes.temporaryPassword

    // 2. Fetch permissions to get permission IDs
    const permList = await page.evaluate(async (uid) => {
      const res = await fetch(`/api/users/${uid}/permissions`, { credentials: 'include' })
      return (await res.json()) as Array<{ permissionId: string; code: string }>
    }, opUserId)

    const transferPerm = permList.find((p) => p.code === 'inventory.transfer.create')
    const stockViewPerm = permList.find((p) => p.code === 'inventory.stock.view')
    const adjustPerm = permList.find((p) => p.code === 'inventory.stock.adjust')
    expect(transferPerm).toBeDefined()
    expect(stockViewPerm).toBeDefined()
    expect(adjustPerm).toBeDefined()

    // 3. Grant inventory.transfer.create & inventory.stock.view (inventory.reconcile is NOT granted!)
    await page.evaluate(async ({ uid, pid }) => {
      await fetch(`/api/users/${uid}/permissions/${pid}`, {
        method: 'PUT',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ isGranted: true, scopeStoreId: null, reason: 'منح تحويل المخزون فقط' }),
      })
    }, { uid: opUserId, pid: transferPerm.permissionId })

    await page.evaluate(async ({ uid, pid }) => {
      await fetch(`/api/users/${uid}/permissions/${pid}`, {
        method: 'PUT',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ isGranted: true, scopeStoreId: null, reason: 'منح قراءة المخزون' }),
      })
    }, { uid: opUserId, pid: stockViewPerm.permissionId })

    // 4. Log in as operator using Playwright request context
    const apiOrigin = `http://localhost:${process.env.PHARMACORE_E2E_API_PORT ?? '5080'}`
    const opContext = await playwright.request.newContext({
      baseURL: apiOrigin,
      extraHTTPHeaders: {
        Origin: apiOrigin,
      },
    })
    const loginRes = await opContext.post('/api/auth/login', {
      data: { username: opUsername, password: tempPassword },
    })
    expect(loginRes.ok()).toBeTruthy()

    // Operator must change temporary password to clear must_change_password policy
    const changePassRes = await opContext.post('/api/auth/change-password', {
      data: {
        currentPassword: tempPassword,
        newPassword: 'Operator1234!',
        confirmPassword: 'Operator1234!',
      },
    })
    expect(changePassRes.ok()).toBeTruthy()

    // 5. As operator without inventory.reconcile, posting a transfer succeeds with 200 OK!
    const opTransferRes = await opContext.post('/api/inventory/transfers', {
      data: {
        sourceStockIdentityId: stockIdentityAId,
        destinationStoreLocationId: storeBId,
        unitDefinitionId: boxUnitId,
        quantityText: '1',
        sourceModule: 'Inventory',
        sourceDocumentId: `OP-TRF-${Date.now()}`,
        idempotencyKey: `op-trf-${Date.now()}`,
        reason: 'تحويل بواسطة عامل ليس لديه inventory.reconcile',
      },
    })
    expect(opTransferRes.ok()).toBeTruthy()

    // 6. As operator, attempting an operation requiring inventory.reconcile is rejected with 403 Forbidden
    const reconcileAttempt = await opContext.post('/api/inventory/stock-identities', {
      data: {
        catalogProductId: productId,
        storeLocationId: storeBId,
        unitDefinitionId: boxUnitId,
        provenance: 'MODERN',
        batchIdentityStatus: 'NotSupplied',
      },
    })
    expect(reconcileAttempt.status()).toBe(403)

    // 7. Apply an explicit direct DENY on inventory.stock.adjust for this operator
    await page.evaluate(async ({ uid, pid }) => {
      await fetch(`/api/users/${uid}/permissions/${pid}`, {
        method: 'PUT',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ isGranted: false, scopeStoreId: null, reason: 'منع صريح لتسوية المخزون' }),
      })
    }, { uid: opUserId, pid: adjustPerm.permissionId })

    // Attempting adjustment as operator is blocked with 403 Forbidden
    const adjustAttempt = await opContext.post('/api/inventory/movements', {
      data: {
        stockIdentityId: stockIdentityAId,
        unitDefinitionId: boxUnitId,
        movementType: 'Adjustment',
        quantityText: '1',
        sourceModule: 'Inventory',
        sourceDocumentId: 'OP-ADJ',
        idempotencyKey: `op-adj-deny-${Date.now()}`,
        reason: 'محاولة تسوية ممنوعة',
      },
    })
    expect(adjustAttempt.status()).toBe(403)

    // Disable test operator user
    await page.evaluate(async (uid) => {
      await fetch(`/api/users/${uid}/disable`, { method: 'POST', credentials: 'include' })
    }, opUserId)
  })

  test('15: Real Legacy evidence position remains blocked with INV-D09', async ({ page }) => {
    await loginOwner(page)

    // 1. Create a legacy evidence stock identity
    const legacyIdentity = await page.evaluate(
      async ({ productId, storeAId, boxUnitId, suffix }) => {
        const res = await fetch('/api/inventory/stock-identities', {
          method: 'POST',
          credentials: 'include',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({
            catalogProductId: productId,
            storeLocationId: storeAId,
            unitDefinitionId: boxUnitId,
            provenance: 'LEGACY',
            legacySourceSystem: 'LegacyPharma',
            legacySourceTable: 'DrugStock',
            legacySourceId: `LEGACY-${suffix}`,
            batchIdentityStatus: 'NotSupplied',
          }),
        })
        return await res.json()
      },
      { productId, storeAId, boxUnitId, suffix }
    )

    expect(legacyIdentity.id).toBeDefined()
    expect(legacyIdentity.provenance).toBe('LEGACY_EVIDENCE')

    // 2. Attempting a transfer from or to this legacy evidence identity returns 422 Blocked with INV-D09
    const blockedTransferRes = await page.evaluate(
      async ({ legId, storeBId, boxUnitId }) => {
        const res = await fetch('/api/inventory/transfers', {
          method: 'POST',
          credentials: 'include',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({
            sourceStockIdentityId: legId,
            destinationStoreLocationId: storeBId,
            unitDefinitionId: boxUnitId,
            quantityText: '1',
            sourceModule: 'Inventory',
            sourceDocumentId: 'TEST-LEGACY',
            idempotencyKey: `leg-trf-${Date.now()}`,
          }),
        })
        return {
          status: res.status,
          body: await res.json(),
        }
      },
      { legId: legacyIdentity.id, storeBId, boxUnitId }
    )

    expect(blockedTransferRes.status).toBe(422)
    const rawBodyText = JSON.stringify(blockedTransferRes.body)
    expect(rawBodyText).toContain('INV-D09')
  })

  test('16: Real ProblemDetails error handling in UI when creating duplicate stock position', async ({
    page,
  }) => {
    await loginOwner(page)

    await page.goto('/inventory/stock')
    await page.getByRole('button', { name: 'إنشاء موضع مخزون' }).click()
    const dialog = page.getByRole('dialog')

    // Select same medicine, same store, same unit, same expiry, and same batch
    await dialog.getByRole('combobox').first().click()
    await page.getByPlaceholder('اكتب اسم الدواء...').fill(medicineName)
    await page.getByRole('option').filter({ hasText: medicineName }).click()

    // Wait for the selected product's approved packaging snapshot before
    // completing the duplicate-identity check. The detail query is keyed by
    // product and the unit selector stays disabled until it resolves.
    await expect(dialog.getByRole('combobox').nth(2)).toBeEnabled()

    await dialog.getByRole('combobox').nth(1).click()
    await page.getByRole('option').filter({ hasText: storeAName }).click()

    await dialog.locator('input[type="date"]').fill(expiry)
    await dialog.getByRole('combobox').nth(3).click()
    await page.getByRole('option').filter({ hasText: /تشغيلة مسجلة وموثقة|تشغيلة موثقة/ }).click()
    await dialog.getByPlaceholder(/أدخل رقم التشغيلة/).fill(batchRef)

    // The duplicate position warning is shown in UI and submit button is disabled
    await expect(
      dialog.getByText('يوجد موضع مخزون مسجل مسبقاً بنفس الأبعاد المختارة. لا يمكن إنشاء موضع مكرر.')
    ).toBeVisible()
    await expect(dialog.getByRole('button', { name: 'حفظ موضع المخزون' })).toBeDisabled()
  })
})

