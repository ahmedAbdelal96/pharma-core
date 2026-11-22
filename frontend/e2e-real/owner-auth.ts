import { expect, type Page } from '@playwright/test'

const ownerCredentials = [
  { password: 'Owner1234!New', mustChangeTo: null },
  { password: 'Owner1234!', mustChangeTo: 'Owner1234!New' },
] as const

export async function loginOwner(page: Page) {
  let acceptedPassword: (typeof ownerCredentials)[number] | undefined

  for (const credentials of ownerCredentials) {
    await page.goto('/login')
    await page.locator('input[autocomplete="username"]').fill('owner')
    await page.locator('input[autocomplete="current-password"]').fill(credentials.password)
    await page.getByRole('button', { name: /تسجيل الدخول للمنظومة/ }).click()

    try {
      await page.waitForURL(/\/(?:platform|identity\/me\/password)$/, { timeout: 5_000 })
      acceptedPassword = credentials
      break
    } catch {
      // Try the other known disposable-test password.
    }
  }

  expect(acceptedPassword).toBeDefined()
  if (page.url().endsWith('/identity/me/password')) {
    const currentPassword = acceptedPassword!.password
    const nextPassword = acceptedPassword.mustChangeTo ?? 'Owner1234!New'
    await page.locator('input[autocomplete="current-password"]').fill(currentPassword)
    await page.locator('input[autocomplete="new-password"]').nth(0).fill(nextPassword)
    await page.locator('input[autocomplete="new-password"]').nth(1).fill(nextPassword)
    await page.getByRole('button', { name: 'حفظ واعتماد كلمة المرور' }).click()
  }

  await expect(page).toHaveURL(/\/platform$/)
}
