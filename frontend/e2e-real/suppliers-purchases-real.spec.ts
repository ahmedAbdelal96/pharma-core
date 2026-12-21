import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test.describe.serial('Real Chromium Suppliers & Purchases Acceptance Suite', () => {
  test.beforeAll(async ({ request }) => {
    await assertDisposableDatabasePreflight(request)
  })

  const suffix = Date.now()
  let storeId: string
  let approvedProductId: string
  let boxUnitId: string
  let supplierId: string
  let purchaseId: string

  const supplierCode = `SUP_${suffix}`
  const supplierNameAr = `شركة الأدوية المتطورة ${suffix}`
  const supplierNameEn = `Advanced Pharma Dist ${suffix}`
  const approvedMedName = `دواء معتمد العبوات ${suffix}`
  const unapprovedMedName = `دواء بدون عبوات ${suffix}`
  const invoiceNumber = `INV-${suffix}`
  const batchRef = `BATCH-${suffix}`
  const expiryDate = '2028-11-30'

  test('0: Seed disposable store and catalog medicines via real API', async ({ page }) => {
    await loginOwner(page)

    const seeded = await page.evaluate(
      async ({ suffix, approvedMedName, unapprovedMedName }) => {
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

        // 1. Create and activate a real store
        const storeDraft = await post<{ id: string; concurrencyToken: number }>('/api/inventory/stores', {
          code: `STR_P_${suffix}`,
          nameAr: `مخزن توريدات واقعي ${suffix}`,
        })
        const store = await post<{ id: string }>(`/api/inventory/stores/${storeDraft.id}/activate`, {
          concurrencyToken: storeDraft.concurrencyToken,
          reason: 'تفعيل مخزن التوريدات للاختبار الفعلي',
        })

        // 2. Units: Box and Strip
        const [box, strip] = await Promise.all([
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
        ])

        // 3. Approved Product (1 box = 3 strips; box is purchasable, strip is not purchasable)
        const appProd = await post<{ id: string }>('/api/products', {
          nameAr: approvedMedName,
          nameEn: `Approved Med ${suffix}`,
          identifiers: [{ kind: 'ProductCode', rawValue: `CODE_${suffix}` }],
        })
        const pkg = await post<{ id: string; concurrencyToken: number }>(
          `/api/products/${appProd.id}/packaging`,
          {
            levels: [
              { levelOrder: 1, unitDefinitionId: box.id, unitsPerReferenceUnit: '1', sellable: true, purchasable: true },
              { levelOrder: 2, unitDefinitionId: strip.id, unitsPerReferenceUnit: '3', sellable: true, purchasable: false },
            ],
            notes: 'تعريف عبوة معتمد لاختبار المشتريات الحقيقي',
          }
        )
        await post(`/api/products/${appProd.id}/packaging/${pkg.id}/approve`, {
          concurrencyToken: pkg.concurrencyToken,
          reason: 'اعتماد رسمي للعبوة',
        })

        // 4. Unapproved Product (no approved packaging)
        const unappProd = await post<{ id: string }>('/api/products', {
          nameAr: unapprovedMedName,
          nameEn: `Unapproved Med ${suffix}`,
          identifiers: [{ kind: 'ProductCode', rawValue: `NO_PKG_${suffix}` }],
        })

        return {
          storeId: store.id,
          boxUnitId: box.id,
          stripUnitId: strip.id,
          approvedProductId: appProd.id,
          unapprovedProductId: unappProd.id,
        }
      },
      { suffix, approvedMedName, unapprovedMedName }
    )

    storeId = seeded.storeId
    boxUnitId = seeded.boxUnitId
    approvedProductId = seeded.approvedProductId

    expect(storeId).toBeDefined()
    expect(approvedProductId).toBeDefined()
  })

  test('1-4: Create, list, search and edit supplier with lifecycle transitions', async ({ page }) => {
    await loginOwner(page)

    // 1. Navigate to suppliers list
    await page.goto('/suppliers')
    await expect(page.getByRole('heading', { name: 'شركات التوزيع والموردين' })).toBeVisible()

    // 2. Open Create Supplier dialog
    await page.getByRole('button', { name: /إضافة شركة توزيع جديدة/ }).click()
    const createDialog = page.getByRole('dialog')
    await expect(createDialog.getByText('إضافة شركة توزيع / مورد جديد')).toBeVisible()

    await createDialog.locator('input').nth(0).fill(supplierCode)
    await createDialog.locator('input').nth(1).fill(supplierNameAr)
    await createDialog.locator('input').nth(2).fill(supplierNameEn)
    await createDialog.locator('input').nth(3).fill('01099998888')
    await createDialog.locator('input').nth(4).fill('القاهرة - التجمع الخامس')
    await createDialog.getByRole('button', { name: 'إضافة المورد' }).click()
    await expect(createDialog).toBeHidden()

    // 3. Search for supplier in list
    await page.getByPlaceholder(/بحث بكود المورد أو اسم الشركة/).fill(supplierCode)
    const supplierRow = page.locator('tr').filter({ hasText: supplierCode })
    await expect(supplierRow).toBeVisible()
    await expect(supplierRow.getByText('معتمد للتوريد')).toBeVisible()

    // 4. Navigate to supplier detail
    await supplierRow.getByText(supplierNameAr).click()
    await expect(page).toHaveURL(new RegExp('/suppliers/[0-9a-f-]+'))
    await expect(page.getByRole('heading', { name: supplierNameAr })).toBeVisible()

    // Extract supplierId
    const currentUrl = page.url()
    supplierId = currentUrl.split('/suppliers/')[1].split('?')[0].split('/')[0]
    expect(supplierId).toBeDefined()

    // 5. Edit supplier contact
    await page.getByRole('button', { name: /تعديل بيانات المورد/ }).click()
    const editDialog = page.getByRole('dialog')
    await editDialog.locator('input').nth(3).fill('01122223333')
    await editDialog.getByRole('button', { name: 'حفظ التعديلات' }).click()
    await expect(editDialog).toBeHidden()
    await expect(page.getByText('01122223333')).toBeVisible()

    // 6. Test Lifecycle: Active -> Inactive -> Blocked -> Active
    await page.getByRole('button', { name: /تعديل بيانات المورد/ }).click()
    await editDialog.locator('select').selectOption('Inactive')
    await editDialog.getByRole('button', { name: 'حفظ التعديلات' }).click()
    await expect(editDialog).toBeHidden()
    await expect(page.getByText('غير نشط')).toBeVisible()

    await page.getByRole('button', { name: /تعديل بيانات المورد/ }).click()
    await editDialog.locator('select').selectOption('Blocked')
    await editDialog.getByRole('button', { name: 'حفظ التعديلات' }).click()
    await expect(editDialog).toBeHidden()
    await expect(page.getByText('محظور')).toBeVisible()

    await page.getByRole('button', { name: /تعديل بيانات المورد/ }).click()
    await editDialog.locator('select').selectOption('Active')
    await editDialog.getByRole('button', { name: 'حفظ التعديلات' }).click()
    await expect(editDialog).toBeHidden()
    await expect(page.getByText('معتمد للتوريد والتعامل')).toBeVisible()
  })

  test('5: Link supplier to medicine with catalog price and code', async ({ page }) => {
    await loginOwner(page)
    await page.goto(`/suppliers/${supplierId}`)

    await page.getByRole('button', { name: /ربط صنف بالمورد/ }).click()
    const assocDialog = page.getByRole('dialog')
    await expect(assocDialog.getByText('ربط صنف بقائمة أصناف المورد')).toBeVisible()

    // Select approved medicine
    await assocDialog.locator('select').selectOption(approvedProductId)
    await assocDialog.locator('input').nth(0).fill(`DIST-${suffix}`)
    await assocDialog.locator('input').nth(1).fill('95.50')
    await assocDialog.locator('input').nth(2).fill('توريد مباشر بخصم نقدي')
    await assocDialog.getByRole('button', { name: 'ربط الصنف' }).click()
    await expect(assocDialog).toBeHidden()

    await expect(page.getByText(`DIST-${suffix}`)).toBeVisible()
    await expect(page.getByText('95.50 ج.م')).toBeVisible()
  })

  test('6-11: PUR-D04 packaging enforcement, live search & exact decimal line calculation in Purchase Form', async ({ page }) => {
    await loginOwner(page)
    await page.goto('/purchases/new')
    await expect(page.getByRole('heading', { name: 'تسجيل فاتورة مشتريات جديدة' })).toBeVisible()

    // 1. Select supplier
    await page.locator('select').first().selectOption(supplierId)

    // 2. Enter supplier invoice number
    await page.getByPlaceholder(/INV-98234/).fill(invoiceNumber)

    // 3. Select store
    await page.locator('select').nth(1).selectOption(storeId)

    // 4. Test PUR-D04: Select unapproved medicine
    await page.getByText('ابحث بالاسم أو الباركود...').click()
    const searchInput = page.getByPlaceholder('اكتب اسم الدواء أو الباركود...')
    await searchInput.fill(unapprovedMedName)
    await page.getByRole('option', { name: new RegExp(unapprovedMedName) }).click()

    // Verify PUR-D04 warning is displayed and insertion button is disabled
    await expect(page.getByText(/PUR-D04.*هذا الصنف لا يمتلك تعريف عبوات مسجل/)).toBeVisible()
    await expect(page.getByRole('button', { name: /إدراج السطر/ })).toBeDisabled()

    // 5. Select approved medicine via Combobox
    await page.getByRole('button', { name: 'مسح الاختيار' }).click()
    await page.getByText('ابحث بالاسم أو الباركود...').click()
    await searchInput.fill(approvedMedName)
    await page.getByRole('option', { name: new RegExp(approvedMedName) }).click()

    // Verify approved packaging badge & only purchasable unit ('علبة') is available
    await expect(page.getByText(/تعريف العبوات معتمد/)).toBeVisible()
    const unitSelect = page.locator('select').nth(2)
    await expect(unitSelect).toBeEnabled()
    const unitOptions = await unitSelect.locator('option').allTextContents()
    expect(unitOptions.some((o) => o.includes('علبة'))).toBeTruthy()
    expect(unitOptions.some((o) => o.includes('شريط'))).toBeFalsy() // strip is not purchasable

    // 6. Enter exact decimal/fractional quantity, bonus, and unit price
    await page.getByPlaceholder('مثال: 5 أو 0.5').fill('10')
    await page.getByPlaceholder('0 (بونص)').fill('1')
    await page.getByPlaceholder('0.00').fill('100.00')
    await page.locator('input[type="date"]').nth(1).fill(expiryDate)
    await page.getByPlaceholder(/BN-2026-X/).fill(batchRef)

    // Insert line
    await page.getByRole('button', { name: /إدراج السطر/ }).click()

    // Verify line inserted in table with exact calculation: 10 * 100 = 1000.00 EGP
    await expect(page.getByRole('cell', { name: approvedMedName })).toBeVisible()
    await expect(page.getByRole('cell', { name: /1,?000\.00/ })).toBeVisible()
    await expect(page.getByText(/الإجمالي التقديري المؤقت/).first()).toBeVisible()

    // 7. Save purchase invoice as Draft
    await page.getByRole('button', { name: /حفظ الفاتورة كمسودة/ }).click()
    await expect(page).toHaveURL(new RegExp('/purchases/[0-9a-f-]+'))

    // Extract purchaseId
    purchaseId = page.url().split('/purchases/')[1].split('?')[0].split('/')[0]
    expect(purchaseId).toBeDefined()
  })

  test('12-15: Workflow transitions: Draft -> Review (قيد المراجعة) -> Approved (معتمدة)', async ({ page }) => {
    await loginOwner(page)
    await page.goto(`/purchases/${purchaseId}`)

    // 1. Initial status is Draft
    await expect(page.getByText('مسودة', { exact: true })).toBeVisible()

    // 2. Submit for review -> status transitions to Review
    await page.getByRole('button', { name: /إرسال للمراجعة/ }).click()
    await expect(page.getByText('قيد المراجعة')).toBeVisible()

    // 3. Approve invoice -> status transitions to Approved
    await page.getByRole('button', { name: /اعتماد الفاتورة/ }).click()
    await expect(page.getByText('معتمدة - جاهزة للاستلام')).toBeVisible()

    // 4. Goods receipt action is now visible and active
    await expect(page.getByRole('button', { name: /استلام البضاعة بالمخزن/ })).toBeVisible()
  })

  test('16-19: Goods receiving: scoped stock identity creation, partial receipt and full receipt', async ({ page }) => {
    await loginOwner(page)
    await page.goto(`/purchases/${purchaseId}`)

    // 1. Open Goods Receipt Dialog
    await page.getByRole('button', { name: /استلام البضاعة بالمخزن/ }).click()
    const receiptDialog = page.getByRole('dialog')
    await expect(receiptDialog.getByText(/استلام بضاعة وترحيل للمخزن/)).toBeVisible()

    // 2. Click "جديد" to create scoped stock identity via POST /api/purchases/{id}/stock-identities
    await receiptDialog.getByRole('button', { name: 'جديد' }).click()
    await receiptDialog.locator('input[type="date"]').fill(expiryDate)
    await receiptDialog.getByPlaceholder(/BN-2026-X/).fill(batchRef)
    await receiptDialog.getByRole('button', { name: 'تثبيت موضع المخزون' }).click()

    // Stock identity is now created and auto-selected
    await expect(receiptDialog.locator('select[required]')).toHaveValue(/.+/)

    // 3. Partial Receipt: receive 4 out of 10
    const qtyInput = receiptDialog.getByRole('textbox', { name: 'الكمية المستلمة الآن في هذا المحضر' })
    await qtyInput.fill('4')
    await receiptDialog.getByRole('button', { name: 'تأكيد وترحيل محضر الاستلام للمخزون' }).click()

    // Verify partial receipt status
    await expect(page.getByText('استلام جزئي بالمخزن')).toBeVisible()
    await expect(page.getByRole('cell', { name: '6', exact: true })).toBeVisible()

    // 4. Second Receipt: receive remaining 6
    await page.getByRole('button', { name: /استلام البضاعة بالمخزن/ }).click()
    await expect(receiptDialog).toBeVisible()
    const qtyInput2 = receiptDialog.getByRole('textbox', { name: 'الكمية المستلمة الآن في هذا المحضر' })
    await qtyInput2.fill('6')
    await receiptDialog.getByRole('button', { name: 'تأكيد وترحيل محضر الاستلام للمخزون' }).click()

    // Verify full receipt status
    await expect(page.getByText('استلام مكتمل بالمخزن')).toBeVisible()
    await expect(page.getByRole('cell', { name: '0', exact: true })).toBeVisible()
  })

  test('supplier settlement from the financial operations screen reduces the received payable exactly once', async ({ page }) => {
    await loginOwner(page)
    const cashAccount = await page.evaluate(async (storeLocationId) => {
      const create = async <T>(path: string, body: unknown): Promise<T> => {
        const response = await fetch(`/api${path}`, { method: 'POST', credentials: 'include', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(body) })
        if (!response.ok) throw new Error(`${path} returned ${response.status}: ${await response.text()}`)
        return response.json() as Promise<T>
      }
      const account = await create<{ id: string; name: string }>('/cash-financial/accounts', { storeLocationId, type: 'CashDrawer', name: `درج سداد المورد ${Date.now()}`, isDefault: true })
      await create('/cash-financial/movements', { accountId: account.id, operation: 'Deposit', amountText: '100', reason: 'تمويل درج الاختبار المعزول', idempotencyKey: `supplier-funding-${crypto.randomUUID()}` })
      return account
    }, storeId)
    const before = await page.evaluate(async (id) => {
      const response = await fetch(`/api/cash-financial/suppliers/${id}/statement`, { credentials: 'include' })
      if (!response.ok) throw new Error(`Supplier statement returned ${response.status}`)
      return await response.json() as { totalDueText: string }
    }, supplierId)
    expect(Number(before.totalDueText)).toBeGreaterThan(10)

    await page.goto('/financial-operations')
    await page.getByRole('button', { name: 'دفعة مورد' }).click()
    await page.getByRole('combobox', { name: 'المورد' }).click()
    await page.getByRole('option', { name: new RegExp(supplierNameAr) }).click()
    await page.getByRole('combobox', { name: 'حساب الاستلام / الصرف' }).click()
    await page.getByRole('option', { name: cashAccount.name }).click()
    await page.getByLabel('المبلغ بالجنيه').fill('10')
    await page.getByRole('button', { name: 'تسجيل الدفعة' }).click()
    await expect(page.getByRole('status')).toContainText('تم تسجيل دفعة المورد')

    const after = await page.evaluate(async (id) => {
      const response = await fetch(`/api/cash-financial/suppliers/${id}/statement`, { credentials: 'include' })
      if (!response.ok) throw new Error(`Supplier statement returned ${response.status}`)
      return await response.json() as { totalDueText: string }
    }, supplierId)
    expect(Number(after.totalDueText)).toBeCloseTo(Number(before.totalDueText) - 10, 4)
    const movements = await page.evaluate(async (accountId) => {
      const response = await fetch(`/api/cash-financial/movements?accountId=${accountId}&page=1&pageSize=25`, { credentials: 'include' })
      if (!response.ok) throw new Error(`Supplier movements returned ${response.status}`)
      return await response.json() as { items: { amountText: string; movementType: string }[] }
    }, cashAccount.id)
    expect(movements.items.filter((row) => row.movementType === 'SupplierPayment' && row.amountText === '-10')).toHaveLength(1)
  })

  test('20-22: Purchase return: returnable limit enforcement and return submission', async ({ page }) => {
    await loginOwner(page)
    await page.goto(`/purchases/${purchaseId}`)

    // 1. Open Purchase Return Dialog
    await page.getByRole('button', { name: /تسجيل مرتجع مشتريات/ }).click()
    const returnDialog = page.getByRole('dialog')
    await expect(returnDialog.getByText('تسجيل مرتجع مشتريات لشركة التوزيع')).toBeVisible()

    // 2. Verify selected receipt line shows returnable quantity
    await expect(returnDialog.getByText(/أقصى كمية مسموح بإرجاعها/)).toBeVisible()

    // 3. Attempt to return quantity exceeding returnable limit (e.g. 50 boxes)
    await returnDialog.getByPlaceholder(/أقصى كمية/).fill('50')
    await returnDialog.getByPlaceholder(/مثال: عبوة تالفة/).fill('تلف جزئي')
    await returnDialog.getByRole('button', { name: /تأكيد إرجاع البضاعة للمورد/ }).click()

    // Error banner prevents submission
    await expect(returnDialog.getByText(/تتجاوز الكمية المتاحة للإرجاع/)).toBeVisible()

    // 4. Submit valid return quantity (2 boxes)
    await returnDialog.getByPlaceholder(/أقصى كمية/).fill('2')
    await returnDialog.getByRole('button', { name: /تأكيد إرجاع البضاعة للمورد/ }).click()

    // Verify return registered in returns history
    await expect(page.getByText('سجل مرتجعات المشتريات المعتمدة')).toBeVisible()
  })

  test('23-24: Cancel draft purchase with reason', async ({ page }) => {
    await loginOwner(page)

    // 1. Create a quick draft purchase to test cancellation
    const draft = await page.evaluate(
      async ({ supplierId, storeId, approvedProductId, boxUnitId, suffix }) => {
        const res = await fetch('/api/purchases', {
          method: 'POST',
          credentials: 'include',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({
            supplierId,
            storeLocationId: storeId,
            invoiceNumber: `INV-CANCEL-${suffix}`,
            invoiceDate: '2026-11-24',
            idempotencyKey: `cancel-test-${suffix}`,
            lines: [
              {
                catalogProductId: approvedProductId,
                unitDefinitionId: boxUnitId,
                quantityText: '5',
                unitCost: 50,
              },
            ],
          }),
        })
        return (await res.json()) as { id: string }
      },
      { supplierId, storeId, approvedProductId, boxUnitId, suffix }
    )

    await page.goto(`/purchases/${draft.id}`)
    await expect(page.getByText('مسودة', { exact: true })).toBeVisible()

    // 2. Open Cancel dialog
    await page.getByRole('button', { name: /إلغاء الفاتورة/ }).click()
    const cancelDialog = page.getByRole('dialog')
    await expect(cancelDialog.getByText('إلغاء فاتورة الشراء')).toBeVisible()

    await cancelDialog.locator('input').fill('إلغاء الفاتورة لخطأ في تسعير المورد')
    await cancelDialog.getByRole('button', { name: 'تأكيد إلغاء الفاتورة' }).click()

    // Verify cancelled state
    await expect(page.getByText('ملغاة')).toBeVisible()
  })

  test('9: Top Mega Nav permission-aware navigation & inventory expiry link parity', async ({ page }) => {
    await loginOwner(page)

    await page.goto('/')

    // 1. Verify Purchases & Suppliers top menu on hover
    const purchasesMenuBtn = page.getByRole('button', { name: 'المشتريات' })
    await expect(purchasesMenuBtn).toBeVisible()
    await purchasesMenuBtn.hover()

    const purchasesLink = page.getByRole('link', { name: /فواتير المشتريات/ }).first()
    await expect(purchasesLink).toBeVisible()
    const suppliersLink = page.getByRole('link', { name: /الموردون وشركات التوزيع/ })
    await expect(suppliersLink).toBeVisible()

    // Navigate to suppliers from top nav
    await suppliersLink.click()
    await expect(page).toHaveURL(/\/suppliers$/)

    // 2. Verify Inventory expiry path parity (/inventory/expiry) on hover
    const inventoryMenuBtn = page.getByRole('button', { name: 'المخزون' })
    await expect(inventoryMenuBtn).toBeVisible()
    await inventoryMenuBtn.hover()

    const expiryLink = page.getByRole('link', { name: /الصلاحية والتشغيلات/ })
    await expect(expiryLink).toBeVisible()
    await expiryLink.click()
    await expect(page).toHaveURL(/\/inventory\/expiry$/)
  })
})
