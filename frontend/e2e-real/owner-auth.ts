import { expect, type Page } from '@playwright/test'

const ownerCredentials = [
  ...(process.env.PHARMACORE_E2E_OWNER_PASSWORD ? [{ username: 'owner', password: process.env.PHARMACORE_E2E_OWNER_PASSWORD, mustChangeTo: 'Owner1234!New' as const }] : []),
  { username: 'owner', password: 'Owner1234!New', mustChangeTo: null },
  { username: 'owner', password: 'Owner1234!', mustChangeTo: 'Owner1234!New' },
  { username: 'sales-owner', password: 'Sales1234!', mustChangeTo: null },
] as const

export async function loginOwner(page: Page) {
  let acceptedPassword: string | undefined
  let passwordAfterChange: string | undefined

  for (const credentials of ownerCredentials) {
    const currentPath = () => new URL(page.url()).pathname
    if (currentPath() !== '/login') await page.goto('/login')
    if (currentPath() === '/platform' || currentPath() === '/identity/me/password') {
      acceptedPassword = credentials.password
      passwordAfterChange = credentials.mustChangeTo ?? undefined
      break
    }
    const developmentPreset = page.getByRole('button', { name: 'استخدام حساب التطوير' })
    if (!process.env.PHARMACORE_E2E_OWNER_PASSWORD && await developmentPreset.isVisible().catch(() => false)) {
      await developmentPreset.click()
      const presetPassword = await page.locator('input[autocomplete="current-password"]').inputValue()
      await page.getByRole('button', { name: /تسجيل الدخول للمنظومة/ }).click()
      try {
        await page.waitForURL(url => url.pathname.endsWith('/platform') || url.pathname.endsWith('/identity/me/password'), { timeout: 10_000 })
        acceptedPassword = presetPassword
        passwordAfterChange = new URL(page.url()).pathname.endsWith('/identity/me/password') ? 'Owner1234!New' : undefined
        break
      } catch {
        if (/\/(?:platform|identity\/me\/password)(?:[?#].*)?$/.test(new URL(page.url()).pathname + new URL(page.url()).search)) {
          acceptedPassword = presetPassword
          passwordAfterChange = page.url().includes('/identity/me/password') ? 'Owner1234!New' : undefined
          break
        }
        // The configured development preset may point at a stale disposable account.
      }
    }
    if (currentPath() !== '/login') await page.goto('/login')
    const username = page.locator('input[autocomplete="username"]')
    await username.waitFor({ state: 'visible', timeout: 20_000 })
    await username.fill(credentials.username)
    await page.locator('input[autocomplete="current-password"]').fill(credentials.password)
    await page.getByRole('button', { name: /تسجيل الدخول للمنظومة/ }).click()

    try {
      await page.waitForURL(url => url.pathname.endsWith('/platform') || url.pathname.endsWith('/identity/me/password'), { timeout: 10_000 })
      acceptedPassword = credentials.password
      passwordAfterChange = credentials.mustChangeTo ?? undefined
      break
    } catch {
      if (currentPath() === '/platform' || currentPath() === '/identity/me/password') {
        acceptedPassword = credentials.password
        passwordAfterChange = credentials.mustChangeTo ?? undefined
        break
      }
      // Try the other known disposable-test password.
    }
  }

  expect(acceptedPassword).toBeDefined()
  if (new URL(page.url()).pathname.endsWith('/identity/me/password')) {
    const nextPassword = passwordAfterChange ?? 'Owner1234!New'
    await page.locator('input[autocomplete="current-password"]').fill(acceptedPassword!)
    await page.locator('input[autocomplete="new-password"]').nth(0).fill(nextPassword)
    await page.locator('input[autocomplete="new-password"]').nth(1).fill(nextPassword)
    await page.getByRole('button', { name: 'حفظ واعتماد كلمة المرور' }).click()
  }

  await expect(page).toHaveURL(/\/platform$/)
}
