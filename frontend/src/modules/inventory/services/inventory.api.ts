import { apiClient } from '@/common/api/api-client'
import type {
  AddStockCountLineRequest,
  ApproveOpeningCostRequest,
  BulkApproveOpeningCostRequest,
  ApproveWorkflowRequest,
  CreateOpeningBaselineRequest,
  CreateStockCountSessionRequest,
  CreateStockIdentityRequest,
  CreateStoreLocationDraftRequest,
  InventoryReconciliation,
  InventoryCostReviewPage,
  InventoryCostApprovalHistoryPage,
  OpeningCostImportPreview,
  InventoryStockDetail,
  InventoryStockPage,
  OpeningBaseline,
  OpeningBaselinePage,
  PostInventoryTransferRequest,
  PostStockMovementRequest,
  QueryInventoryStockParams,
  QueryOpeningBaselinesParams,
  QueryStockCountLinesParams,
  QueryStockCountSessionsParams,
  QueryStockIdentitiesParams,
  QueryStockMovementsParams,
  QueryStoreLocationsParams,
  ReverseStockMovementRequest,
  StockCountSession,
  StockCountSessionPage,
  StockIdentity,
  StockIdentityPage,
  StockMovement,
  StockMovementPage,
  StoreLocation,
  StoreLocationPage,
  InventoryShortagesPage,
  InventoryShortageItem,
  SetMinimumStockRequest,
  PostStockCountProductRequest,
  StockCountProductDetail,
  StockCountProductPostResult,
  CreateInventoryShortageRequest,
  MinimumStock,
  InventoryShortageMutationResponse,
} from '../types/inventory.types'

const queryString = (params: Record<string, string | number | undefined | null>) =>
  new URLSearchParams(
    Object.entries(params)
      .filter(([, value]) => value !== undefined && value !== null && value !== '')
      .map(([key, value]) => [key, String(value)])
  ).toString()

