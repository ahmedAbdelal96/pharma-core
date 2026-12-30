import { beforeEach, describe, expect, it, vi } from 'vitest'

const apiClient = vi.hoisted(() => ({
  get: vi.fn(),
  post: vi.fn(),
  put: vi.fn(),
  delete: vi.fn(),
}))

vi.mock('@/common/api/api-client', () => ({ apiClient }))

import { customersApi } from '../services/customers.api'

describe('customers API contracts', () => {
  beforeEach(() => {
    vi.clearAllMocks()
    apiClient.put.mockResolvedValue({ id: 'c1' })
  })

  it('sends clearCreditLimit when the optional maximum is blanked', async () => {
    await customersApi.update('c1', {
      nameAr: 'عميل',
      creditEligible: true,
      creditLimitText: null,
      concurrencyToken: 7,
    })

    expect(apiClient.put).toHaveBeenCalledWith('/customers/c1', {
      nameAr: 'عميل',
      creditEligible: true,
      creditLimitText: null,
      concurrencyToken: 7,
      clearCreditLimit: true,
    })
  })

  it('does not clear the maximum when a limit is present or omitted', async () => {
    await customersApi.update('c1', {
      nameAr: 'عميل',
      creditLimitText: '10000',
      concurrencyToken: 7,
    })
    await customersApi.update('c1', {
      nameAr: 'عميل',
      concurrencyToken: 8,
    })

    expect(apiClient.put).toHaveBeenNthCalledWith(
      1,
      '/customers/c1',
      expect.objectContaining({ creditLimitText: '10000', clearCreditLimit: false }),
    )
    expect(apiClient.put).toHaveBeenNthCalledWith(
      2,
      '/customers/c1',
      expect.objectContaining({ clearCreditLimit: false }),
    )
  })
})
