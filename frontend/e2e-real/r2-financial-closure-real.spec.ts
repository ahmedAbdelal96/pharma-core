import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test('owner posts and reverses an expense in the real financial screen on desktop and mobile', async ({ page, request }, testInfo) => {
  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)
  await page.evaluate(async () => {
    const api = async <T>(path: string, body?: unknown): Promise<T> => {
      const response = await fetch(`/api${path}`, {
        method: body === undefined ? 'GET' : 'POST',
        credentials: 'include',
        headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
        body: body === undefined ? undefined : JSON.stringify(body),
      })
      if (!response.ok) throw new Error(`R2 browser fixture ${path} failed with ${response.status}: ${await response.text()}`)
      return response.json() as Promise<T>
    }
    const stores = await api<{ items: { id: string; isPrimary: boolean; lifecycle: string; concurrencyToken: number }[] }>('/inventory/stores?page=1&pageSize=100')
    let store = stores.items.find((candidate) => candidate.isPrimary && candidate.lifecycle === 'Active')
    if (!store) {
      const suffix = `${Date.now()}`
      store = await api('/inventory/stores', { code: `R2-CASH-${suffix}`, nameAr: `فرع اختبار مالي ${suffix}` })
      store = await api(`/inventory/stores/${store.id}/activate`, { concurrencyToken: store.concurrencyToken, reason: 'تفعيل فرع اختبار مالي معزول' })
      store = await api(`/inventory/stores/${store.id}/set-primary`, { concurrencyToken: store.concurrencyToken, reason: 'تجهيز اختبار مالي معزول' })
    }
    const accounts = await api<{ items: { isDefault: boolean; type: string; isActive: boolean }[] }>(`/cash-financial/accounts?storeLocationId=${store.id}&page=1&pageSize=100`)
    if (!accounts.items.some((account) => account.type === 'CashDrawer' && account.isDefault && account.isActive)) {
      await api('/cash-financial/accounts', { storeLocationId: store.id, type: 'CashDrawer', name: 'درج اختبار R2', isDefault: true })
    }
  })
  await page.setViewportSize({ width: 1440, height: 950 })
  await page.goto('/financial-documents')
  await expect(page.getByRole('heading', { name: 'المصروفات والإيرادات' })).toBeVisible()
  const businessDate = await page.evaluate(async () => {
    const response = await fetch('/api/platform/business-time')
    const result = await response.json() as { businessDate: string }
    return result.businessDate
  })
  await page.getByRole('button', { name: 'التصنيفات' }).click()
  await page.getByRole('button', { name: 'تصنيف جديد' }).click()
  const categoryDialog = page.getByRole('dialog')
  const categoryName = `مصروف اختبار المتصفح ${Date.now()}`
  await categoryDialog.getByLabel('الكود').fill(`R2_BROWSER_${Date.now()}`)
  await categoryDialog.getByLabel('الاسم').fill(categoryName)
  await categoryDialog.getByRole('button', { name: 'حفظ التصنيف' }).click()
  await expect(page.getByText(categoryName)).toBeVisible()
  await page.getByRole('button', { name: 'المصروفات والإيرادات' }).click()
  await page.getByRole('button', { name: 'مصروف جديد' }).click()
  const dialog = page.getByRole('dialog')
  await expect(dialog.getByRole('heading', { name: 'تسجيل مصروف' })).toBeVisible()

  const combos = dialog.getByRole('combobox')
  await combos.nth(0).click()
  await page.getByRole('option', { name: categoryName }).click()
  await combos.nth(1).click()
  await page.getByRole('option').first().click()
  await dialog.getByLabel('تاريخ الحركة').fill(businessDate)
  await dialog.getByLabel('المبلغ بالجنيه').fill('12.75')
  const description = `مصروف تحقق R2 ${Date.now()}`
  await dialog.getByLabel('البيان').fill(description)
  await dialog.getByRole('button', { name: 'حفظ كمسودة' }).click()
  const row = page.locator('tr').filter({ hasText: description })
  await expect(row).toBeVisible()
  await row.getByRole('button', { name: 'ترحيل' }).click()
  await expect(row.getByText('مرحل')).toBeVisible()
  await row.getByRole('button', { name: 'عكس' }).click()
  const reverseDialog = page.getByRole('dialog')
  await reverseDialog.getByLabel('سبب العكس').fill('عكس موثق ضمن اختبار المتصفح')
  await reverseDialog.getByRole('button', { name: 'تأكيد العكس' }).click()
  await expect(row.getByText('معكوس')).toBeVisible()

  await page.setViewportSize({ width: 390, height: 844 })
  await page.reload()
  await expect(page.getByText(description).last()).toBeVisible()
  const overflow = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth)
  expect(overflow).toBe(false)
  await page.screenshot({ path: testInfo.outputPath('r2-expense-mobile.png'), fullPage: true })

  const body = await page.evaluate(async (search) => {
    const response = await fetch(`/api/cash-financial/documents?search=${encodeURIComponent(search)}&page=1&pageSize=10`)
    if (!response.ok) throw new Error(`Financial document verification returned ${response.status}`)
    return await response.json() as { items: { status: string; amountText: string; reversalReason?: string }[] }
  }, description)
  expect(body.items).toHaveLength(1)
  expect(body.items[0]?.status).toBe('Reversed')
  expect(body.items[0]?.amountText).toBe('12.75')
})

