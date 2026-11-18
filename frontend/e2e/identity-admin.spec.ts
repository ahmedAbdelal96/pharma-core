import { expect, test } from '@playwright/test'

const userId = '11111111-1111-1111-1111-111111111111'
const ownerRoleId = '22222222-2222-2222-2222-222222222222'
const permissionId = '33333333-3333-3333-3333-333333333333'

test.beforeEach(async ({ page }) => {
  await page.route('**/api/auth/me', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        userId,
        username: 'owner',
        displayName: 'مالك الصيدلية',
        status: 'Active',
        mustChangePassword: false,
        permissions: [
          'identity.users.view',
          'identity.users.create',
          'identity.passwords.reset',
          'identity.roles.view',
          'identity.roles.assign',
          'identity.permissions.view',
          'identity.permissions.assign',
        ],
        roles: [],
      }),
    })
  })

  await page.route('**/api/users?*', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        items: [{
          id: userId,
          username: 'cashier',
          displayName: 'كاشير الاختبار',
          status: 'Active',
          isLocked: false,
          createdAtUtc: '2026-01-01T00:00:00Z',
          roles: [],
          directPermissions: [],
        }],
        page: 1,
        pageSize: 25,
        totalCount: 1,
      }),
    })
  })

  await page.route(`**/api/users/${userId}`, async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        id: userId,
        username: 'cashier',
        displayName: 'كاشير الاختبار',
        status: 'Active',
        isLocked: false,
        createdAtUtc: '2026-01-01T00:00:00Z',
        roles: [],
        directPermissions: [],
      }),
    })
  })

  await page.route('**/api/roles', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify([{ id: ownerRoleId, code: 'OWNER', nameAr: 'مالك الصيدلية', nameEn: 'Pharmacy Owner', isSystemRole: true, permissionCodes: [] }]),
    })
  })

  await page.route('**/api/users/' + userId + '/permissions', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify([{
        permissionId,
        code: 'inventory.stock.view',
        nameAr: 'عرض المخزون',
        nameEn: 'View stock',
        module: 'inventory',
        sensitivity: 'LOW',
        inheritedState: 'NONE',
        directState: 'INHERIT',
        effectiveState: 'DENY',
        source: 'SCOPE_BLOCKED',
        scopeStatus: 'SCOPE_BLOCKED',
      }]),
    })
  })
})

test('admin can confirm a password reset and see the temporary credential once', async ({ page }) => {
  let resetCalls = 0
  await page.route(`**/api/users/${userId}/reset-password`, async (route) => {
    resetCalls += 1
    await route.fulfill({ status: 200, contentType: 'application/json', body: JSON.stringify({ userId, temporaryPassword: 'PC-E2E-Only-9' }) })
  })

  await page.goto('/identity/users')
  await expect(page.getByRole('heading', { name: 'المستخدمون' })).toBeVisible()
  await page.getByText('كاشير الاختبار').click()
  await page.getByRole('button', { name: 'إصدار كلمة مرور مؤقتة' }).click()
  await expect(page.getByRole('alertdialog')).toBeVisible()
  await expect(page.getByText('إصدار كلمة مرور جديدة؟')).toBeVisible()
  await page.getByRole('button', { name: 'إصدار كلمة المرور' }).click()

  const temporaryPasswordDialog = page.locator('[role="dialog"]').filter({ has: page.getByRole('heading', { name: 'كلمة مرور مؤقتة' }) })
  await expect(temporaryPasswordDialog).toContainText('PC-E2E-Only-9')
  expect(resetCalls).toBe(1)
  await expect(page).not.toHaveURL(/PC-E2E-Only-9/)
})

test('permission editor renders the canonical blocked scope state', async ({ page }) => {
  await page.goto('/identity/users')
  await page.getByText('كاشير الاختبار').click()
  await page.getByRole('button', { name: 'فتح مصفوفة الصلاحيات' }).click()

  await expect(page.getByText('نطاق المخزن غير مفعل')).toBeVisible()
  await expect(page.getByRole('button', { name: 'سماح مباشر' })).toBeDisabled()
  await expect(page.getByRole('button', { name: 'منع مباشر' })).toBeDisabled()
})
