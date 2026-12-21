import { apiClient } from '@/common/api/api-client'
import type { AuditEvent, ChangeStatusRequest, EmployeeRequest, EmployeeResponse, EmployeeListResponse, JobResponse, PagedResult, UpdateEmployeeRequest, UserAccountSummary, MonthlySalarySummary, SalaryPaymentRequest, SalaryPaymentResponse } from '../types/employees.types'
const queryString = (params: Record<string, string | number | boolean | undefined>) => new URLSearchParams(Object.entries(params).filter(([, value]) => value !== undefined && value !== '').map(([key, value]) => [key, String(value)])).toString()
export const employeesApi = {
  list: (params: { page: number; pageSize: number; search?: string; status?: string; jobId?: string; hasAccount?: boolean }, activity: 'user' | 'background' = 'background') => apiClient.get<PagedResult<EmployeeListResponse>>(`/employees?${queryString(params)}`, { activity }),
  get: (id: string) => apiClient.get<EmployeeResponse>(`/employees/${id}`, { activity: 'background' }),
  jobs: () => apiClient.get<JobResponse[]>('/employees/jobs', { activity: 'background' }),
  accounts: (params: { page?: number; pageSize?: number; search?: string } = {}) => apiClient.get<PagedResult<UserAccountSummary>>(`/employees/accounts?${queryString({ page: 1, pageSize: 25, ...params })}`, { activity: 'background' }),
  create: (request: EmployeeRequest) => apiClient.post<EmployeeResponse>('/employees', request, { activity: 'user' }),
  update: (id: string, request: UpdateEmployeeRequest) => apiClient.put<EmployeeResponse>(`/employees/${id}`, request, { activity: 'user' }),
  setMonthlySalary: (id: string, amountText: string | null, concurrencyToken: number, reason: string) => apiClient.put<EmployeeResponse>(`/employees/${id}/monthly-salary`, { amountText, concurrencyToken, reason }, { activity: 'user' }),
  monthlySalaries: (year: number, month: number) => apiClient.get<MonthlySalarySummary>(`/employees/salaries/monthly?year=${year}&month=${month}`, { activity: 'background' }),
  prepareMonthlySalaries: (year: number, month: number) => apiClient.post<MonthlySalarySummary>('/employees/salaries/monthly/prepare', { year, month }, { activity: 'user' }),
  paySalary: (request: SalaryPaymentRequest) => apiClient.post<SalaryPaymentResponse>('/employees/salaries/payments', request, { activity: 'user' }),
  changeStatus: (id: string, request: ChangeStatusRequest) => apiClient.post<EmployeeResponse>(`/employees/${id}/status`, request, { activity: 'user' }),
  linkAccount: (id: string, userAccountId: string, reason: string) => apiClient.post<void>(`/employees/${id}/account`, { userAccountId, reason }, { activity: 'user' }),
  unlinkAccount: (id: string, reason: string) => apiClient.delete<void>(`/employees/${id}/account?reason=${encodeURIComponent(reason)}`, { activity: 'user' }),
  history: (id: string, page = 1, pageSize = 25) => apiClient.get<PagedResult<AuditEvent>>(`/employees/${id}/history?page=${page}&pageSize=${pageSize}`, { activity: 'background' }),
}
