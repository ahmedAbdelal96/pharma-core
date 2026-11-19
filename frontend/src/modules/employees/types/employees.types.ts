export type EmploymentStatus = 'Active' | 'Suspended' | 'Retired' | 'Deactivated'
export type EmploymentStatusSource = 'Unknown' | 'Modern' | 'VerifiedLegacy'
export interface JobResponse { id: string; legacyJobId?: number; code: string; nameAr?: string; nameEn?: string; isActive: boolean }
export interface UserAccountSummary { id: string; username: string; displayName: string; status: string }
export interface EmployeeListResponse { id: string; legacyEmployeeId?: number; employeeCode?: string; nameAr: string; nameEn?: string; status: EmploymentStatus; statusSource: EmploymentStatusSource; job?: JobResponse; account?: UserAccountSummary; concurrencyToken: number }
export interface EmployeeResponse extends EmployeeListResponse { phoneNumber?: string; hiredOn?: string; legacyIsActive: boolean; createdAtUtc: string; updatedAtUtc: string }
export interface EmployeeRequest { nameAr: string; employeeCode: string; nameEn?: string | null; phoneNumber?: string | null; hiredOn?: string | null; jobId?: string | null }
export interface UpdateEmployeeRequest extends EmployeeRequest { concurrencyToken: number }
export interface PagedResult<T> { items: T[]; page: number; pageSize: number; totalCount: number; totalPages?: number }
export interface ChangeStatusRequest { status: EmploymentStatus; concurrencyToken: number; reason: string }
export interface AuditEvent { id: string; occurredAtUtc: string; eventType: string; action: string; result: string; reason?: string; actorDisplayName?: string; beforeJson?: string; afterJson?: string }
