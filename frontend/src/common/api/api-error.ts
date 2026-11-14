import type { ProblemDetails } from '@/common/types/api.types'

export class ApiError extends Error {
  readonly status: number
  readonly traceId?: string
  readonly problem: ProblemDetails

  constructor(status: number, problem: ProblemDetails) {
    super(problem.detail ?? problem.title ?? 'The request could not be completed.')
    this.name = 'ApiError'
    this.status = status
    this.traceId = problem.traceId
    this.problem = problem
  }
}
