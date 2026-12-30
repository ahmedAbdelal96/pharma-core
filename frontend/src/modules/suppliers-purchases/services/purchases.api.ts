import { apiClient } from '@/common/api/api-client'
import type { StockIdentity } from '@/modules/inventory'
import type {
  CancelPurchaseRequest,
  CreatePurchaseRequest,
  CreatePurchaseStockIdentityRequest,
  CreateReceiptRequest,
  CreateReturnRequest,
  CreateSupplierAssociationRequest,
  CreateSupplierRequest,
  GoodsReceipt,
  LegacyPurchaseEvidence,
  PagedResult,
  PurchaseDocument,
  PurchaseReturn,
  QueryPurchasesRequest,
  QueryLegacyPurchaseEvidenceRequest,
  QuerySupplierAssociationsRequest,
  QuerySuppliersRequest,
  SavePurchaseRequest,
  SupplierAssociation,
  SupplierProductLookupItem,
  SupplierProductLookupResponse,
  SupplierSummary,
  UpdatePurchaseRequest,
  UpdateSupplierAssociationRequest,
  UpdateSupplierRequest,
} from '../types/purchases.types'

export const suppliersApi = {
  bulkLifecycle: (request: { supplierIds: string[]; lifecycle: 'Active' | 'Inactive' | 'Blocked'; reason: string }) => apiClient.post<{ changedCount: number }>('/suppliers/bulk-lifecycle', request),
  query: (params: QuerySuppliersRequest = {}) => {
    const search = new URLSearchParams()
    if (params.page) search.set('page', String(params.page))
    if (params.pageSize) search.set('pageSize', String(params.pageSize))
    if (params.search) search.set('search', params.search)
    if (params.lifecycle) search.set('lifecycle', params.lifecycle)
    const qs = search.toString()
    return apiClient.get<PagedResult<SupplierSummary>>(`/suppliers${qs ? `?${qs}` : ''}`)
  },

  get: (id: string) => apiClient.get<SupplierSummary>(`/suppliers/${id}`),

  create: (data: CreateSupplierRequest) => apiClient.post<SupplierSummary>('/suppliers', data),

  update: (id: string, data: UpdateSupplierRequest) => apiClient.put<SupplierSummary>(`/suppliers/${id}`, data),

  queryAssociations: (supplierId: string, params: QuerySupplierAssociationsRequest = {}) => {
    const search = new URLSearchParams()
    if (params.page) search.set('page', String(params.page))
    if (params.pageSize) search.set('pageSize', String(params.pageSize))
    if (params.isActive !== undefined) search.set('isActive', String(params.isActive))
    const qs = search.toString()
    return apiClient.get<PagedResult<SupplierAssociation>>(`/suppliers/${supplierId}/products${qs ? `?${qs}` : ''}`)
  },

  addAssociation: (supplierId: string, data: CreateSupplierAssociationRequest) =>
    apiClient.post<SupplierAssociation>(`/suppliers/${supplierId}/products`, data),

  updateAssociation: (supplierId: string, associationId: string, data: UpdateSupplierAssociationRequest) =>
    apiClient.put<SupplierAssociation>(`/suppliers/${supplierId}/products/${associationId}`, data),
}

