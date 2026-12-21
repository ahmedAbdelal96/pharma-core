export type EmploymentStatus = 'Active' | 'Suspended' | 'Retired' | 'Deactivated'
export type EmploymentStatusSource = 'Unknown' | 'Modern' | 'VerifiedLegacy'
export interface JobResponse { id: string; legacyJobId?: number; code: string; nameAr?: string; nameEn?: string; isActive: boolean }
export interface UserAccountSummary { id: string; username: string; displayName: string; status: string }
export interface EmployeeListResponse { id: string; legacyEmployeeId?: number; employeeCode?: string; nameAr: string; nameEn?: string; status: EmploymentStatus; statusSource: EmploymentStatusSource; job?: JobResponse; account?: UserAccountSummary; concurrencyToken: number; monthlySalaryText?: string | null }
export type EmployeeResponse = EmployeeListResponse & { phoneNumber?: string; hiredOn?: string; legacyIsActive: boolean; createdAtUtc: string; updatedAtUtc: string }
export interface MonthlySalaryPayment { id: string; financialDocumentId: string; amountText: string; paymentDate: string; status: string; movementId: string | null }
export interface MonthlySalaryEmployee { obligationId: string; employeeId: string; employeeName: string; employeeCode: string | null; agreedAmountText: string; paidAmountText: string; remainingAmountText: string; status: 'Paid' | 'Partial' | 'Unpaid'; payments: MonthlySalaryPayment[] }
export interface MonthlySalarySummary { year: number; month: number; agreedTotalText: string; paidTotalText: string; remainingTotalText: string; configuredEmployees: number; unknownSalaryEmployees: number; employees: MonthlySalaryEmployee[] }
export interface SalaryPaymentRequest { obligationId: string; accountId: string; amountText: string; paymentDate: string; idempotencyKey: string }
export type SalaryPaymentResponse = MonthlySalaryPayment
export interface EmployeeRequest { nameAr: string; employeeCode: string; nameEn?: string | null; phoneNumber?: string | null; hiredOn?: string | null; jobId?: string | null }
export interface UpdateEmployeeRequest extends EmployeeRequest { concurrencyToken: number }
export interface PagedResult<T> { items: T[]; page: number; pageSize: number; totalCount: number; totalPages?: number }
export interface ChangeStatusRequest { status: EmploymentStatus; concurrencyToken: number; reason: string }
export interface AuditEvent { id: string; occurredAtUtc: string; eventType: string; action: string; result: string; reason?: string; actorDisplayName?: string; beforeJson?: string; afterJson?: string }
