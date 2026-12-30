import type { BackendPagedResult } from '@/common/types/grid.types'
export interface Customer { id: string; code: string; nameAr: string; nameEn?: string | null; phone?: string | null; mobile?: string | null; telephone?: string | null; address?: string | null; legacySourceId?: string | null; legacyActiveRaw?: string | null; legacyDeletedRaw?: string | null; legacyLifecycleReviewRequired: boolean; isActive: boolean; creditEligible: boolean; creditLimitText?: string | null; createdAtUtc: string; updatedAtUtc: string; concurrencyToken: number }
export interface CreateCustomerRequest { code: string; nameAr: string; phone?: string | null; creditEligible: boolean; creditLimitText?: string | null }
export interface UpdateCustomerRequest { nameAr: string; phone?: string | null; isActive?: boolean | null; creditEligible?: boolean | null; creditLimitText?: string | null; clearCreditLimit?: boolean; concurrencyToken: number }
export interface CustomerReceivable { id: string; customerId: string; sourceDocumentId: string; originalAmountText: string; outstandingAmountText: string; createdAtUtc: string; updatedAtUtc: string; allocations: { id: string; accountMovementId: string; customerReceivableId: string; amountText: string; createdAtUtc: string }[] }
export type CustomerPage = BackendPagedResult<Customer>
export type CustomerReceivablePage = BackendPagedResult<CustomerReceivable>
export type CustomerCollectionMethod = 'CashDrawer' | 'InstaPay' | 'VodafoneCash' | 'Wallet'
/** المبلغ حر: جزئي أو كامل أو زيادة عن اللي عليه أو توريد مقدم. التوزيع على فواتير معينة اختياري ومش شرط للحفظ. */
export interface CustomerCollectionRequest { customerId: string; storeLocationId: string; amountText: string; method: CustomerCollectionMethod; accountId?: string | null; operatorReference?: string | null; idempotencyKey: string; allocations?: { customerReceivableId: string; amountText: string }[] }
