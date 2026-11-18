import { apiClient } from '@/common/api/api-client'
import type { AuditEventResponse, ChangePasswordRequest, CreateUserRequest, CreateUserResult, LoginRequest, LoginResponse, MeResponse, PermissionEditorItem, PermissionResponse, PagedResult, ResetPasswordResult, RoleResponse, SessionResponse, SetPermissionOverrideRequest, UpdateUserRequest, UserResponse } from '../types/identity.types'

export const identityApi = {
  login: (request: LoginRequest) => apiClient.post<LoginResponse>('/auth/login', request),
  logout: () => apiClient.post<void>('/auth/logout'),
  me: () => apiClient.get<MeResponse>('/auth/me'),
  changePassword: (request: ChangePasswordRequest) => apiClient.post<MeResponse>('/auth/change-password', request),
  sessions: (userId?: string) => apiClient.get<SessionResponse[]>(`/auth/sessions${userId ? `?userId=${encodeURIComponent(userId)}` : ''}`),
  revokeSession: (sessionId: string) => apiClient.post<void>(`/auth/sessions/${sessionId}/revoke`),
  revokeAllSessions: (userId: string) => apiClient.post<void>(`/auth/users/${userId}/sessions/revoke-all`),
  users: (params: { page: number; pageSize: number; search?: string; status?: string }) => apiClient.get<PagedResult<UserResponse>>(`/users?${new URLSearchParams({ page: String(params.page), pageSize: String(params.pageSize), ...(params.search ? { search: params.search } : {}), ...(params.status ? { status: params.status } : {}) })}`),
  user: (userId: string) => apiClient.get<UserResponse>(`/users/${userId}`),
  createUser: (request: CreateUserRequest) => apiClient.post<CreateUserResult>('/users', request),
  updateUser: (userId: string, request: UpdateUserRequest) => apiClient.put<UserResponse>(`/users/${userId}`, request),
  disableUser: (userId: string) => apiClient.post<void>(`/users/${userId}/disable`),
  reactivateUser: (userId: string) => apiClient.post<void>(`/users/${userId}/reactivate`),
  resetPassword: (userId: string) => apiClient.post<ResetPasswordResult>(`/users/${userId}/reset-password`),
  assignRole: (userId: string, roleId: string) => apiClient.post<void>(`/users/${userId}/roles/${roleId}`),
  removeRole: (userId: string, roleId: string) => apiClient.delete<void>(`/users/${userId}/roles/${roleId}`),
  permissionEditor: (userId: string) => apiClient.get<PermissionEditorItem[]>(`/users/${userId}/permissions`),
  setPermission: (userId: string, permissionId: string, request: SetPermissionOverrideRequest) => apiClient.put<void>(`/users/${userId}/permissions/${permissionId}`, request),
  roles: () => apiClient.get<RoleResponse[]>('/roles'),
  permissions: () => apiClient.get<PermissionResponse[]>('/roles/permissions'),
  audit: (params: { page: number; pageSize: number; search?: string }) => apiClient.get<PagedResult<AuditEventResponse>>(`/audit?${new URLSearchParams({ page: String(params.page), pageSize: String(params.pageSize), ...(params.search ? { search: params.search } : {}) })}`),
}
