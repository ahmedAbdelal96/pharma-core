import { ApiError } from './api-error'
import type { ProblemDetails } from '@/common/types/api.types'

const apiBaseUrl = (import.meta.env.VITE_API_BASE_URL as string | undefined) ?? '/api'
export type ApiActivity = 'user' | 'background'
export type ApiRequestInit = RequestInit & { readonly activity?: ApiActivity }

async function request<T>(path: string, init?: ApiRequestInit): Promise<T> {
  const { activity = 'background', ...fetchInit } = init ?? {}
  const response = await fetch(`${apiBaseUrl}${path}`, {
    ...fetchInit,
    credentials: 'include',
    headers: { Accept: 'application/json', ...(fetchInit.body && !(fetchInit.body instanceof FormData) ? { 'Content-Type': 'application/json' } : {}), ...(activity ? { 'X-PharmaCore-Activity': activity } : {}), ...fetchInit.headers },
  })

  if (!response.ok) {
    const problem = await response.json().catch(() => ({ title: 'The server returned an unexpected response.' })) as ProblemDetails
    problem.traceId ??= response.headers.get('x-correlation-id') ?? undefined
    throw new ApiError(response.status, problem)
  }

  if (response.status === 204) return undefined as T
  return (await response.json()) as T
}

export const apiClient = {
  get: <T>(path: string, init?: ApiRequestInit) => request<T>(path, { ...init, method: 'GET' }),
  download: async (path: string, init?: ApiRequestInit): Promise<{ blob: Blob; filename: string }> => {
    const { activity = 'background', ...fetchInit } = init ?? {}
    const response = await fetch(`${apiBaseUrl}${path}`, { ...fetchInit, method: 'GET', credentials: 'include', headers: { Accept: '*/*', ...(activity ? { 'X-PharmaCore-Activity': activity } : {}), ...fetchInit.headers } })
    if (!response.ok) {
      const problem = await response.json().catch(() => ({ title: 'The server returned an unexpected response.' })) as ProblemDetails
      problem.traceId ??= response.headers.get('x-correlation-id') ?? undefined
      throw new ApiError(response.status, problem)
    }
    const disposition = response.headers.get('content-disposition') ?? ''
    const filename = disposition.match(/filename="?([^";]+)"?/i)?.[1] ?? 'report.csv'
    return { blob: await response.blob(), filename }
  },
  post: <T>(path: string, body?: unknown, init?: ApiRequestInit) => request<T>(path, { ...init, method: 'POST', body: body === undefined ? undefined : body instanceof FormData ? body : JSON.stringify(body) }),
  put: <T>(path: string, body?: unknown, init?: ApiRequestInit) => request<T>(path, { ...init, method: 'PUT', body: body === undefined ? undefined : JSON.stringify(body) }),
  delete: <T>(path: string, init?: ApiRequestInit) => request<T>(path, { ...init, method: 'DELETE' }),
}
