import { describe, expect, it, vi } from 'vitest'
import { ApiError } from './api-error'
import { apiClient } from './api-client'

describe('apiClient', () => {
  it('preserves the server correlation id on ProblemDetails errors', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue({
      ok: false,
      status: 503,
      headers: new Headers({ 'x-correlation-id': 'correlation-123' }),
      json: async () => ({ title: 'Unavailable', detail: 'Database is offline.' }),
    }))

    const request = apiClient.get('/platform/status')

    await expect(request).rejects.toBeInstanceOf(ApiError)
    await expect(request).rejects.toMatchObject({ status: 503, traceId: 'correlation-123' })
  })
})