test('owner records other income and an account transfer through the financial operations screen', async ({ page, request }) => {
  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)
  const fixture = await page.evaluate(async () => {
    const api = async <T>(path: string, body?: unknown): Promise<T> => {
      const response = await fetch(`/api${path}`, {
        method: body === undefined ? 'GET' : 'POST',
        credentials: 'include',
        headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
        body: body === undefined ? undefined : JSON.stringify(body),
      })
      if (!response.ok) throw new Error(`R2 movement fixture ${path} failed with ${response.status}: ${await response.text()}`)
      return response.json() as Promise<T>
    }
    const stores = await api<{ items: { id: string; isPrimary: boolean; lifecycle: string; concurrencyToken: number }[] }>('/inventory/stores?page=1&pageSize=100')
    let store = stores.items.find((candidate) => candidate.isPrimary && candidate.lifecycle === 'Active')
    if (!store) {
      const suffix = `${Date.now()}`
      store = await api('/inventory/stores', { code: `R2-MOV-${suffix}`, nameAr: `فرع حركة مالية ${suffix}` })
      store = await api(`/inventory/stores/${store.id}/activate`, { concurrencyToken: store.concurrencyToken, reason: 'تفعيل فرع اختبار الحركة' })
      store = await api(`/inventory/stores/${store.id}/set-primary`, { concurrencyToken: store.concurrencyToken, reason: 'تجهيز اختبار الحركة المالية' })
    }
    const accounts = await api<{ items: { id: string; isDefault: boolean; type: string; isActive: boolean; name: string }[] }>(`/cash-financial/accounts?storeLocationId=${store.id}&page=1&pageSize=100`)
    let cash = accounts.items.find((account) => account.type === 'CashDrawer' && account.isDefault && account.isActive)
    if (!cash) cash = await api<{ id: string; name: string }>('/cash-financial/accounts', { storeLocationId: store.id, type: 'CashDrawer', name: 'درج اختبار الحركات', isDefault: true })
    const destinationAccountName = `محفظة اختبار ${Date.now()}`
    const destination = await api<{ id: string }>('/cash-financial/accounts', { storeLocationId: store.id, type: 'Wallet', name: destinationAccountName })
    return { cashAccountId: cash.id, cashAccountName: cash.name, destinationAccountId: destination.id, destinationAccountName }
  })

  const incomeCategoryName = `إيراد اختبار ${Date.now()}`
  const incomeDescription = `إيراد اختبار R2 ${Date.now()}`
  const transferReason = `تحويل داخلي اختبار R2 ${Date.now()}`
  await page.evaluate(async ({ name }) => {
    const response = await fetch('/api/cash-financial/categories', {
      method: 'POST',
      credentials: 'include',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ kind: 'OtherIncome', code: `R2_INCOME_${Date.now()}`, nameAr: name, isOperatingResult: true, sortOrder: 0 }),
    })
    if (!response.ok) throw new Error(`Income category fixture failed with ${response.status}: ${await response.text()}`)
  }, { name: incomeCategoryName })
  await page.goto('/financial-documents')
  await expect(page.getByRole('heading', { name: 'المصروفات والإيرادات' })).toBeVisible()
  await page.getByRole('combobox', { name: 'نوع المستند' }).click()
  await page.getByRole('option', { name: 'إيراد آخر' }).click()
  await page.getByRole('button', { name: 'إيراد آخر جديد' }).click()
  const incomeDialog = page.getByRole('dialog')
  await incomeDialog.getByRole('combobox', { name: 'التصنيف' }).click()
  await page.getByRole('option', { name: incomeCategoryName }).click()
  await incomeDialog.getByRole('combobox', { name: 'الحساب' }).click()
  await page.getByRole('option', { name: fixture.cashAccountName }).click()
  const businessDate = await page.evaluate(async () => {
    const response = await fetch('/api/platform/business-time')
    return (await response.json() as { businessDate: string }).businessDate
  })
  await incomeDialog.getByLabel('تاريخ الحركة').fill(businessDate)
  await incomeDialog.getByLabel('المبلغ بالجنيه').fill('22.40')
  await incomeDialog.getByLabel('البيان').fill(incomeDescription)
  await incomeDialog.getByRole('button', { name: 'حفظ كمسودة' }).click()
  const incomeRow = page.locator('tr').filter({ hasText: incomeDescription })
  await expect(incomeRow).toBeVisible()
  await incomeRow.getByRole('button', { name: 'ترحيل' }).click()
  await expect(incomeRow.getByText('مرحل')).toBeVisible()

  await page.goto('/financial-operations')
  await expect(page.getByRole('heading', { name: 'الخزنة والحسابات' })).toBeVisible()
  await page.getByRole('combobox', { name: 'نوع الحركة' }).click()
  await page.getByRole('option', { name: 'تحويل بين الحسابات' }).click()
  await page.getByRole('combobox', { name: 'الحساب', exact: true }).click()
  await page.getByRole('option', { name: fixture.cashAccountName }).click()
  await page.getByRole('combobox', { name: 'حساب الوجهة' }).click()
  await page.getByRole('option').filter({ hasText: fixture.destinationAccountName }).click()
  await page.getByLabel('المبلغ بالجنيه').fill('5.40')
  await page.getByLabel('البيان / السبب').fill(transferReason)
  await page.getByRole('button', { name: 'تسجيل الحركة' }).click()
  await expect(page.getByRole('status')).toContainText('تم تسجيل الحركة')

  const movements = await page.evaluate(async (accountId) => {
    const response = await fetch(`/api/cash-financial/movements?accountId=${accountId}&page=1&pageSize=50`, { credentials: 'include' })
    if (!response.ok) throw new Error(`Movement reconciliation returned ${response.status}`)
    return await response.json() as { items: { amountText: string; movementType: string; reason?: string | null; transferGroupId?: string | null }[] }
  }, fixture.cashAccountId)
  expect(movements.items.some((item) => /^22\.4(?:0*)?$/.test(item.amountText) && item.movementType === 'OtherIncome' && item.reason === incomeDescription)).toBeTruthy()
  const transfer = movements.items.filter((item) => item.movementType === 'InternalTransfer' && item.reason === transferReason)
  expect(transfer).toHaveLength(1)
  expect(transfer[0]?.amountText).toMatch(/^-5\.4(?:0*)?$/)
  expect(transfer[0]?.transferGroupId).toBeTruthy()
})
