export type ProblemDetails = {
  title?: string
  detail?: string
  status?: number
  traceId?: string
  errors?: Record<string, string[]>
  decisionCodes?: string[]
  [key: string]: unknown
}