export const purchasesApi = {
  queryLegacy: (params: QueryLegacyPurchaseEvidenceRequest = {}) => {
    const search = new URLSearchParams()
    if (params.page) search.set('page', String(params.page))
    if (params.pageSize) search.set('pageSize', String(params.pageSize))
    if (params.supplierId) search.set('supplierId', params.supplierId)
    if (params.from) search.set('from', params.from)
    if (params.to) search.set('to', params.to)
    if (params.kind) search.set('kind', params.kind)
    if (params.search) search.set('search', params.search)
    const qs = search.toString()
    return apiClient.get<PagedResult<LegacyPurchaseEvidence>>(`/purchases/legacy${qs ? `?${qs}` : ''}`)
  },

  query: (params: QueryPurchasesRequest = {}) => {
    const search = new URLSearchParams()
    if (params.page) search.set('page', String(params.page))
    if (params.pageSize) search.set('pageSize', String(params.pageSize))
    if (params.supplierId) search.set('supplierId', params.supplierId)
    if (params.status) search.set('status', params.status)
    const qs = search.toString()
    return apiClient.get<PagedResult<PurchaseDocument>>(`/purchases${qs ? `?${qs}` : ''}`)
  },

  get: (id: string) => apiClient.get<PurchaseDocument>(`/purchases/${id}`),

  /** Item search inside a purchase: name/barcode, prefilled public price + last discount for this supplier. */
  supplierProductLookup: async (supplierId: string, search: string): Promise<SupplierProductLookupResponse> => {
    const params = new URLSearchParams({ supplierId })
    if (search.trim()) params.set('search', search.trim())
    const result = await apiClient.get<SupplierProductLookupResponse | SupplierProductLookupItem[]>(`/purchases/supplier-product-lookup?${params.toString()}`, { activity: 'user' })
    return Array.isArray(result) ? { supplierId, items: result } : result
  },

  /** حفظ: posts stock and the supplier account in one operation. */
  save: (data: SavePurchaseRequest) => apiClient.post<PurchaseDocument>('/purchases/save', data, { activity: 'user' }),

  /** تعليق الفاتورة: held with no stock or supplier-account effect. */
  hold: (data: SavePurchaseRequest) => apiClient.post<PurchaseDocument>('/purchases/hold', data, { activity: 'user' }),

  deleteHeld: (id: string) => apiClient.delete<void>(`/purchases/${id}/held`, { activity: 'user' }),

  /** Permissioned edit of an already-posted invoice; the server adjusts stock/account safely and audits it. */
  updatePosted: (id: string, data: SavePurchaseRequest) => apiClient.put<PurchaseDocument>(`/purchases/${id}/posted`, data, { activity: 'user' }),

  create: (data: CreatePurchaseRequest) => apiClient.post<PurchaseDocument>('/purchases', data),

  update: (id: string, data: UpdatePurchaseRequest) => apiClient.put<PurchaseDocument>(`/purchases/${id}`, data),

  submit: (id: string) => apiClient.post<PurchaseDocument>(`/purchases/${id}/submit`, {}),

  approve: (id: string) => apiClient.post<PurchaseDocument>(`/purchases/${id}/approve`, {}),

  cancel: (id: string, data: CancelPurchaseRequest) => apiClient.post<PurchaseDocument>(`/purchases/${id}/cancel`, data),

  receive: (id: string, data: CreateReceiptRequest) => apiClient.post<GoodsReceipt>(`/purchases/${id}/receipts`, data),

  createStockIdentity: (purchaseId: string, data: CreatePurchaseStockIdentityRequest) =>
    apiClient.post<StockIdentity>(`/purchases/${purchaseId}/stock-identities`, data),

  getEligibleStockIdentities: (purchaseId: string) =>
    apiClient.get<StockIdentity[]>(`/purchases/${purchaseId}/eligible-stock-identities`),

  queryReceipts: (id: string, page = 1, pageSize = 25) =>
    apiClient.get<PagedResult<GoodsReceipt>>(`/purchases/${id}/receipts?page=${page}&pageSize=${pageSize}`),

  getReceipt: (purchaseId: string, receiptId: string) =>
    apiClient.get<GoodsReceipt>(`/purchases/${purchaseId}/receipts/${receiptId}`),

  recoverReceipt: (purchaseId: string, receiptId: string) =>
    apiClient.post<GoodsReceipt>(`/purchases/${purchaseId}/receipts/${receiptId}/recover`, {}),

  createReturn: (id: string, data: CreateReturnRequest) =>
    apiClient.post<PurchaseReturn>(`/purchases/${id}/returns`, data),

  queryReturns: (id: string, page = 1, pageSize = 25) =>
    apiClient.get<PagedResult<PurchaseReturn>>(`/purchases/${id}/returns?page=${page}&pageSize=${pageSize}`),

  getReturn: (purchaseId: string, returnId: string) =>
    apiClient.get<PurchaseReturn>(`/purchases/${purchaseId}/returns/${returnId}`),
}
