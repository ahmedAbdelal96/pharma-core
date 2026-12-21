import { expect, test, type Page } from '@playwright/test'
import { loginOwner } from './owner-auth'
import { assertDisposableDatabasePreflight } from './helpers/disposable-preflight'

interface RoleLogin {
  readonly username: string
  readonly temporaryPassword: string
  readonly password: string
  readonly roleCode: string
  readonly permission: string
  readonly route: string
  readonly heading: string
}

async function loginStaff(page: Page, staff: RoleLogin) {
  await page.goto('/login')
  await page.locator('input[autocomplete="username"]').fill(staff.username)
  await page.locator('input[autocomplete="current-password"]').fill(staff.temporaryPassword)
  await page.getByRole('button', { name: /تسجيل الدخول للمنظومة/ }).click()
  await expect(page).toHaveURL(/\/identity\/me\/password$/)

  await page.locator('input[autocomplete="current-password"]').fill(staff.temporaryPassword)
  await page.locator('input[autocomplete="new-password"]').nth(0).fill(staff.password)
  await page.locator('input[autocomplete="new-password"]').nth(1).fill(staff.password)
  await page.getByRole('button', { name: 'حفظ واعتماد كلمة المرور' }).click()
  await expect(page).toHaveURL(/\/platform$/)

  const identity = await page.evaluate(async () => {
    const response = await fetch('/api/auth/me', { credentials: 'include' })
    if (!response.ok) throw new Error(`auth/me returned ${response.status}`)
    return await response.json() as { username: string; roles: Array<{ code: string }>; permissions: string[] }
  })
  expect(identity.username).toBe(staff.username)
  expect(identity.roles.map((role) => role.code)).toContain(staff.roleCode)
  expect(identity.permissions).toContain(staff.permission)
}

test('real Chromium verifies inventory, purchasing, and finance employee roles through normal login and password change', async ({ browser, page, request }) => {
  test.setTimeout(120_000)
  await assertDisposableDatabasePreflight(request)
  await loginOwner(page)

  const staffRoles = [
    { roleCode: 'INVENTORY_CTRL', permission: 'inventory.stock.view', route: '/inventory/stock', heading: 'الرصيد والمخزون' },
    { roleCode: 'PURCHASING', permission: 'purchases.view', route: '/purchases', heading: 'فواتير المشتريات والتوريد' },
    { roleCode: 'FINANCE', permission: 'cash.summary.view', route: '/financial-operations', heading: 'الخزنة والحسابات' },
  ] as const

  const staff = await page.evaluate(async (roles) => {
    const rolesResponse = await fetch('/api/roles', { credentials: 'include' })
    if (!rolesResponse.ok) throw new Error(`roles returned ${rolesResponse.status}`)
    const availableRoles = await rolesResponse.json() as Array<{ id: string; code: string }>
    const created: Array<{ username: string; temporaryPassword: string; password: string; roleCode: string; permission: string; route: string; heading: string }> = []

    for (const role of roles) {
      const roleId = availableRoles.find((candidate) => candidate.code === role.roleCode)?.id
      if (!roleId) throw new Error(`Missing role ${role.roleCode}`)
      const username = `rc_${role.roleCode.toLowerCase()}_${roles.length}_${Date.now().toString().slice(-6)}`
      const response = await fetch('/api/users', {
        method: 'POST',
        credentials: 'include',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ username, displayName: `موظف اختبار ${role.roleCode}`, roleIds: [roleId] }),
      })
      if (!response.ok) throw new Error(`${role.roleCode} account creation returned ${response.status}: ${await response.text()}`)
      const body = await response.json() as { temporaryPassword: string }
      created.push({ ...role, username, temporaryPassword: body.temporaryPassword, password: `RcStaff${role.route.length}Pass!` })
    }
    return created
  }, staffRoles)

  for (const employee of staff) {
    const staffContext = await browser.newContext({ baseURL: `http://localhost:${process.env.PHARMACORE_E2E_FRONTEND_PORT ?? '5173'}` })
    try {
      const staffPage = await staffContext.newPage()
      await loginStaff(staffPage, employee)
      await staffPage.goto(employee.route)
      await expect(staffPage).toHaveURL(new RegExp(`${employee.route.replaceAll('/', '\\/')}$`))
      await expect(staffPage.getByRole('heading', { name: employee.heading, exact: false })).toBeVisible()
      if (employee.roleCode === 'PURCHASING') {
        const mainNavigation = staffPage.getByRole('navigation', { name: 'أقسام النظام الرئيسية' })
        expect(await mainNavigation.getByText('التقارير', { exact: true }).count()).toBe(0)
        const reportDenials = await staffPage.evaluate(async () => {
          const stock = await fetch('/api/reports/stock-availability/groups?dimension=Unit&page=1&pageSize=25', { credentials: 'include' })
          const sales = await fetch('/api/reports/sales-analysis/groups?from=2026-11-18&to=2026-12-17&dimension=BusinessDate&page=1&pageSize=25', { credentials: 'include' })
          return { stock: stock.status, sales: sales.status }
        })
        expect(reportDenials).toEqual({ stock: 403, sales: 403 })
      }
    } finally {
      await staffContext.close()
    }
  }
})
