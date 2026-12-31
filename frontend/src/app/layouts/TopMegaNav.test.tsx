import { describe, it, expect, afterEach } from 'vitest'
import { createRoot, type Root } from 'react-dom/client'
import { act } from 'react'
import { MemoryRouter } from 'react-router-dom'
import { TopMegaNav } from './TopMegaNav'

const ALL_PERMISSIONS = [
  'reports.operational.view',
  'reports.migration.view',
  'products.catalog.view',
  'employees.list.view',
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
  'legacy.staging.view',
  'settings.profile.view',
]

describe('TopMegaNav', () => {
  let host: HTMLDivElement | null = null
  let root: Root | null = null

  afterEach(async () => {
    if (root) {
      await act(async () => {
        root?.unmount()
      })
      root = null
    }
    host?.remove()
    host = null
  })

  async function renderNav(permissions: readonly string[], initialEntry = '/platform') {
    host = document.createElement('div')
    document.body.append(host)
    root = createRoot(host)
    await act(async () => {
      root?.render(
        <MemoryRouter initialEntries={[initialEntry]}>
          <TopMegaNav permissions={permissions} />
        </MemoryRouter>
      )
    })
    return host
  }

  it('adapts column layout to actual permitted groups without reserving empty groups', async () => {
    // Restricted user: only 1 visible group in "البيع والتحصيل"
    const container = await renderNav(['sales.pos.access', 'sales.receipt.reprint'])
    const salesTrigger = Array.from(container.querySelectorAll('button')).find((b) =>
      b.textContent?.includes('البيع والتحصيل')
    )
    expect(salesTrigger).toBeTruthy()

    await act(async () => {
      salesTrigger?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })

    const panel = container.querySelector('#mega-nav-panel-sales')
    expect(panel).toBeTruthy()
    const grid = panel?.querySelector('.grid')
    expect(grid?.getAttribute('style')).toContain('auto-fit')
    expect(Number.parseInt(panel?.getAttribute('style')?.match(/width: (\d+)px/)?.[1] ?? '0', 10)).toBeLessThan(300)
    expect(panel?.textContent).toContain('شاشة البيع')
    expect(panel?.textContent).toContain('F9')
    expect(panel?.textContent).not.toContain('دليل العملاء')
    expect(panel?.textContent).not.toContain('الحسابات المالية')
    // Descriptions must not be rendered in compact rows
    expect(panel?.textContent).not.toContain('بيع سريع بالباركود')
    expect(panel?.querySelectorAll('a')).toHaveLength(2)
    expect(panel?.querySelector('a')?.className).toContain('min-h-10')
    expect(panel?.querySelector('a')?.className).not.toContain('shadow')
  })

  it('shows report discovery to a user with historical reports only', async () => {
    const container = await renderNav(['reports.migration.view', 'sales.receipt.reprint', 'employees.list.view', 'customers.view', 'inventory.stores.view'])
    const reportsTrigger = Array.from(container.querySelectorAll('a,button')).find((item) =>
      item.textContent?.includes('التقارير')
    )
    expect(reportsTrigger).toBeTruthy()
  })

  it('does not reveal report navigation when the user has only one part of a report permission set', async () => {
    const container = await renderNav(['reports.migration.view'])
    const reportsTrigger = Array.from(container.querySelectorAll('a,button')).find((item) =>
      item.textContent?.includes('التقارير')
    )
    expect(reportsTrigger).toBeUndefined()
  })

  it('uses balanced 2-column layout when 2 groups are permitted and 3-column when 3 groups are permitted', async () => {
    const restrictedContainer = await renderNav(['inventory.stock.view', 'inventory.history.view'])
    const invTriggerRestricted = Array.from(restrictedContainer.querySelectorAll('button')).find((b) =>
      b.textContent?.includes('المخزون')
    )
    await act(async () => {
      invTriggerRestricted?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })
    const twoColPanel = restrictedContainer.querySelector('#mega-nav-panel-inventory')
    expect(twoColPanel?.querySelector('.grid')?.getAttribute('style')).toContain('auto-fit')
    expect(Number.parseInt(twoColPanel?.getAttribute('style')?.match(/width: (\d+)px/)?.[1] ?? '0', 10)).toBeLessThan(560)
    expect(twoColPanel?.textContent).not.toContain('التهيئة والأرصدة الافتتاحية')

    await act(async () => {
      root?.unmount()
    })
    root = null
    host?.remove()

    const ownerContainer = await renderNav(ALL_PERMISSIONS)
    const invTriggerOwner = Array.from(ownerContainer.querySelectorAll('button')).find((b) =>
      b.textContent?.includes('المخزون')
    )
    await act(async () => {
      invTriggerOwner?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })
    const threeColPanel = ownerContainer.querySelector('#mega-nav-panel-inventory')
    expect(threeColPanel?.querySelector('.grid')?.getAttribute('style')).toContain('auto-fit')
    expect(Number.parseInt(threeColPanel?.getAttribute('style')?.match(/width: (\d+)px/)?.[1] ?? '0', 10)).toBeLessThan(800)
  })

  it('marks active destination with aria-current="page" and dismisses on Escape and outside click', async () => {
    const container = await renderNav(ALL_PERMISSIONS, '/settings/profile')
    const desktopNav = container.querySelector('nav[aria-label="أقسام النظام الرئيسية"]')
    const platformTrigger = Array.from(desktopNav?.querySelectorAll('button') ?? []).find((b) =>
      b.textContent?.includes('النظام')
    )
    expect(platformTrigger).toBeTruthy()

    await act(async () => {
      platformTrigger?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })

    const panel = container.querySelector('#mega-nav-panel-platform-tools')
    expect(panel).toBeTruthy()
    const activeLink = panel?.querySelector('a[aria-current="page"]')
    expect(activeLink?.textContent).toContain('إعدادات الصيدلية والطباعة')

    // Escape closes and returns focus to trigger
    await act(async () => {
      document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))
    })
    expect(container.querySelector('#mega-nav-panel-platform-tools')).toBeNull()
    expect(document.activeElement).toBe(platformTrigger)

    // Re-open and close on outside mousedown
    await act(async () => {
      platformTrigger?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })
    expect(container.querySelector('#mega-nav-panel-platform-tools')).toBeTruthy()

    await act(async () => {
      document.body.dispatchEvent(new MouseEvent('mousedown', { bubbles: true }))
    })
    expect(container.querySelector('#mega-nav-panel-platform-tools')).toBeNull()
  })

  it('shows the legacy backup review page in the system menu to permitted users', async () => {
    const container = await renderNav(['legacy.staging.view'], '/legacy-import')
    const desktopNav = container.querySelector('nav[aria-label="أقسام النظام الرئيسية"]')
    const systemTrigger = Array.from(desktopNav?.querySelectorAll('button') ?? []).find((button) =>
      button.textContent?.includes('النظام')
    )
    expect(systemTrigger).toBeTruthy()

    await act(async () => {
      systemTrigger?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })

    const panel = container.querySelector('#mega-nav-panel-platform-tools')
    const legacyLink = panel?.querySelector('a[href="/legacy-import"]')
    expect(legacyLink?.textContent).toContain('فحص النسخة القديمة')
    expect(legacyLink?.getAttribute('aria-current')).toBe('page')
  })

  it('switches cleanly between modules on click', async () => {
    const container = await renderNav(ALL_PERMISSIONS)
    const salesTrigger = Array.from(container.querySelectorAll('button')).find((b) =>
      b.textContent?.includes('البيع والتحصيل')
    )
    const purchasesTrigger = Array.from(container.querySelectorAll('button')).find((b) =>
      b.textContent?.includes('المشتريات')
    )

    await act(async () => {
      salesTrigger?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })
    expect(container.querySelector('#mega-nav-panel-sales')).toBeTruthy()

    await act(async () => {
      purchasesTrigger?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })
    expect(container.querySelector('#mega-nav-panel-sales')).toBeNull()
    expect(container.querySelector('#mega-nav-panel-purchases')).toBeTruthy()
  })

  it('keeps mobile navigation compact, permission-filtered, and keyboard dismissible', async () => {
    const container = await renderNav(['inventory.stock.view', 'inventory.history.view', 'inventory.count.view'])
    const mobileTrigger = container.querySelector<HTMLButtonElement>('[aria-controls="mobile-module-navigation"]')
    expect(mobileTrigger).toBeTruthy()

    await act(async () => {
      mobileTrigger?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })
    const mobilePanel = container.querySelector('#mobile-module-navigation')
    expect(mobilePanel).toBeTruthy()
    expect(mobilePanel?.textContent).toContain('المخزون')
    expect(mobilePanel?.textContent).not.toContain('الموظفون')

    const inventoryTrigger = Array.from(mobilePanel?.querySelectorAll('button') ?? []).find((button) =>
      button.textContent?.includes('المخزون')
    )
    await act(async () => {
      inventoryTrigger?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })
    expect(mobilePanel?.textContent).toContain('حركات يومية')
    expect(mobilePanel?.textContent).not.toContain('الصلاحية والتشغيلات')
    const auditGroup = Array.from(mobilePanel?.querySelectorAll('button') ?? []).find((button) =>
      button.textContent?.includes('الجرد والرقابة')
    )
    await act(async () => {
      auditGroup?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })
    expect(mobilePanel?.textContent).toContain('جلسات الجرد')
    await act(async () => {
      document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))
    })
    expect(container.querySelector('#mobile-module-navigation')).toBeNull()
    expect(document.activeElement).toBe(mobileTrigger)
  })
})