export const inventoryApi = {
  shortages: (params: { page?: number; pageSize?: number; storeId?: string; search?: string; status?: string }) =>
    apiClient.get<InventoryShortagesPage>(`/inventory/shortages?${queryString(params)}`, { activity: 'background' }),
  setMinimumStock: (request: SetMinimumStockRequest) => apiClient.put<MinimumStock>('/inventory/minimum-stock', request),
  createShortage: (request: CreateInventoryShortageRequest) => apiClient.post<InventoryShortageMutationResponse>('/inventory/shortages', request),
    createPosShortage: (request: CreateInventoryShortageRequest) => apiClient.post<InventoryShortageMutationResponse>('/inventory/shortages/pos', request),
  resolveShortage: (id: string, reason: string) => apiClient.post<InventoryShortageItem>(`/inventory/shortages/${id}/resolve`, { reason }),
  linkShortagesToPurchaseDraft: (request: { shortageId: string; purchaseDocumentId: string; purchaseLineId: string; quantityText: string }[]) => apiClient.post<void>('/inventory/shortages/purchase-draft-links', request),
  // Stock overview & details
  stock: (params: QueryInventoryStockParams) =>
    apiClient.get<InventoryStockPage>(`/inventory/stock?${queryString(params as Record<string, string | number | undefined>)}`, {
      activity: 'background',
    }),

  stockDetail: (productId: string) =>
    apiClient.get<InventoryStockDetail>(`/inventory/stock/${productId}`, {
      activity: 'background',
    }),

  // Stores
  stores: (params: QueryStoreLocationsParams) =>
    apiClient.get<StoreLocationPage>(`/inventory/stores?${queryString(params as Record<string, string | number | undefined>)}`, {
      activity: 'background',
    }),

  createStore: (request: CreateStoreLocationDraftRequest) =>
    apiClient.post<StoreLocation>('/inventory/stores', request),

  activateStore: (storeId: string, request: ApproveWorkflowRequest) =>
    apiClient.post<StoreLocation>(`/inventory/stores/${storeId}/activate`, request),

  setPrimaryStore: (storeId: string, request: ApproveWorkflowRequest) =>
    apiClient.post<StoreLocation>(`/inventory/stores/${storeId}/set-primary`, request),

  // Stock identities (positions & evidence)
  stockIdentities: (params: QueryStockIdentitiesParams) =>
    apiClient.get<StockIdentityPage>(
      `/inventory/stock-identities?${queryString(params as Record<string, string | number | undefined>)}`,
      { activity: 'background' }
    ),

  createStockIdentity: (request: CreateStockIdentityRequest) =>
    apiClient.post<StockIdentity>('/inventory/stock-identities', request),

  // Opening balances
  openingBaselines: (params: QueryOpeningBaselinesParams) =>
    apiClient.get<OpeningBaselinePage>(
      `/inventory/opening-balances?${queryString(params as Record<string, string | number | undefined>)}`,
      { activity: 'background' }
    ),

  createOpeningBaseline: (request: CreateOpeningBaselineRequest) =>
    apiClient.post<OpeningBaseline>('/inventory/opening-balances', request),

  approveOpeningBaseline: (baselineId: string, request: ApproveWorkflowRequest) =>
    apiClient.post<OpeningBaseline>(`/inventory/opening-balances/${baselineId}/approve`, request),

  activateOpeningBaseline: (baselineId: string, request: ApproveWorkflowRequest) =>
    apiClient.post<OpeningBaseline>(`/inventory/opening-balances/${baselineId}/activate`, request),

  // Stock movements
  movements: (params: QueryStockMovementsParams) =>
    apiClient.get<StockMovementPage>(
      `/inventory/movements?${queryString(params as Record<string, string | number | undefined>)}`,
      { activity: 'background' }
    ),

  postMovement: (request: PostStockMovementRequest) =>
    apiClient.post<StockMovement>('/inventory/movements', request),

  reverseMovement: (movementId: string, request: ReverseStockMovementRequest) =>
    apiClient.post<StockMovement>(`/inventory/movements/${movementId}/reverse`, request),

  // Store transfers
  postTransfer: (request: PostInventoryTransferRequest) =>
    apiClient.post<StockMovement>('/inventory/transfers', request),

  // Physical counts
  countSessions: (params: QueryStockCountSessionsParams) =>
    apiClient.get<StockCountSessionPage>(
      `/inventory/count-sessions?${queryString(params as Record<string, string | number | undefined>)}`,
      { activity: 'background' }
    ),

  countSession: (sessionId: string, params?: QueryStockCountLinesParams) =>
    apiClient.get<StockCountSession>(
      `/inventory/count-sessions/${sessionId}?${queryString((params ?? {}) as Record<string, string | number | undefined>)}`,
      { activity: 'background' }
    ),

  createCountSession: (request: CreateStockCountSessionRequest) =>
    apiClient.post<StockCountSession>('/inventory/count-sessions', request),

  addCountLine: (sessionId: string, request: AddStockCountLineRequest) =>
    apiClient.post<StockCountSession>(`/inventory/count-sessions/${sessionId}/lines`, request),

  // فتح صنف واحد في الجرد: سطور الصلاحية والرصيد المتوقع وبصمته
  countProduct: (sessionId: string, productId: string) =>
    apiClient.get<StockCountProductDetail>(
      `/inventory/count-sessions/${sessionId}/products/${productId}`,
      { activity: 'user' }
    ),

  // حفظ جرد صنف واحد فورًا من غير ما نقفل الجلسة
  postCountProduct: (sessionId: string, productId: string, request: PostStockCountProductRequest) =>
    apiClient.post<StockCountProductPostResult>(
      `/inventory/count-sessions/${sessionId}/products/${productId}/post`,
      request,
      { activity: 'user' }
    ),

  approveCountSession: (sessionId: string, request: ApproveWorkflowRequest) =>
    apiClient.post<StockCountSession>(`/inventory/count-sessions/${sessionId}/approve`, request),

  // إنهاء جلسة الجرد بعد حفظ الأصناف؛ كل صنف محفوظ مرحّل أصلًا
  completeCountSession: (sessionId: string, reason?: string) =>
    apiClient.post<StockCountSession>(`/inventory/count-sessions/${sessionId}/complete`, { reason: reason?.trim() || null }, { activity: 'user' }),

  // Reconciliation
  reconciliation: () =>
    apiClient.get<InventoryReconciliation>('/inventory/reconciliation', {
      activity: 'background',
    }),

  openingCostReview: (params: { page: number; pageSize: number; search?: string; storeId?: string; expiryFrom?: string; expiryTo?: string }) =>
    apiClient.get<InventoryCostReviewPage>(`/inventory/cost-review/opening?${queryString(params)}`, { activity: 'background' }),

  openingCostApprovalHistory: (params: { page: number; pageSize: number; search?: string; storeId?: string }) =>
    apiClient.get<InventoryCostApprovalHistoryPage>(`/inventory/cost-review/opening/history?${queryString(params)}`, { activity: 'background' }),

  approveOpeningCost: (costLayerId: string, request: ApproveOpeningCostRequest) =>
    apiClient.post<{ costLayerId: string; status: string; message?: string; approvedAmountText?: string }>(`/inventory/cost-review/opening/${costLayerId}/approve`, request),

  approveOpeningCosts: (request: BulkApproveOpeningCostRequest) =>
    apiClient.post<{ items: { costLayerId: string; status: string; message?: string; approvedAmountText?: string }[]; approvedCount: number; needsReviewCount: number }>('/inventory/cost-review/opening/approve-bulk', request),
  previewOpeningCostImport: (file: File) => {
    const form = new FormData(); form.append('file', file)
    return apiClient.post<OpeningCostImportPreview>('/inventory/cost-review/opening/import/preview', form)
  },
}
