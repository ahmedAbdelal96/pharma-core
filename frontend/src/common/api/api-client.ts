import { ApiError } from './api-error'
import type { ProblemDetails } from '@/common/types/api.types'

const apiBaseUrl = (import.meta.env.VITE_API_BASE_URL as string | undefined) ?? '/api'

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`${apiBaseUrl}${path}`, {
    ...init,
    headers: { Accept: 'application/json', ...init?.headers },
  })

  if (!response.ok) {
    let problem: ProblemDetails = {}
    try {
      problem = (await response.json()) as ProblemDetails
    } catch {
      problem = { title: 'The server returned an unexpected response.' }
    }
    problem.traceId ??= response.headers.get('x-correlation-id') ?? undefined
    throw new ApiError(response.status, problem)
  }

  return (await response.json()) as T
}

export const apiClient = {
  get: <T>(path: string, init?: RequestInit) => request<T>(path, { ...init, method: 'GET' }),
}
