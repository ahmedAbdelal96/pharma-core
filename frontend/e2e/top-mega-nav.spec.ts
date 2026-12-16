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

const DESKTOP_WIDTHS = [1920, 1440, 1366, 1280]
const COMPACT_WIDTHS = [1024, 768, 390]
const DROPDOWN_MODULES = ['البيع والتحصيل', 'المشتريات', 'المخزون', 'الهوية والأمان', 'النظام']
const EXPECTED_GROUPS: Record<string, number> = {
  'البيع والتحصيل': 3,
  'المشتريات': 2,
  'المخزون': 3,
  'الهوية والأمان': 2,
  'النظام': 1,
}

async function expectNoHorizontalOverflow(page: import('@playwright/test').Page, width: number) {
  const geometry = await page.evaluate(() => ({
    documentWidth: document.documentElement.scrollWidth,
    bodyWidth: document.body.scrollWidth,
  }))
  expect(geometry.documentWidth, `document overflow at ${width}px`).toBeLessThanOrEqual(width)
  expect(geometry.bodyWidth, `body overflow at ${width}px`).toBeLessThanOrEqual(width)
}

test('owner can reach every dropdown at desktop widths with no page or panel overflow', async ({ page }, testInfo) => {
  await mockAuthAndStatus(page, [...ALL_PERMISSIONS, 'products.catalog.view', 'employees.list.view'])
  await page.goto('/platform')

  for (const width of DESKTOP_WIDTHS) {
    await page.setViewportSize({ width, height: 900 })
    await expectNoHorizontalOverflow(page, width)
    const nav = page.locator('nav[aria-label="أقسام النظام الرئيسية"]:visible').first()
    await expect(nav).toBeVisible()

    for (const label of DROPDOWN_MODULES) {
      const trigger = nav.locator('button', { hasText: label })
      await trigger.click()
      const panel = page.locator(`[id^="mega-nav-panel-"]:visible`)
      await expect(panel).toBeVisible()
      const box = await panel.boundingBox()
      expect(box).not.toBeNull()
      expect(box!.x).toBeGreaterThanOrEqual(8)
      expect(box!.x + box!.width).toBeLessThanOrEqual(width - 8)
      await expectNoHorizontalOverflow(page, width)
      const trackCount = await panel.locator('.grid').evaluate((grid) =>
        getComputedStyle(grid).gridTemplateColumns.trim().split(/\s+/).length
      )
      expect(trackCount).toBe(EXPECTED_GROUPS[label])
      const firstRow = panel.locator('a[href]').first()
      const rowBox = await firstRow.boundingBox()
      expect(rowBox?.height).toBeGreaterThanOrEqual(38)
      expect(rowBox?.height).toBeLessThanOrEqual(44)
      const clippedLabels = await panel.locator('a span.min-w-0').evaluateAll((labels) =>
        labels.filter((label) => label.scrollWidth > label.clientWidth).map((label) => label.textContent)
      )
      expect(clippedLabels, `${label} has clipped destination labels at ${width}px`).toEqual([])

      if (width === 1440) {
        const screenshotLabel: Record<string, string> = {
          'البيع والتحصيل': 'sales',
          'المشتريات': 'purchases',
          'المخزون': 'inventory',
          'الهوية والأمان': 'identity',
          'النظام': 'platform',
        }
        await page.screenshot({ path: testInfo.outputPath(`nav-polish-after-owner-desktop-${screenshotLabel[label]}.png`) })
      }
    }
    await page.keyboard.press('Escape')
    await expect(page.locator('[id^="mega-nav-panel-"]:visible')).toHaveCount(0)
  }
})

