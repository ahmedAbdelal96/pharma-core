import { act } from 'react'
import { createRoot, type Root } from 'react-dom/client'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { afterEach, describe, expect, it, vi } from 'vitest'
import { CustomerReceivablesDialog } from '../components/CustomerReceivablesDialog'
import type { Customer } from '../types/customers.types'

const customer: Customer = {
  id: 'c1',
  code: 'C-1',
  nameAr: 'عميل التجربة',
  phone: null,
  legacyLifecycleReviewRequired: false,
  isActive: true,
  creditEligible: true,
  creditLimitText: '10000',
  createdAtUtc: '2026-12-30T00:00:00Z',
  updatedAtUtc: '2026-12-30T00:00:00Z',
  concurrencyToken: 1,
}

let root: Root | null = null
let host: HTMLDivElement | null = null

afterEach(() => {
  act(() => root?.unmount())
  host?.remove()
  root = null
  host = null
  vi.unstubAllGlobals()
})

async function flush() {
  await act(async () => {
    await new Promise((resolve) => setTimeout(resolve, 0))
  })
}

// The dialog loads the balance through React Query; under a loaded CI box two
// flushes are not always enough, so wait for the expected text instead.
async function waitForText(text: string) {
  for (let attempt = 0; attempt < 200; attempt += 1) {
    if (host?.textContent?.includes(text)) return
    await flush()
  }
  throw new Error(`Timed out waiting for text: ${text}`)
}

function setInputValue(input: HTMLInputElement, value: string) {
  const setter = Object.getOwnPropertyDescriptor(window.HTMLInputElement.prototype, 'value')?.set
  act(() => {
    setter?.call(input, value)
    input.dispatchEvent(new Event('input', { bubbles: true }))
  })
}

describe('customer account collection dialog', () => {
  it('shows عليه with the limit, previews قبل/بعد, and collects an overpayment without allocations', async () => {
    const posts: { url: string; body: Record<string, unknown> }[] = []
    let balanceReads = 0
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string, init?: RequestInit) => {
        const respond = (body: unknown) => ({
          ok: true,
          status: 200,
          headers: { get: () => null },
          json: async () => body,
        })
        if (url.includes('/balance')) {
          balanceReads += 1
          return respond(
            balanceReads === 1
              ? { customerId: 'c1', signedBalanceText: '1000', direction: 'Owes', owedAmountText: '1000', creditAmountText: '0', creditLimitText: '10000' }
              : { customerId: 'c1', signedBalanceText: '-500', direction: 'Credit', owedAmountText: '0', creditAmountText: '500', creditLimitText: '10000' },
          )
        }
        if (url.includes('/receivables')) {
          return respond({ items: [], page: 1, pageSize: 25, totalCount: 0, totalPages: 0 })
        }
        if (url.includes('/collections')) {
          posts.push({ url, body: JSON.parse(String(init?.body)) as Record<string, unknown> })
          return respond({})
        }
        return respond({})
      }),
    )

    host = document.createElement('div')
    document.body.append(host)
    root = createRoot(host)
    const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    await act(async () => {
      root?.render(
        <QueryClientProvider client={queryClient}>
          <CustomerReceivablesDialog open customer={customer} storeId="store-1" canCollect onOpenChange={() => undefined} />
        </QueryClientProvider>,
      )
    })
    await waitForText('عليه 1000 ج.م')

    expect(host.textContent).toContain('عليه')
    expect(host.textContent).toContain('أقصى مبلغ يبقى عليه')
    expect(host.textContent).toContain('قبل:')
    expect(host.textContent).toContain('عليه 1000 ج.م')
    expect(host.textContent).toContain('التوزيع على فواتير معينة اختياري')

    const amount = host.querySelector<HTMLInputElement>('#customer-collection-amount')
    expect(amount).not.toBeNull()
    setInputValue(amount!, '1500')
    await flush()
    expect(host.textContent).toContain('بعد:')
    expect(host.textContent).toContain('له 500 ج.م')

    const save = Array.from(host.querySelectorAll('button')).find((button) => button.textContent?.includes('حفظ تحصيل 1500'))
    expect(save).toBeDefined()
    await act(async () => save?.click())
    await flush()
    await flush()

    expect(posts).toHaveLength(1)
    expect(posts[0].body).toMatchObject({ customerId: 'c1', amountText: '1500', method: 'CashDrawer', accountId: null })
    expect(posts[0].body).not.toHaveProperty('allocations')
    expect(host.textContent).toContain('حساب العميل بقى: له 500 ج.م')
  }, 30_000)

  it('سداد كامل fills the exact owed amount', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn(async (url: string) => ({
        ok: true,
        status: 200,
        headers: { get: () => null },
        json: async () =>
          url.includes('/balance')
            ? { customerId: 'c1', signedBalanceText: '750.50', direction: 'Owes', owedAmountText: '750.50', creditAmountText: '0', creditLimitText: null }
            : { items: [], page: 1, pageSize: 25, totalCount: 0, totalPages: 0 },
      })),
    )
    host = document.createElement('div')
    document.body.append(host)
    root = createRoot(host)
    const queryClient = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    await act(async () => {
      root?.render(
        <QueryClientProvider client={queryClient}>
          <CustomerReceivablesDialog open customer={{ ...customer, creditLimitText: null }} storeId="store-1" canCollect onOpenChange={() => undefined} />
        </QueryClientProvider>,
      )
    })
    await waitForText('750.50')

    expect(host.textContent).toContain('بدون حد — الحساب مفتوح')
    const full = Array.from(host.querySelectorAll('button')).find((button) => button.textContent?.includes('سداد كامل'))
    await act(async () => full?.click())
    await flush()
    expect(host.querySelector<HTMLInputElement>('#customer-collection-amount')?.value).toBe('750.50')
    expect(host.textContent).toContain('بعد:')
    expect(host.textContent).toContain('خالص')
  }, 30_000)
})
