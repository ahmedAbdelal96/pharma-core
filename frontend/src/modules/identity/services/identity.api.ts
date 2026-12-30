import { apiClient } from '@/common/api/api-client'
import type { AuditEventResponse, ChangePasswordRequest, CreateUserRequest, CreateUserResult, LoginRequest, LoginResponse, MeResponse, PermissionEditorItem, PermissionResponse, PagedResult, ResetPasswordResult, RoleResponse, SessionResponse, SetPermissionOverrideRequest, UpdateUserRequest, UserResponse } from '../types/identity.types'

type RawUser = Omit<UserResponse, 'maxSalesDiscountPercent' | 'maxSalesDiscountAmount'> & {
  maxSalesDiscountPercent?: string | number | null
  maxSalesDiscountPercentText?: string | number | null
  maxSalesDiscountAmount?: string | number | null
  maxSalesDiscountAmountText?: string | number | null
}

/** حدود الخصم بتفضل نصوص عشرية دقيقة حتى لو الـ backend بعتها أرقام أو بأسماء Text. */
export function normalizeUser(raw: RawUser): UserResponse {
  const percent = raw.maxSalesDiscountPercent ?? raw.maxSalesDiscountPercentText ?? null
  const amount = raw.maxSalesDiscountAmount ?? raw.maxSalesDiscountAmountText ?? null
  return {
    ...raw,
    maxSalesDiscountPercent: percent === null || percent === '' ? null : String(percent),
    maxSalesDiscountAmount: amount === null || amount === '' ? null : String(amount),
  }
}

export const identityApi = {
  login: (request: LoginRequest) => apiClient.post<LoginResponse>('/auth/login', request, { activity: 'user' }),
  logout: () => apiClient.post<void>('/auth/logout', undefined, { activity: 'user' }),
  me: () => apiClient.get<MeResponse>('/auth/me', { activity: 'background' }),
  changePassword: (request: ChangePasswordRequest) => apiClient.post<MeResponse>('/auth/change-password', request, { activity: 'user' }),
  sessions: (userId?: string) => apiClient.get<SessionResponse[]>(`/auth/sessions${userId ? `?userId=${encodeURIComponent(userId)}` : ''}`, { activity: 'background' }),
  revokeSession: (sessionId: string) => apiClient.post<void>(`/auth/sessions/${sessionId}/revoke`, undefined, { activity: 'user' }),
  revokeAllSessions: (userId: string) => apiClient.post<void>(`/auth/users/${userId}/sessions/revoke-all`, undefined, { activity: 'user' }),
  users: async (params: { page: number; pageSize: number; search?: string; status?: string }): Promise<PagedResult<UserResponse>> => { const page = await apiClient.get<PagedResult<RawUser>>(`/users?${new URLSearchParams({ page: String(params.page), pageSize: String(params.pageSize), ...(params.search ? { search: params.search } : {}), ...(params.status ? { status: params.status } : {}) })}`, { activity: 'background' }); return { ...page, items: page.items.map(normalizeUser) } },
  user: async (userId: string): Promise<UserResponse> => normalizeUser(await apiClient.get<RawUser>(`/users/${userId}`, { activity: 'background' })),
  createUser: async (request: CreateUserRequest): Promise<CreateUserResult> => { const result = await apiClient.post<{ user: RawUser; temporaryPassword: string }>('/users', request, { activity: 'user' }); return { ...result, user: normalizeUser(result.user) } },
  updateUser: async (userId: string, request: UpdateUserRequest): Promise<UserResponse> => normalizeUser(await apiClient.put<RawUser>(`/users/${userId}`, {
    ...request,
    // الخانة الفاضية في شاشة الحدود معناها مسح الحد، مش إبقاء الحد القديم.
    clearMaxSalesDiscountPercent: request.clearMaxSalesDiscountPercent ?? request.maxSalesDiscountPercent === null,
    clearMaxSalesDiscountAmount: request.clearMaxSalesDiscountAmount ?? request.maxSalesDiscountAmount === null,
  }, { activity: 'user' })),
  disableUser: (userId: string) => apiClient.post<void>(`/users/${userId}/disable`, undefined, { activity: 'user' }),
  reactivateUser: (userId: string) => apiClient.post<void>(`/users/${userId}/reactivate`, undefined, { activity: 'user' }),
  resetPassword: (userId: string) => apiClient.post<ResetPasswordResult>(`/users/${userId}/reset-password`, undefined, { activity: 'user' }),
  assignRole: (userId: string, roleId: string) => apiClient.post<void>(`/users/${userId}/roles/${roleId}`, undefined, { activity: 'user' }),
  removeRole: (userId: string, roleId: string) => apiClient.delete<void>(`/users/${userId}/roles/${roleId}`, { activity: 'user' }),
  permissionEditor: (userId: string) => apiClient.get<PermissionEditorItem[]>(`/users/${userId}/permissions`, { activity: 'background' }),
  setPermission: (userId: string, permissionId: string, request: SetPermissionOverrideRequest) => apiClient.put<void>(`/users/${userId}/permissions/${permissionId}`, request, { activity: 'user' }),
  roles: () => apiClient.get<RoleResponse[]>('/roles', { activity: 'background' }),
  permissions: () => apiClient.get<PermissionResponse[]>('/roles/permissions', { activity: 'background' }),
  audit: (params: { page: number; pageSize: number; search?: string; module?: string; action?: string; result?: string; fromUtc?: string; toUtc?: string; employeeId?: string }) => apiClient.get<PagedResult<AuditEventResponse>>(`/audit?${new URLSearchParams({ page: String(params.page), pageSize: String(params.pageSize), ...(params.search ? { search: params.search } : {}), ...(params.module ? { module: params.module } : {}), ...(params.action ? { action: params.action } : {}), ...(params.result ? { result: params.result } : {}), ...(params.fromUtc ? { fromUtc: params.fromUtc } : {}), ...(params.toUtc ? { toUtc: params.toUtc } : {}), ...(params.employeeId ? { employeeId: params.employeeId } : {}) })}`, { activity: 'background' }),
}
