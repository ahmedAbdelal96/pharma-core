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

export type FieldAcceptanceStatus = 'Pass' | 'Fail' | 'Unknown' | 'ManualPending' | string
export interface BackupStatusEvidence { isConfigured:boolean; isReadable:boolean; state?:string|null; startedAtUtc?:string|null; finishedAtUtc?:string|null; offsiteConfigured:boolean; errorCode?:string|null; messageAr:string }
export interface FieldAcceptanceItem { code:string; titleAr:string; descriptionAr:string; status:FieldAcceptanceStatus; evidenceAr:string; href?:string|null; requiresAttestation:boolean; attestationResult?:string|null; attestationNote?:string|null; attestedByUserId?:string|null; attestedAtUtc?:string|null }
export interface FieldAcceptanceResponse { businessDate:string; timeZoneId:string; decision:'Go'|'NoGo'|string; decisionAr:string; passedCount:number; failedCount:number; unknownCount:number; manualPendingCount:number; backup:BackupStatusEvidence; items:FieldAcceptanceItem[] }
export interface FieldAcceptanceAttestationRequest { result:'Passed'|'Failed'|'Pending'; note?:string|null }
