import type { BackendPagedResult } from '@/common/types/grid.types'
export interface Customer { id: string; code: string; nameAr: string; phone?: string | null; isActive: boolean; creditEligible: boolean; creditLimitText?: string | null; createdAtUtc: string; updatedAtUtc: string; concurrencyToken: number }
export interface CreateCustomerRequest { code: string; nameAr: string; phone?: string | null; creditEligible: boolean; creditLimitText?: string | null }
export interface UpdateCustomerRequest { nameAr: string; phone?: string | null; isActive?: boolean | null; creditEligible?: boolean | null; creditLimitText?: string | null; concurrencyToken: number }
export interface CustomerReceivable { id: string; customerId: string; sourceDocumentId: string; originalAmountText: string; outstandingAmountText: string; createdAtUtc: string; updatedAtUtc: string; allocations: { id: string; accountMovementId: string; customerReceivableId: string; amountText: string; createdAtUtc: string }[] }
export type CustomerPage = BackendPagedResult<Customer>
export type CustomerReceivablePage = BackendPagedResult<CustomerReceivable>
export interface CustomerCollectionRequest { customerId: string; storeLocationId: string; amountText: string; method: string; accountId?: string | null; operatorReference?: string | null; idempotencyKey: string; allocations: { customerReceivableId: string; amountText: string }[] }