test('restricted employee receives only permitted destinations and compact adaptive groups', async ({ page }, testInfo) => {
  await mockAuthAndStatus(page, [
    'sales.pos.access',
    'sales.receipt.reprint',
    'inventory.stock.view',
    'inventory.history.view',
  ])
  await page.setViewportSize({ width: 1280, height: 800 })
  await page.goto('/platform')

  const nav = page.locator('nav[aria-label="أقسام النظام الرئيسية"]:visible').first()
  await nav.locator('button', { hasText: 'البيع والتحصيل' }).click()
  const salesPanel = page.locator('#mega-nav-panel-sales')
  await expect(salesPanel).toBeVisible()
  await expect(salesPanel).toContainText('شاشة البيع')
  await expect(salesPanel).not.toContainText('العملاء')
  await expect(nav.locator('a[href="/products"]')).toHaveCount(0)
  await expect(nav.getByText('الموظفون', { exact: true })).toHaveCount(0)
  const salesBox = await salesPanel.boundingBox()
  expect(salesBox!.width).toBeLessThanOrEqual(300)
  expect(await salesPanel.locator('.grid').evaluate((grid) => getComputedStyle(grid).gridTemplateColumns.trim().split(/\s+/).length)).toBe(1)

  await nav.locator('button', { hasText: 'المخزون' }).click()
  const inventoryPanel = page.locator('#mega-nav-panel-inventory')
  await expect(inventoryPanel).toBeVisible()
  await expect(inventoryPanel).toContainText('حركات يومية')
  await expect(inventoryPanel).toContainText('الجرد والرقابة')
  await expect(inventoryPanel).not.toContainText('المخازن والأرصدة')
  const inventoryBox = await inventoryPanel.boundingBox()
  expect(inventoryBox!.width).toBeLessThan(600)
  expect(await inventoryPanel.locator('.grid').evaluate((grid) => getComputedStyle(grid).gridTemplateColumns.trim().split(/\s+/).length)).toBe(2)

  await page.setViewportSize({ width: 1024, height: 768 })
  await expectNoHorizontalOverflow(page, 1024)
  await page.getByRole('button', { name: 'أقسام النظام' }).click()
  const mobileNav = page.locator('#mobile-module-navigation')
  await mobileNav.getByRole('button', { name: /البيع والتحصيل/ }).click()
  await mobileNav.getByRole('button', { name: 'البيع اليومي' }).click()
  await expect(mobileNav).toContainText('شاشة البيع')
  await expect(mobileNav.locator('a[href="/products"]')).toHaveCount(0)
  const variant = process.env.NAV_SCREENSHOT_VARIANT ?? 'after'
  await page.screenshot({ path: testInfo.outputPath(`nav-polish-${variant}-restricted-tablet.png`) })
})

test('compact mobile navigation is accessible and contained at tablet and phone widths', async ({ page }, testInfo) => {
  await mockAuthAndStatus(page, [...ALL_PERMISSIONS, 'products.catalog.view', 'employees.list.view'])
  await page.goto('/platform')

  for (const width of COMPACT_WIDTHS) {
    await page.setViewportSize({ width, height: 844 })
    await expectNoHorizontalOverflow(page, width)
    const trigger = page.getByRole('button', { name: 'أقسام النظام' })
    await expect(trigger).toBeVisible()
    await trigger.click()
    const panel = page.locator('#mobile-module-navigation')
    await expect(panel).toBeVisible()
    await panel.getByRole('button', { name: /المخزون/ }).click()
    await expect(panel).toContainText('حركات يومية')
    await panel.getByRole('button', { name: 'الجرد والرقابة' }).click()
    await expect(panel.getByRole('link', { name: 'جلسات الجرد' })).toBeVisible()

    const panelBox = await panel.boundingBox()
    expect(panelBox).not.toBeNull()
    expect(panelBox!.x).toBeGreaterThanOrEqual(8)
    expect(panelBox!.x + panelBox!.width).toBeLessThanOrEqual(width - 8)
    expect(panelBox!.height).toBeLessThanOrEqual(844 - panelBox!.y - 8)

    if (width === 390) {
      await page.screenshot({ path: testInfo.outputPath('nav-polish-after-owner-mobile-inventory.png') })
    }
    await page.keyboard.press('Escape')
    await expect(panel).toHaveCount(0)
    await expect(trigger).toBeFocused()
  }
})

test('desktop active routes, arrow navigation, Escape and outside click remain reliable', async ({ page }) => {
  await page.setViewportSize({ width: 1440, height: 900 })
  await mockAuthAndStatus(page, [...ALL_PERMISSIONS, 'products.catalog.view', 'employees.list.view'])
  await page.goto('/platform')
  const nav = page.locator('nav[aria-label="أقسام النظام الرئيسية"]:visible').first()
  const platformTrigger = nav.getByRole('button', { name: 'النظام', exact: false })
  await platformTrigger.focus()
  await page.keyboard.press('ArrowDown')
  const panel = page.locator('#mega-nav-panel-platform-tools')
  await expect(panel.getByRole('link', { name: 'حالة الخادم وقاعدة البيانات' })).toHaveAttribute('aria-current', 'page')
  await expect(panel.locator('a').first()).toBeFocused()
  await page.keyboard.press('End')
  await expect(panel.locator('a').last()).toBeFocused()
  await page.keyboard.press('Escape')
  await expect(panel).toHaveCount(0)
  await expect(platformTrigger).toBeFocused()

  await platformTrigger.click()
  await page.locator('main').click({ position: { x: 8, y: 8 } })
  await expect(panel).toHaveCount(0)
})
