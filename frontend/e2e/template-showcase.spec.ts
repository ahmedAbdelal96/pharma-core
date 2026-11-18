import { expect, test } from '@playwright/test'

test.beforeEach(async ({ page }) => {
  await page.route('**/api/auth/me', async (route) => {
    await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ userId: 'owner', username: 'owner', displayName: 'مالك الصيدلية', status: 'Active', mustChangePassword: false, permissions: [], roles: [] }) })
  })
  // Mock backend status endpoint
  await page.route('**/api/platform/status', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        environment: 'Development',
        databaseProvider: 'PostgreSQL',
        foundationConnected: true,
        databaseConnected: true,
        timestampUtc: new Date().toISOString(),
      }),
    })
  })
})

test.describe('Template Showcase & Shared UI Verification', () => {
  test('renders showcase page with semantic design tokens and components', async ({ page }) => {
    await page.goto('/template')

    // Page header
    await expect(page.getByRole('heading', { name: 'معاينة الأساس الموحد للمنصة ومكونات التصميم' })).toBeVisible()

    // KPI cards
    await expect(page.getByText('إجمالي مبيعات الوردية')).toBeVisible()
    await expect(page.getByText('نواقص حد الطلب')).toBeVisible()

    // DataTable with pharmacy data
    await expect(page.getByText('أوجمنتين 1 جم')).toBeVisible()
    await expect(page.getByText('بانادول إكسترا أقراص')).toBeVisible()

    // Interactive Combobox
    const comboboxTrigger = page.locator('button[role="combobox"]').first()
    await expect(comboboxTrigger).toBeVisible()
    await comboboxTrigger.click()
    await expect(page.locator('ul[role="listbox"]')).toBeVisible()
    await page.keyboard.press('Escape')
    await expect(page.locator('ul[role="listbox"]')).not.toBeVisible()

    // Confirm dialog overlay
    await page.getByRole('button', { name: 'تأكيد اعتماد (Confirm Primary)' }).click()
    await expect(page.getByRole('alertdialog')).toBeVisible()
    await expect(page.getByText('تأكيد حفظ بيانات الصنف')).toBeVisible()
    await page.keyboard.press('Escape')
    await expect(page.getByRole('alertdialog')).not.toBeVisible()

    // Detail drawer overlay
    const tableRow = page.getByText('أوجمنتين 1 جم')
    await tableRow.click()
    await expect(page.getByRole('dialog')).toBeVisible()
    await expect(page.getByText('معاينة تفاصيل الصنف دون مغادرة الصفحة')).toBeVisible()
    await page.getByRole('button', { name: 'إغلاق الدرج' }).click()
    await expect(page.getByRole('dialog')).not.toBeVisible()
  })

  test('verifies tablet viewport with desktop sidebar collapse and table scrolling', async ({ page }) => {
    await page.setViewportSize({ width: 768, height: 1024 })
    await page.goto('/template')

    await expect(page.getByRole('heading', { name: 'معاينة الأساس الموحد للمنصة ومكونات التصميم' })).toBeVisible()

    // Collapse toggle button is available on tablet/desktop
    const collapseToggle = page.getByRole('button', { name: 'طي القائمة الجانبية' })
    if (await collapseToggle.isVisible()) {
      await collapseToggle.click()
      // Icon rail remains visible
      await expect(page.locator('aside')).toHaveClass(/w-16/)
    }

    // Horizontal table scroll container exists
    const tableContainer = page.locator('.overflow-x-auto')
    await expect(tableContainer.first()).toBeVisible()
  })

  test('verifies responsive mobile viewport and sidebar overlay drawer', async ({ page }) => {
    await page.setViewportSize({ width: 375, height: 667 })
    await page.goto('/template')

    // On mobile, desktop sidebar is hidden and mobile toggle button is visible
    const mobileMenuBtn = page.getByRole('button', { name: 'فتح القائمة الرئيسية' })
    await expect(mobileMenuBtn).toBeVisible()

    // Open mobile sidebar drawer
    await mobileMenuBtn.click()
    await expect(page.getByText('القائمة الرئيسية')).toBeVisible()

    // Close mobile drawer
    await page.getByRole('button', { name: 'إغلاق القائمة' }).click()
    await expect(page.getByText('القائمة الرئيسية')).not.toBeVisible()
  })
})
