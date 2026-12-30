import { afterEach, describe, expect, it, vi } from 'vitest'
import { cashFinancialApi } from '../services/cash-financial.api'
import { customersApi } from '@/modules/customers/public'

interface CapturedRequest {
  readonly url: string
  readonly method: string
  readonly body: Record<string, unknown> | null
}

function mockFetch(responseBody: unknown = {}) {
  const requests: CapturedRequest[] = []
  vi.stubGlobal(
    'fetch',
    vi.fn(async (url: string, init?: RequestInit) => {
      requests.push({
        url,
        method: init?.method ?? 'GET',
        body: init?.body ? (JSON.parse(String(init.body)) as Record<string, unknown>) : null,
      })
      return {
        ok: true,
        status: 200,
        headers: { get: () => null },
        json: async () => responseBody,
      }
    }),
  )
  return requests
}

afterEach(() => {
  vi.unstubAllGlobals()
})

describe('cash-financial API contracts', () => {
  it('reads the customer balance from the signed balance endpoint', async () => {
    const requests = mockFetch({
      customerId: 'c1',
      signedBalanceText: '-500',
      direction: 'Credit',
      owedAmountText: '0',
      creditAmountText: '500',
      creditLimitText: null,
    })
    const balance = await cashFinancialApi.customerBalance('c1')
    expect(requests[0].url).toBe('/api/cash-financial/customers/c1/balance')
    expect(balance.direction).toBe('Credit')
    expect(balance.creditAmountText).toBe('500')
    expect(balance.creditLimitText).toBeNull()
  })

  it('collects any amount without forcing allocations', async () => {
    const requests = mockFetch()
    await customersApi.collect({
      customerId: 'c1',
      storeLocationId: 'store-1',
      amountText: '1500',
      method: 'VodafoneCash',
      accountId: 'vodafone-1',
      idempotencyKey: 'key-1',
    })
    expect(requests[0].url).toBe('/api/cash-financial/collections')
    expect(requests[0].body).toMatchObject({ amountText: '1500', method: 'VodafoneCash' })
    expect(requests[0].body).not.toHaveProperty('allocations')
  })

  it('posts an expense immediately in one step with an optional description', async () => {
    const requests = mockFetch()
    await cashFinancialApi.createDocument({
      kind: 'Expense',
      categoryId: 'electricity',
      accountId: 'safe-1',
      businessDate: '2026-12-30',
      amountText: '500',
      description: null,
      idempotencyKey: 'key-2',
      postImmediately: true,
    })
    expect(requests[0].body).toMatchObject({ postImmediately: true, description: null, accountId: 'safe-1' })
  })

  it('creates an expense type by Arabic name only, without an English code', async () => {
    const requests = mockFetch()
    await cashFinancialApi.createCategory({
      kind: 'Expense',
      nameAr: 'كهربا',
      description: null,
      isOperatingResult: false,
      sortOrder: 1000,
    })
    expect(requests[0].body).toMatchObject({ nameAr: 'كهربا', description: null })
    expect(requests[0].body).not.toHaveProperty('code')
  })

  it('closes a shift without a drawer count instead of blocking the employee', async () => {
    const requests = mockFetch()
    await cashFinancialApi.closeShift('shift-1', { countedClosingText: null })
    expect(requests[0].url).toBe('/api/cash-financial/shifts/shift-1/close')
    expect(requests[0].body).toEqual({ countedClosingText: null })
  })
})
