import { describe, it, expect, afterEach } from 'vitest'
import { createRoot, type Root } from 'react-dom/client'
import { act } from 'react'
import { MemoryRouter } from 'react-router-dom'
import { TopMegaNav } from './TopMegaNav'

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
    expect(panel?.className).toContain('w-[min(18rem')
    const grid = panel?.querySelector('.grid')
    expect(grid?.className).toContain('grid-cols-1')
    expect(grid?.className).not.toContain('sm:grid-cols-2')
    expect(grid?.className).not.toContain('md:grid-cols-3')
    expect(panel?.textContent).toContain('شاشة البيع')
    expect(panel?.textContent).toContain('F9')
    expect(panel?.textContent).not.toContain('دليل العملاء')
    expect(panel?.textContent).not.toContain('الأدراج والحسابات المالية')
    // Descriptions must not be rendered in compact rows
    expect(panel?.textContent).not.toContain('بيع سريع بالباركود')
    expect(panel?.querySelectorAll('a')).toHaveLength(2)
    expect(panel?.querySelector('a')?.className).toContain('min-h-10')
    expect(panel?.querySelector('a')?.className).not.toContain('shadow')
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
    expect(twoColPanel?.className).toContain('w-[min(34rem')
    expect(twoColPanel?.querySelector('.grid')?.className).toContain('sm:grid-cols-2')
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
    expect(threeColPanel?.className).toContain('w-[min(46rem')
    expect(threeColPanel?.querySelector('.grid')?.className).toContain('md:grid-cols-3')
  })

  it('marks active destination with aria-current="page" and dismisses on Escape and outside click', async () => {
    const container = await renderNav(ALL_PERMISSIONS, '/platform')
    const platformTrigger = Array.from(container.querySelectorAll('button')).find((b) =>
      b.textContent?.includes('النظام والمنصة')
    )
    expect(platformTrigger).toBeTruthy()

    await act(async () => {
      platformTrigger?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })

    const panel = container.querySelector('#mega-nav-panel-platform-tools')
    expect(panel).toBeTruthy()
    const activeLink = panel?.querySelector('a[aria-current="page"]')
    expect(activeLink?.textContent).toContain('حالة الخادم وقاعدة البيانات')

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

  it('switches cleanly between modules on click', async () => {
    const container = await renderNav(ALL_PERMISSIONS)
    const salesTrigger = Array.from(container.querySelectorAll('button')).find((b) =>
      b.textContent?.includes('البيع والتحصيل')
    )
    const purchasesTrigger = Array.from(container.querySelectorAll('button')).find((b) =>
      b.textContent?.includes('المشتريات والتوريد')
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
})
