import { describe, it, expect, vi, beforeEach, afterEach } from 'vitest'
import { createRoot } from 'react-dom/client'
import { act } from 'react'
import { MemoryRouter } from 'react-router-dom'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { TopBar } from './TopBar'
import { Sidebar } from './Sidebar'

function renderWithProviders(ui: React.ReactNode) {
  const queryClient = new QueryClient({
    defaultOptions: {
      queries: {
        retry: false,
      },
    },
  })
  return (
    <QueryClientProvider client={queryClient}>
      {ui}
    </QueryClientProvider>
  )
}

describe('Pharmacy Layout Components', () => {
  beforeEach(() => {
    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue({
        ok: true,
        headers: new Headers(),
        json: async () => ({
          productName: 'PharmaCore',
          databaseProvider: 'PostgreSQL',
          environment: 'Development',
          databaseConnected: true,
          checkedAtUtc: '2026-11-15T12:00:00Z',
        }),
      })
    )
  })

  afterEach(() => {
    vi.unstubAllGlobals()
  })

  it('renders TopBar with brand, branch, user, and top navigation modules', async () => {
    const host = document.createElement('div')
    document.body.append(host)

    await act(async () => {
      createRoot(host).render(
        renderWithProviders(
          <MemoryRouter>
            <TopBar
              pharmacyName="صيدلية النور"
              branchName="فرع المعادي"
              userName="الصيدلي المناوب"
              userRole="صيدلي"
            />
          </MemoryRouter>
        )
      )
    })

    expect(host.textContent).toContain('PharmaCore')
    expect(host.textContent).toContain('الصيدلي المناوب')
    expect(host.textContent).toContain('المخزون')
    expect(host.textContent).toContain('المشتريات')
    expect(host.querySelector('a[href="/products"]')).toBeNull()

    // Click on user dropdown trigger to open menu and assert branch / pharmacy name
    const userDropdownBtn = host.querySelector('button[aria-label="قائمة المستخدم والنظام"]')
    expect(userDropdownBtn).toBeTruthy()
    await act(async () => {
      userDropdownBtn?.dispatchEvent(new MouseEvent('click', { bubbles: true }))
    })

    expect(host.textContent).toContain('صيدلية النور')
    expect(host.textContent).toContain('فرع المعادي')
  })

  it('renders Sidebar with organized groups and items', async () => {
    const host = document.createElement('div')
    document.body.append(host)

    const handleClick = vi.fn()

    await act(async () => {
      createRoot(host).render(
        renderWithProviders(
          <MemoryRouter initialEntries={['/platform']}>
            <Sidebar collapsed={false} onItemClick={handleClick} />
          </MemoryRouter>
        )
      )
    })

    // Navigation groups
    expect(host.textContent).toContain('المنصة والنظام')

    // Navigation items
    expect(host.textContent).not.toContain('سجل تشغيل المنصة')
    expect(host.textContent).not.toContain('معاينة المكونات الأساسية')
  })

  it('renders Sidebar in collapsed mode (icon rail) without group labels', async () => {
    const host = document.createElement('div')
    document.body.append(host)

    await act(async () => {
      createRoot(host).render(
        renderWithProviders(
          <MemoryRouter initialEntries={['/template']}>
            <Sidebar collapsed={true} />
          </MemoryRouter>
        )
      )
    })

    // Group labels are hidden in collapsed mode
    expect(host.textContent).not.toContain('المنصة والنظام')

    // But icons with tooltips (titles) exist
    const links = host.querySelectorAll('a[title]')
    expect(links.length).toBeGreaterThan(0)
    expect(links[0].getAttribute('title')).toBeTruthy()
  })
})
