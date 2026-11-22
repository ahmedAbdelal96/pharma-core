import { expect, test } from '@playwright/test'

test('authorized operator can configure the browser-safe settings sections', async ({ page }) => {
  await page.route('**/api/auth/me', async (route) => {
    await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ userId: 'owner', username: 'owner', displayName: 'مالك الصيدلية', status: 'Active', mustChangePassword: false, permissions: ['settings.profile.view', 'settings.profile.edit', 'settings.printing.edit', 'settings.barcode.edit'], roles: [] }) })
  })
  await page.route('**/api/system-settings/profile', async (route) => {
    if (route.request().method() === 'PUT') {
      await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ id: 'profile', nameAr: 'صيدلية النور', concurrencyToken: 11, updatedAtUtc: new Date().toISOString() }) })
      return
    }
    await route.fulfill({ status: 404, contentType: 'application/problem+json', body: JSON.stringify({ status: 404, title: 'Not found' }) })
  })
  for (const path of ['receipt-print', 'barcode-label']) {
    await page.route(`**/api/system-settings/${path}`, async (route) => {
      await route.fulfill({ status: 404, contentType: 'application/problem+json', body: JSON.stringify({ status: 404, title: 'Not found' }) })
    })
  }

  await page.goto('/settings/profile')
  await expect(page.getByRole('heading', { name: 'إعدادات النظام' })).toBeVisible()
  await page.getByLabel('اسم الصيدلية بالعربي').fill('صيدلية النور')
  await page.getByRole('button', { name: 'حفظ البيانات' }).click()
  await expect(page.getByText('تم حفظ بيانات الصيدلية.')).toBeVisible()
  await page.getByRole('link', { name: 'إعدادات الطباعة' }).click()
  await expect(page.getByRole('heading', { name: 'محتوى الفاتورة' })).toBeVisible()
  await page.getByRole('link', { name: 'اختبار قارئ الباركود' }).click()
  await expect(page.getByRole('heading', { name: 'اختبار قارئ الباركود' })).toBeVisible()
})

test('receipt and label print documents contain only their intended content', async ({ page }) => {
  await page.route('**/api/auth/me', async (route) => {
    await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ userId: 'owner', username: 'owner', displayName: 'مالك الصيدلية', status: 'Active', mustChangePassword: false, permissions: ['settings.profile.view', 'settings.printing.edit', 'settings.barcode.edit'], roles: [] }) })
  })
  for (const path of ['profile', 'receipt-print', 'barcode-label']) {
    await page.route(`**/api/system-settings/${path}`, async (route) => {
      await route.fulfill({ status: 404, contentType: 'application/problem+json', body: JSON.stringify({ status: 404, title: 'Not found' }) })
    })
  }

  await page.goto('/settings/printing')
  await page.getByRole('button', { name: 'طلب طباعة تجريبية' }).click()
  const receipt = page.frameLocator('iframe[data-print-document]')
  await expect(receipt.locator('[data-printable-kind="receipt"]')).toBeVisible()
  await expect(receipt.locator('[data-printable-kind="barcode-label"]')).toHaveCount(0)
  await expect(receipt.locator('[aria-label="أقسام إعدادات النظام"]')).toHaveCount(0)

  await page.goto('/settings/barcode')
  await page.getByRole('button', { name: 'طلب طباعة الليبل' }).click()
  const label = page.frameLocator('iframe[data-print-document]')
  await expect(label.locator('[data-printable-kind="barcode-label"]')).toBeVisible()
  await expect(label.locator('[data-printable-kind="receipt"]')).toHaveCount(0)
  await expect(label.locator('[aria-label="أقسام إعدادات النظام"]')).toHaveCount(0)
})
