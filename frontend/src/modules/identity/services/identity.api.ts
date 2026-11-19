import { apiClient } from '@/common/api/api-client'
import type { AuditEventResponse, ChangePasswordRequest, CreateUserRequest, CreateUserResult, LoginRequest, LoginResponse, MeResponse, PermissionEditorItem, PermissionResponse, PagedResult, ResetPasswordResult, RoleResponse, SessionResponse, SetPermissionOverrideRequest, UpdateUserRequest, UserResponse } from '../types/identity.types'

export const identityApi = {
  login: (request: LoginRequest) => apiClient.post<LoginResponse>('/auth/login', request, { activity: 'user' }),
  logout: () => apiClient.post<void>('/auth/logout', undefined, { activity: 'user' }),
  me: () => apiClient.get<MeResponse>('/auth/me', { activity: 'background' }),
  changePassword: (request: ChangePasswordRequest) => apiClient.post<MeResponse>('/auth/change-password', request, { activity: 'user' }),
  sessions: (userId?: string) => apiClient.get<SessionResponse[]>(`/auth/sessions${userId ? `?userId=${encodeURIComponent(userId)}` : ''}`, { activity: 'background' }),
  revokeSession: (sessionId: string) => apiClient.post<void>(`/auth/sessions/${sessionId}/revoke`, undefined, { activity: 'user' }),
  revokeAllSessions: (userId: string) => apiClient.post<void>(`/auth/users/${userId}/sessions/revoke-all`, undefined, { activity: 'user' }),
  users: (params: { page: number; pageSize: number; search?: string; status?: string }) => apiClient.get<PagedResult<UserResponse>>(`/users?${new URLSearchParams({ page: String(params.page), pageSize: String(params.pageSize), ...(params.search ? { search: params.search } : {}), ...(params.status ? { status: params.status } : {}) })}`, { activity: 'background' }),
  user: (userId: string) => apiClient.get<UserResponse>(`/users/${userId}`, { activity: 'background' }),
  createUser: (request: CreateUserRequest) => apiClient.post<CreateUserResult>('/users', request, { activity: 'user' }),
  updateUser: (userId: string, request: UpdateUserRequest) => apiClient.put<UserResponse>(`/users/${userId}`, request, { activity: 'user' }),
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
