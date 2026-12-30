import { act } from 'react'
import { createRoot } from 'react-dom/client'
import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { describe, expect, it, vi } from 'vitest'
import { PaymentPanel } from './PaymentPanel'

vi.mock('@/modules/identity', () => ({
  useCurrentUser: () => ({ data: { permissions: [] } }),
}))

vi.mock('../services/sales.api', () => ({
  salesApi: {
    checkoutContext: vi.fn(async () => ({
      currency: 'EGP',
      policy: 'test',
      accounts: [
        { id: 'instapay-1', type: 'InstaPay', name: 'Instapay الصيدلية', isDefault: true },
        { id: 'vodafone-1', type: 'VodafoneCash', name: 'Vodafone Cash الصيدلية', isDefault: true },
      ],
    })),
  },
}))

describe('PaymentPanel customer default', () => {
  it('switches to credit when a customer is selected and back to cash drawer when cleared', async () => {
    const onChange = vi.fn()
    const host = document.createElement('div')
    document.body.append(host)
    const root = createRoot(host)
    const client = new QueryClient({ defaultOptions: { queries: { retry: false } } })
    const render = async (preferredMethod: { method: 'CashDrawer' | 'Credit'; nonce: number }, customerId?: string) => {
      await act(async () => {
        root.render(
          <QueryClientProvider client={client}>
            <PaymentPanel
              storeId="store-1"
              customerId={customerId}
              customerName={customerId ? 'أحمد' : undefined}
              customerCreditEligible={Boolean(customerId)}
              totalText="100"
              onChange={onChange}
              preferredMethod={preferredMethod}
            />
          </QueryClientProvider>,
        )
      })
    }

    await render({ method: 'CashDrawer', nonce: 0 })
    expect(host.textContent).toContain('درج النقدية')
    expect(host.textContent).toContain('Instapay')
    expect(host.textContent).toContain('Vodafone Cash')

    onChange.mockClear()
    await render({ method: 'Credit', nonce: 1 }, 'customer-1')
    expect(onChange).toHaveBeenCalledWith(
      [{ method: 'Credit', amountText: '100' }],
      true,
      null,
    )
    expect(host.textContent).toContain('تسجيل الفاتورة آجل على حساب العميل')

    onChange.mockClear()
    await render({ method: 'CashDrawer', nonce: 2 })
    expect(onChange).toHaveBeenCalledWith([], true, null)
    expect(host.textContent).toContain('تحصيل نقدي مباشر على درج النقدية')

    await act(async () => root.unmount())
    host.remove()
  })
})
