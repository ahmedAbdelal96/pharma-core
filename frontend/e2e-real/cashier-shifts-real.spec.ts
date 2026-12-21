import { expect, test } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

test('owner opens, closes, reviews a variance, and hands a real cashier shift over without posting cash movements', async ({ page, request }) => {
  test.setTimeout(120_000)
  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)
  const fixture = await page.evaluate(async () => {
    const suffix = `${Date.now()}-${crypto.randomUUID().slice(0, 8)}`
    const api = async <T>(path: string, method = 'GET', body?: unknown): Promise<T> => {
      const response = await fetch(`/api${path}`, { method, credentials: 'include', headers: body === undefined ? undefined : { 'Content-Type': 'application/json' }, body: body === undefined ? undefined : JSON.stringify(body) })
      if (!response.ok) throw new Error(`${method} ${path} failed: ${response.status} ${await response.text()}`)
      return response.status === 204 ? undefined as T : await response.json() as T
    }
    const stores = await api<{ items: { id: string; isPrimary: boolean }[] }>('/inventory/stores?page=1&pageSize=100')
    let store = stores.items.find(item => item.isPrimary)
    if (!store) {
      const draft = await api<{ id: string; concurrencyToken: number }>('/inventory/stores', 'POST', { code: `SHIFT_${suffix}`, nameAr: `مخزن وردية اختبار ${suffix}` })
      store = await api<{ id: string; isPrimary: boolean }>(`/inventory/stores/${draft.id}/activate`, 'POST', { concurrencyToken: draft.concurrencyToken, reason: 'تجهيز اختبار ورديات معزول' })
    }
    const account = await api<{ id: string }>('/cash-financial/accounts', 'POST', { storeLocationId: store.id, type: 'CashDrawer', name: `درج وردية اختبار ${suffix}`, requireCashierShift: true })
    const roles = await api<{ id: string; code: string }[]>('/roles')
    const cashierRole = roles.find(role => role.code === 'CASHIER')
    if (!cashierRole) throw new Error('CASHIER role is unavailable in the isolated identity catalog.')
    const created = await api<{ user: { id: string; displayName: string }; temporaryPassword: string }>('/users', 'POST', { username: `shift_${suffix}`, displayName: `كاشير وردية ${suffix}`, roleIds: [cashierRole.id] })
    const permissions = await api<{ id: string; code: string }[]>('/roles/permissions')
    for (const code of ['cash.shift.open', 'cash.shift.close']) {
      const permission = permissions.find(item => item.code === code)
      if (!permission) throw new Error(`Permission ${code} is unavailable.`)
      await api(`/users/${created.user.id}/permissions/${permission.id}`, 'PUT', { isGranted: true, reason: 'صلاحية قبول معزولة لاختبار تسليم الوردية' })
    }
    return { storeId: store.id, accountId: account.id, accountName: `درج وردية اختبار ${suffix}`, cashierUserId: created.user.id, cashierName: created.user.displayName }
  })

  const movementsBefore = await page.evaluate(async (accountId) => {
    const response = await fetch(`/api/cash-financial/movements?accountId=${accountId}&page=1&pageSize=100`, { credentials: 'include' })
    if (!response.ok) throw new Error(`movement baseline failed: ${response.status}`)
    return (await response.json() as { totalCount: number }).totalCount
  }, fixture.accountId)
  await page.goto('/financial-shifts')
  await expect(page.getByRole('heading', { name: 'ورديات الكاشير' })).toBeVisible()
  await page.getByRole('combobox', { name: 'درج النقدية' }).click()
  await page.getByRole('option').filter({ hasText: fixture.accountName }).click()
  await page.getByLabel('النقدية المعدودة عند الفتح').fill('10.0000')
  await page.getByRole('button', { name: 'فتح وردية' }).click()
  await expect(page.getByRole('status')).toContainText('اتفتحت الوردية')
  const shiftCard = page.locator('div.rounded-xl.border.bg-card').filter({ hasText: fixture.accountName }).last()
  await expect(shiftCard).toContainText('مفتوحة')

  await shiftCard.getByLabel('النقدية المعدودة عند التقفيل').fill('9.0000')
  await shiftCard.getByLabel('سبب أو ملاحظة التقفيل').fill('فرق عد تجريبي موثق للمراجعة')
  await shiftCard.getByRole('button', { name: 'تقفيل الوردية' }).click()
  await expect(shiftCard).toContainText('تحتاج مراجعة فرق')
  await shiftCard.getByLabel('ملاحظة مراجعة الفرق').fill('تمت مراجعة العد وتوثيق الفرق دون تعديل رصيد الدرج')
  await shiftCard.getByRole('button', { name: 'تسجيل المراجعة' }).click()
  await expect(shiftCard).toContainText('اتراجعت')

  await page.getByRole('combobox', { name: 'درج النقدية' }).click()
  await page.getByRole('option').filter({ hasText: fixture.accountName }).click()
  await page.getByLabel('النقدية المعدودة عند الفتح').fill('7.0000')
  await page.getByRole('button', { name: 'فتح وردية' }).click()
  await expect(page.getByRole('status')).toContainText('اتفتحت الوردية')
  const openShiftCard = page.locator('div.rounded-xl.border.bg-card').filter({ hasText: fixture.accountName }).filter({ hasText: 'مفتوحة' }).last()
  await openShiftCard.getByLabel('النقدية المعدودة عند التقفيل').fill('7.0000')
  await openShiftCard.getByLabel('سبب أو ملاحظة التقفيل').fill('تسليم وردية على العد الفعلي')
  await openShiftCard.getByRole('combobox', { name: 'تسليم الوردية لكاشير' }).click()
  await page.getByRole('option').filter({ hasText: fixture.cashierName }).click()
  await openShiftCard.getByRole('button', { name: 'تسليم وفتح الوردية' }).click()
  await expect(page.getByRole('status')).toContainText('اتسلمت الوردية')

  const final = await page.evaluate(async (accountId) => {
    const [shiftsResponse, movementResponse] = await Promise.all([
      fetch(`/api/cash-financial/shifts?accountId=${accountId}`, { credentials: 'include' }),
      fetch(`/api/cash-financial/movements?accountId=${accountId}&page=1&pageSize=100`, { credentials: 'include' }),
    ])
    if (!shiftsResponse.ok || !movementResponse.ok) throw new Error('Final shift reconciliation request failed.')
    return {
      shifts: await shiftsResponse.json() as { cashierUserId: string; status: string; varianceText: string | null; reviewNote: string | null; handedOverToUserId: string | null }[],
      movementCount: (await movementResponse.json() as { totalCount: number }).totalCount,
    }
  }, fixture.accountId)
  expect(final.shifts).toEqual(expect.arrayContaining([
    expect.objectContaining({ status: 'Reviewed', varianceText: '-1', reviewNote: expect.stringContaining('دون تعديل') }),
    expect.objectContaining({ cashierUserId: fixture.cashierUserId, status: 'Open' }),
  ]))
  expect(final.movementCount).toBe(movementsBefore)
  await expect(page.getByText(fixture.cashierName, { exact: false }).last()).toBeVisible()
})
