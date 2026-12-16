export type PlatformStatusResponse = {
  productName: string
  environment: string
  databaseProvider: string
  databaseConnected: boolean
  checkedAtUtc: string
}

export type PlatformBusinessTime = {
  businessDate: string
  timeZoneId: string
  currentTimeUtc: string
}

export type PlatformLogLevel = 'Information' | 'Warning' | 'Error' | 'Critical' | 'Debug' | 'Trace'

export type PlatformLog = {
  id: string
  timestampUtc: string
  level: PlatformLogLevel | string
  category: string
  eventId: number
  message: string
  exceptionType?: string
  exceptionMessage?: string
  httpMethod?: string
  requestPath?: string
  statusCode?: number | null
  durationMs?: number | null
  correlationId?: string
  userId?: string
}

export type PlatformLogSummary = {
  total: number
  information: number
  warning: number
  error: number
  critical: number
  other: number
}

export type PlatformLogsResponse = {
  items: readonly PlatformLog[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
  summary: PlatformLogSummary
  date: string
}

export type PlatformLogDay = {
  date: string
  entryCount: number
}
