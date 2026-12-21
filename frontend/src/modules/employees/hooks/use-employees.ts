import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { employeesApi } from '../services/employees.api'
import type { ChangeStatusRequest, EmployeeRequest, UpdateEmployeeRequest, SalaryPaymentRequest } from '../types/employees.types'
export function useEmployees(params: { page: number; pageSize: number; search: string; status?: string; jobId?: string; hasAccount?: boolean }, activity: 'user' | 'background' = 'background') { return useQuery({ queryKey: ['employees', 'list', params], queryFn: () => employeesApi.list(params, activity) }) }
export function useEmployee(id?: string) { return useQuery({ queryKey: ['employees', 'detail', id], queryFn: () => employeesApi.get(id!), enabled: Boolean(id) }) }
export function useEmployeeJobs() { return useQuery({ queryKey: ['employees', 'jobs'], queryFn: employeesApi.jobs }) }
export function useEmployeeAccounts(enabled = true) { return useQuery({ queryKey: ['employees', 'accounts'], queryFn: () => employeesApi.accounts(), enabled }) }
export function useEmployeeHistory(id?: string, enabled = true) { return useQuery({ queryKey: ['employees', 'history', id], queryFn: () => employeesApi.history(id!), enabled: Boolean(id) && enabled }) }
function useEmployeeMutation<T>(mutationFn: (value: T) => Promise<unknown>) { const client = useQueryClient(); return useMutation({ mutationFn, onSuccess: () => client.invalidateQueries({ queryKey: ['employees'] }) }) }
export function useCreateEmployee() { return useEmployeeMutation((request: EmployeeRequest) => employeesApi.create(request)) }
export function useUpdateEmployee() { return useEmployeeMutation(({ id, request }: { id: string; request: UpdateEmployeeRequest }) => employeesApi.update(id, request)) }
export function useSetMonthlySalary() { return useEmployeeMutation(({ id, amountText, concurrencyToken, reason }: { id: string; amountText: string | null; concurrencyToken: number; reason: string }) => employeesApi.setMonthlySalary(id, amountText, concurrencyToken, reason)) }
export function useMonthlySalaries(year: number, month: number) { return useQuery({ queryKey: ['employees', 'salaries', year, month], queryFn: () => employeesApi.monthlySalaries(year, month), enabled: year >= 2000 && month >= 1 && month <= 12 }) }
export function usePrepareMonthlySalaries() { const client = useQueryClient(); return useMutation({ mutationFn: ({ year, month }: { year: number; month: number }) => employeesApi.prepareMonthlySalaries(year, month), onSuccess: (_, value) => client.invalidateQueries({ queryKey: ['employees', 'salaries', value.year, value.month] }) }) }
export function usePaySalary() { const client = useQueryClient(); return useMutation({ mutationFn: (request: SalaryPaymentRequest) => employeesApi.paySalary(request), onSuccess: () => client.invalidateQueries({ queryKey: ['employees', 'salaries'] }) }) }
export function useChangeEmployeeStatus() { return useEmployeeMutation(({ id, request }: { id: string; request: ChangeStatusRequest }) => employeesApi.changeStatus(id, request)) }
export function useLinkEmployeeAccount() { return useEmployeeMutation(({ id, userAccountId, reason }: { id: string; userAccountId: string; reason: string }) => employeesApi.linkAccount(id, userAccountId, reason)) }
export function useUnlinkEmployeeAccount() { return useEmployeeMutation(({ id, reason }: { id: string; reason: string }) => employeesApi.unlinkAccount(id, reason)) }
