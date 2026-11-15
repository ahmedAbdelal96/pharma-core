import { expect, test } from '@playwright/test'

test('renders the connected Platform status flow', async ({ page }) => {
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
  await expect(page.getByRole('heading', { name: 'PharmaCore platform status' })).toBeVisible()
  await expect(page.getByText('Foundation is connected')).toBeVisible()
  await expect(page.getByText('PostgreSQL', { exact: true })).toBeVisible()
})
