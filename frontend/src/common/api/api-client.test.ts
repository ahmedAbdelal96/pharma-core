import { describe, expect, it, vi } from 'vitest'
import { ApiError } from './api-error'
import { apiClient } from './api-client'

describe('apiClient', () => {
  it('marks unclassified requests as background activity', async () => {
    const fetchMock = vi.fn().mockResolvedValue({ ok: true, status: 200, headers: new Headers(), json: async () => ({}) })
    vi.stubGlobal('fetch', fetchMock)
    await apiClient.get('/platform/status')
    expect(fetchMock.mock.calls[0]?.[1]).toMatchObject({ headers: expect.objectContaining({ 'X-PharmaCore-Activity': 'background' }) })
  })

  it('allows intentional user activity to be explicit', async () => {
    const fetchMock = vi.fn().mockResolvedValue({ ok: true, status: 200, headers: new Headers(), json: async () => ({}) })
    vi.stubGlobal('fetch', fetchMock)
    await apiClient.post('/auth/login', { username: 'owner', password: 'secret' }, { activity: 'user' })
    expect(fetchMock.mock.calls[0]?.[1]).toMatchObject({ headers: expect.objectContaining({ 'X-PharmaCore-Activity': 'user' }) })
  })

  it('returns null for a successful response with no content', async () => {
    vi.stubGlobal('fetch', vi.fn().mockResolvedValue({ ok: true, status: 204, headers: new Headers() }))

    await expect(apiClient.get('/legacy-import/workflows/latest')).resolves.toBeNull()
  })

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
