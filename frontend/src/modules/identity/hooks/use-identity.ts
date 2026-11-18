import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { identityApi } from '../services/identity.api'
import type { CreateUserRequest, CreateUserResult, SetPermissionOverrideRequest, UpdateUserRequest } from '../types/identity.types'

export function useUsers(search: string, page: number, pageSize: number) { return useQuery({ queryKey: ['identity', 'users', search, page, pageSize], queryFn: () => identityApi.users({ search, page, pageSize }) }) }
export function useUser(userId?: string) { return useQuery({ queryKey: ['identity', 'user', userId], queryFn: () => identityApi.user(userId!), enabled: Boolean(userId) }) }
export function useRoles() { return useQuery({ queryKey: ['identity', 'roles'], queryFn: identityApi.roles }) }
export function usePermissions() { return useQuery({ queryKey: ['identity', 'permissions'], queryFn: identityApi.permissions }) }
export function usePermissionEditor(userId?: string) { return useQuery({ queryKey: ['identity', 'permission-editor', userId], queryFn: () => identityApi.permissionEditor(userId!), enabled: Boolean(userId) }) }
export function useAudit(params: { search: string; page: number; pageSize: number; module: string; action: string; result: string; fromUtc: string; toUtc: string }) { return useQuery({ queryKey: ['identity', 'audit', params], queryFn: () => identityApi.audit(params) }) }
export function useSessions(userId?: string) { return useQuery({ queryKey: ['identity', 'sessions', userId], queryFn: () => identityApi.sessions(userId), enabled: Boolean(userId) }) }
export function useIdentityMutation<T>(mutationFn: (value: T) => Promise<unknown>) { const queryClient = useQueryClient(); return useMutation({ mutationFn, onSuccess: () => queryClient.invalidateQueries({ queryKey: ['identity'] }) }) }
export function useCreateUser() { const queryClient = useQueryClient(); return useMutation({ mutationFn: (request: CreateUserRequest): Promise<CreateUserResult> => identityApi.createUser(request), onSuccess: () => queryClient.invalidateQueries({ queryKey: ['identity'] }) }) }
export const useUpdateUser = () => useIdentityMutation(({ userId, request }: { userId: string; request: UpdateUserRequest }) => identityApi.updateUser(userId, request))
export const useSetPermission = () => useIdentityMutation(({ userId, permissionId, request }: { userId: string; permissionId: string; request: SetPermissionOverrideRequest }) => identityApi.setPermission(userId, permissionId, request))
export function useResetPassword() { const queryClient = useQueryClient(); return useMutation({ mutationFn: (userId: string) => identityApi.resetPassword(userId), onSuccess: () => queryClient.invalidateQueries({ queryKey: ['identity'] }) }) }
