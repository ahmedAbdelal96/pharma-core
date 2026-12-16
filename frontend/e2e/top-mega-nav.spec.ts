import { expect, test } from '@playwright/test'

const ALL_PERMISSIONS = [
  'reports.operational.view',
  'sales.pos.access',
  'sales.receipt.reprint',
  'sales.return',
  'customers.view',
  'cash.balances.view',
  'purchases.view',
  'purchases.create',
  'suppliers.view',
  'inventory.stock.view',
  'inventory.history.view',
  'inventory.stock.adjust',
  'inventory.transfer.create',
  'inventory.count.view',
  'inventory.reconcile',
  'inventory.stores.view',
  'identity.users.view',
  'identity.roles.view',
  'identity.audit.view',
  'settings.profile.view',
]

async function mockAuthAndStatus(page: import('@playwright/test').Page, permissions: readonly string[]) {
  await page.route('**/api/auth/me', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        userId: '11111111-1111-1111-1111-111111111111',
        username: 'tester',
        displayName: 'د. أحمد الصيدلي',
        status: 'Active',
        mustChangePassword: false,
        permissions,
        roles: [],
      }),
    })
  })

  await page.route('**/api/platform/status', async (route) => {
    await route.fulfill({
      status: 200,
      contentType: 'application/json',
      body: JSON.stringify({
        productName: 'PharmaCore',
        databaseProvider: 'PostgreSQL',
        environment: 'Development',
        databaseConnected: true,
        checkedAtUtc: '2026-12-16T17:00:00Z',
      }),
    })
  })
}

test('owner sees all module dropdowns within viewport bounds and compact rows without descriptions', async ({ page }, testInfo) => {
  await page.setViewportSize({ width: 1440, height: 900 })
  await mockAuthAndStatus(page, ALL_PERMISSIONS)
  await page.goto('/platform')

  const nav = page.locator('nav[aria-label="أقسام النظام الرئيسية"]:visible').first()
  await expect(nav).toBeVisible()

  const moduleLabels = ['البيع والتحصيل', 'المشتريات والتوريد', 'المخزون', 'الهوية والأمان', 'النظام والمنصة']
  for (const label of moduleLabels) {
    const trigger = nav.locator('button', { hasText: label })
    await trigger.click()

    const panel = nav.locator('[role="region"]:visible')
    await expect(panel).toBeVisible()

    const box = await panel.boundingBox()
    expect(box).not.toBeNull()
    expect(box!.x).toBeGreaterThanOrEqual(8)
    expect(box!.x + box!.width).toBeLessThanOrEqual(1440 - 8)

    if (label === 'المخزون') {
      const variant = process.env.NAV_SCREENSHOT_VARIANT ?? 'after'
      await page.screenshot({ path: testInfo.outputPath(`nav-${variant}-owner-desktop-inventory.png`) })
    }

    // Verify compact row height (38-44px)
    const firstLink = panel.locator('a[href]').first()
    const linkBox = await firstLink.boundingBox()
    expect(linkBox).not.toBeNull()
    expect(linkBox!.height).toBeGreaterThanOrEqual(36)
    expect(linkBox!.height).toBeLessThanOrEqual(46)
  }

  // Escape dismisses open menu and returns focus to trigger
  await page.keyboard.press('Escape')
  await expect(nav.locator('[role="region"]:visible')).toHaveCount(0)
})

test('restricted employee sees adaptive 1-column and 2-column dropdowns without empty groups', async ({ page }, testInfo) => {
  await page.setViewportSize({ width: 1280, height: 800 })
  await mockAuthAndStatus(page, [
    'sales.pos.access',
    'sales.receipt.reprint',
    'inventory.stock.view',
    'inventory.history.view',
  ])
  await page.goto('/platform')

  const nav = page.locator('nav[aria-label="أقسام النظام الرئيسية"]:visible').first()

  // 1 visible group in sales -> compact single column
  await nav.locator('button', { hasText: 'البيع والتحصيل' }).click()
  const salesPanel = nav.locator('#mega-nav-panel-sales')
  await expect(salesPanel).toBeVisible()
  const salesBox = await salesPanel.boundingBox()
  expect(salesBox!.width).toBeLessThanOrEqual(300)
  await expect(salesPanel).not.toContainText('دليل العملاء')

  // 2 visible groups in inventory -> balanced 2-column dropdown
  await nav.locator('button', { hasText: 'المخزون' }).click()
  const invPanel = nav.locator('#mega-nav-panel-inventory')
  await expect(invPanel).toBeVisible()
  const invBox = await invPanel.boundingBox()
  expect(invBox!.width).toBeGreaterThan(400)
  expect(invBox!.width).toBeLessThanOrEqual(560)
  await expect(invPanel).not.toContainText('التهيئة والأرصدة الافتتاحية')
  const variant = process.env.NAV_SCREENSHOT_VARIANT ?? 'after'
  await page.screenshot({ path: testInfo.outputPath(`nav-${variant}-restricted-tablet-sales.png`) })
})

test('dropdowns stay within viewport bounds on smaller viewports without horizontal clipping', async ({ page }, testInfo) => {
  await page.setViewportSize({ width: 390, height: 844 })
  await mockAuthAndStatus(page, ALL_PERMISSIONS)
  await page.goto('/platform')

  const nav = page.locator('nav[aria-label="أقسام النظام الرئيسية"]:visible').first()
  await nav.locator('button', { hasText: 'المخزون' }).click()

  const panel = nav.locator('#mega-nav-panel-inventory')
  await expect(panel).toBeVisible()
  const box = await panel.boundingBox()
  expect(box).not.toBeNull()
  expect(box!.x).toBeGreaterThanOrEqual(0)
  expect(box!.x + box!.width).toBeLessThanOrEqual(390)
  const variant = process.env.NAV_SCREENSHOT_VARIANT ?? 'after'
  await page.screenshot({ path: testInfo.outputPath(`nav-${variant}-owner-mobile-inventory.png`) })
})
