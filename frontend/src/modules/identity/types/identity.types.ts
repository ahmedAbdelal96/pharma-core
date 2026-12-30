export interface LoginRequest { username: string; password: string }
export interface ChangePasswordRequest { currentPassword: string; newPassword: string; confirmPassword: string }
export interface LoginResponse { userId: string; username: string; displayName: string; status: string; mustChangePassword: boolean; permissions: string[]; expiresAtUtc: string }
export interface RoleSummary { id: string; code: string; nameAr: string; nameEn: string }
export interface MeResponse { userId: string; username: string; displayName: string; status: string; mustChangePassword: boolean; permissions: string[]; roles: RoleSummary[]; maxSalesDiscountPercent?: string | null; maxSalesDiscountAmount?: string | null }
export interface SessionResponse { id: string; workstationName?: string; ipAddress?: string; createdAtUtc: string; lastSeenAtUtc: string; expiresAtUtc: string; isCurrent: boolean; isRevoked: boolean }
/** حدود خصم البيع كنصوص عشرية دقيقة. null = مفيش حد محدد في النوع ده. */
export interface UserResponse { id: string; username: string; displayName: string; status: string; isLocked: boolean; createdAtUtc: string; lastAuthenticatedAtUtc?: string; employeeId?: string; maxSalesDiscountPercent: string | null; maxSalesDiscountAmount: string | null; roles: RoleSummary[]; directPermissions: string[] }
export interface CreateUserRequest { username: string; displayName: string; employeeId?: string; roleIds?: string[]; maxSalesDiscountPercent?: string | null; maxSalesDiscountAmount?: string | null }
export interface UpdateUserRequest { displayName: string; employeeId?: string | null; maxSalesDiscountPercent?: string | null; maxSalesDiscountAmount?: string | null; clearMaxSalesDiscountPercent?: boolean; clearMaxSalesDiscountAmount?: boolean }
export interface CreateUserResult { user: UserResponse; temporaryPassword: string }
export interface ResetPasswordResult { userId: string; temporaryPassword: string }
export interface RoleResponse extends RoleSummary { isSystemRole: boolean; permissionCodes: string[] }
export interface PermissionResponse { id: string; code: string; nameAr: string; nameEn: string; module: string; sensitivity: string; isActive: boolean }
export interface PermissionEditorItem { permissionId: string; code: string; nameAr: string; nameEn: string; module: string; sensitivity: string; inheritedState: 'GRANT' | 'NONE'; directState: 'INHERIT' | 'GRANT' | 'DENY'; effectiveState: 'GRANT' | 'DENY'; source: 'ROLE' | 'DIRECT' | 'DEFAULT' | 'SCOPE_BLOCKED'; scopeStoreId?: number; scopeStatus: 'GLOBAL' | 'SCOPE_BLOCKED' }
export interface AuditEventResponse { id: string; occurredAtUtc: string; eventType: string; module: string; action: string; result: string; actorUserId?: string; actorDisplayName?: string; targetUserId?: string; targetDisplayName?: string; resourceType?: string; resourceId?: string; reason?: string; beforeJson?: string; afterJson?: string; correlationId?: string; workstationName?: string; ipAddress?: string }
export interface PagedResult<T> { items: T[]; page: number; pageSize: number; totalCount: number; totalPages?: number }
export interface SetPermissionOverrideRequest { isGranted?: boolean; reason?: string; scopeStoreId?: number }
