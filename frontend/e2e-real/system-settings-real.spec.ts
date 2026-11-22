import { expect, test } from '@playwright/test'

test('real Chromium configures Settings through the API and PostgreSQL', async ({ page }) => {
  await page.goto('/login')
  await page.locator('input[autocomplete="username"]').fill('owner')
  await page.locator('input[autocomplete="current-password"]').fill('Owner1234!')
  await page.getByRole('button', { name: /تسجيل الدخول للمنظومة/ }).click()
  await expect(page).toHaveURL(/\/identity\/me\/password$/)

  await page.locator('input[autocomplete="current-password"]').fill('Owner1234!')
  await page.locator('input[autocomplete="new-password"]').nth(0).fill('Owner1234!New')
  await page.locator('input[autocomplete="new-password"]').nth(1).fill('Owner1234!New')
  await page.getByRole('button', { name: 'حفظ واعتماد كلمة المرور' }).click()
  await expect(page).toHaveURL(/\/platform$/)

  await page.goto('/settings/profile')
  await page.getByLabel('اسم الصيدلية بالعربي').fill('صيدلية الاختبار الواقعية')
  await page.getByRole('button', { name: 'حفظ البيانات' }).click()
  await expect(page.getByText('تم حفظ بيانات الصيدلية.')).toBeVisible()
  await page.reload()
  await expect(page.getByLabel('اسم الصيدلية بالعربي')).toHaveValue('صيدلية الاختبار الواقعية')

  await page.goto('/settings/printing')
  await page.getByLabel('اسم الصيدلية على الفاتورة').fill('صيدلية الاختبار الواقعية')
  await page.getByLabel('رأس الفاتورة').fill('أهلاً بكم')
  await page.getByLabel('ذيل الفاتورة').fill('شكراً لزيارتكم')
  await page.getByRole('button', { name: 'حفظ إعدادات الطباعة' }).click()
  await expect(page.getByText('تم حفظ إعدادات الطباعة.')).toBeVisible()
  await page.reload()
  await expect(page.getByLabel('رأس الفاتورة')).toHaveValue('أهلاً بكم')
  await page.getByRole('button', { name: 'معاينة الفاتورة' }).click()
  await expect(page.getByRole('dialog')).toContainText('عينة فاتورة')
  await page.getByRole('button', { name: 'إغلاق' }).click()
  await page.getByRole('button', { name: 'طلب طباعة تجريبية' }).click()
  const receipt = page.frameLocator('iframe[data-print-document]')
  await expect(receipt.locator('[data-printable-kind="receipt"]')).toBeVisible()
  await expect(receipt.locator('[aria-label="أقسام إعدادات النظام"]')).toHaveCount(0)

  await page.goto('/settings/barcode')
  await page.getByLabel('اسم الصيدلية على الليبل').fill('صيدلية الاختبار الواقعية')
  await page.getByRole('button', { name: 'حفظ إعدادات الليبل' }).click()
  await expect(page.getByText('تم حفظ إعدادات الليبل.')).toBeVisible()
  await expect(page.locator('[data-symbology="CODE128"]')).toBeVisible()
  await page.getByRole('button', { name: 'طلب طباعة الليبل' }).click()
  const label = page.frameLocator('iframe[data-print-document]')
  await expect(label.locator('[data-printable-kind="barcode-label"]')).toBeVisible()
  await expect(label.locator('[data-symbology="CODE128"]')).toBeVisible()

  const securityResults = await page.evaluate(async () => {
    const json = async (response: Response) => response.json() as Promise<Record<string, unknown>>
    const me = await json(await fetch('/api/auth/me'))
    const permissions = await json(await fetch('/api/roles/permissions')) as unknown as Array<{ id: string; code: string }>
    const profileEdit = permissions.find((permission) => permission.code === 'settings.profile.edit')!
    const before = await json(await fetch('/api/system-settings/profile'))
    const first = await fetch('/api/system-settings/profile', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ nameAr: 'صيدلية قبل التعارض', concurrencyToken: before.concurrencyToken }) })
    const stale = await fetch('/api/system-settings/profile', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ nameAr: 'تعديل قديم', concurrencyToken: before.concurrencyToken }) })
    const deny = await fetch(`/api/users/${me.userId as string}/permissions/${profileEdit.id}`, { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ isGranted: false, reason: 'اختبار قبول آلي' }) })
    const current = await json(await fetch('/api/system-settings/profile'))
    const forbidden = await fetch('/api/system-settings/profile', { method: 'PUT', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ nameAr: 'تعديل غير مصرح', concurrencyToken: current.concurrencyToken }) })
    return { deny: deny.status, forbidden: forbidden.status, first: first.status, stale: stale.status }
  })
  expect(securityResults).toEqual({ deny: 204, forbidden: 403, first: 200, stale: 409 })

  await page.goto('/settings/scanner')
  await page.locator('#scanner-test').fill('PHARMA-TEST-001')
  await page.locator('#scanner-test').press('Enter')
  await expect(page.getByText('PHARMA-TEST-001')).toBeVisible()
})
