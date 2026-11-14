import { expect, test } from '@playwright/test'

test('renders the connected Platform status flow', async ({ page }) => {
  await page.goto('/platform')

  await expect(page).toHaveTitle('PharmaCore')
  await expect(page.getByRole('heading', { name: 'PharmaCore platform status' })).toBeVisible()
  await expect(page.getByText('Foundation is connected')).toBeVisible()
  await expect(page.getByText('PostgreSQL', { exact: true })).toBeVisible()
})
