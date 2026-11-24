import { expect, type Page } from '@playwright/test'

export interface CashierCredentials {
  username: string
  temporaryPassword: string
  password: string
  userId: string
}

export async function createCashierAsOwner(page: Page, suffix: string): Promise<CashierCredentials> {
  const result = await page.evaluate(async (value) => {
    const rolesResponse = await fetch('/api/roles', { credentials: 'include' })
    if (!rolesResponse.ok) throw new Error(`roles returned ${rolesResponse.status}`)
    const roles = await rolesResponse.json() as Array<{ id: string; code: string }>
    const cashierRole = roles.find((role) => role.code === 'CASHIER')
    if (!cashierRole) throw new Error('CASHIER role is missing from the identity catalog')

    const username = `cashier_${value}`
    const response = await fetch('/api/users', {
      method: 'POST',
      credentials: 'include',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({
        username,
        displayName: `كاشير قبول ${value}`,
        roleIds: [cashierRole.id],
      }),
    })
    if (!response.ok) throw new Error(`cashier creation returned ${response.status}: ${await response.text()}`)
    const body = await response.json() as { user: { id: string }; temporaryPassword: string }
    return { username, userId: body.user.id, temporaryPassword: body.temporaryPassword }
  }, suffix)

  const password = `Cashier${suffix.slice(-6)}!9`
  return { ...result, password }
}

export async function loginCashier(page: Page, credentials: CashierCredentials) {
  await page.request.post('/api/auth/logout')
  await page.goto('/login')
  await page.locator('input[autocomplete="username"]').fill(credentials.username)
  await page.locator('input[autocomplete="current-password"]').fill(credentials.temporaryPassword)
  await page.getByRole('button', { name: /تسجيل الدخول للمنظومة/ }).click()
  await expect(page).toHaveURL(/\/identity\/me\/password$/, { timeout: 10_000 })

  await page.locator('input[autocomplete="current-password"]').fill(credentials.temporaryPassword)
  await page.locator('input[autocomplete="new-password"]').nth(0).fill(credentials.password)
  await page.locator('input[autocomplete="new-password"]').nth(1).fill(credentials.password)
  await page.getByRole('button', { name: 'حفظ واعتماد كلمة المرور' }).click()
  await expect(page).toHaveURL(/\/platform$/, { timeout: 10_000 })

  const me = await page.evaluate(async () => {
    const response = await fetch('/api/auth/me', { credentials: 'include' })
    if (!response.ok) throw new Error(`auth/me returned ${response.status}`)
    return await response.json() as { username: string; permissions: string[]; roles: Array<{ code: string }> }
  })
  expect(me.username).toBe(credentials.username)
  expect(me.roles.some((role) => role.code === 'CASHIER')).toBeTruthy()
  expect(me.permissions).toEqual(expect.arrayContaining(['sales.pos.access', 'sales.create', 'sales.confirm', 'sales.receipt.reprint']))
  expect(me.permissions).not.toContain('sales.return')
  expect(me.permissions).not.toContain('cash.movement.record')
  expect(me.permissions).not.toContain('sales.recovery.resolve')
}
