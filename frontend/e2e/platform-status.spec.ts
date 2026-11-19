import { expect, test } from '@playwright/test'

test('renders the connected Platform status flow', async ({ page }) => {
  await page.route('**/api/auth/me', async (route) => {
    await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ userId: 'owner', username: 'owner', displayName: 'مالك الصيدلية', status: 'Active', mustChangePassword: false, permissions: ['platform.status.view'], roles: [] }) })
  })
  await page.route('**/api/platform/status', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        productName: 'PharmaCore',
        environment: 'Development',
        databaseProvider: 'PostgreSQL',
        foundationConnected: true,
        databaseConnected: true,
        checkedAtUtc: new Date().toISOString(),
      }),
    })
  })

  await page.goto('/platform')

  await expect(page).toHaveTitle('PharmaCore')
  await expect(page.getByRole('heading', { name: 'حالة منصة PharmaCore' })).toBeVisible()
  await expect(page.getByText('الخادم الأساسي وقاعدة البيانات متصلان')).toBeVisible()
  await expect(page.getByText('PostgreSQL', { exact: true })).toBeVisible()
})
