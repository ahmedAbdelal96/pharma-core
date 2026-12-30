import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { inventoryApi } from '../services/inventory.api'
import type {
  AddStockCountLineRequest,
  ApproveOpeningCostRequest,
  BulkApproveOpeningCostRequest,
  ApproveWorkflowRequest,
  CreateOpeningBaselineRequest,
  CreateStockCountSessionRequest,
  CreateStockIdentityRequest,
  CreateStoreLocationDraftRequest,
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
  InventoryCostReviewRow,
  CreateInventoryShortageRequest,
  InventoryShortageMutationResponse,
  SetMinimumStockRequest,
  PostStockCountProductRequest,
} from '../types/inventory.types'

export const INVENTORY_QUERY_KEYS = {
  all: ['inventory'] as const,
  shortages: (params: { page?: number; pageSize?: number; storeId?: string; search?: string; status?: string }) => ['inventory', 'shortages', params] as const,
  stock: (params: QueryInventoryStockParams) => ['inventory', 'stock', params] as const,
  stockDetail: (productId: string) => ['inventory', 'stock-detail', productId] as const,
  stores: (params?: QueryStoreLocationsParams) => ['inventory', 'stores', params] as const,
  stockIdentities: (params?: QueryStockIdentitiesParams) => ['inventory', 'stock-identities', params] as const,
  openingBaselines: (params?: QueryOpeningBaselinesParams) => ['inventory', 'opening-baselines', params] as const,
  movements: (params?: QueryStockMovementsParams) => ['inventory', 'movements', params] as const,
  countSessions: (params?: QueryStockCountSessionsParams) => ['inventory', 'count-sessions', params] as const,
  countSession: (sessionId: string, params?: QueryStockCountLinesParams) => ['inventory', 'count-session', sessionId, params] as const,
  countProduct: (sessionId: string, productId: string) => ['inventory', 'count-product', sessionId, productId] as const,
  reconciliation: () => ['inventory', 'reconciliation'] as const,
  openingCostReview: (params: { page: number; pageSize: number; search?: string; storeId?: string; expiryFrom?: string; expiryTo?: string }) => ['inventory', 'opening-cost-review', params] as const,
}

export function useInventoryShortages(params: { page?: number; pageSize?: number; storeId?: string; search?: string; status?: string }) {
  return useQuery({ queryKey: INVENTORY_QUERY_KEYS.shortages(params), queryFn: () => inventoryApi.shortages(params) })
}
function useShortageMutation<T>(mutationFn: (request: T) => Promise<unknown>) {
  const client = useQueryClient()
  return useMutation({ mutationFn, onSuccess: () => { void client.invalidateQueries({ queryKey: ['inventory', 'shortages'] }); void client.invalidateQueries({ queryKey: ['inventory', 'stock'] }) } })
}
export function useSetMinimumStock() { return useShortageMutation((request: SetMinimumStockRequest) => inventoryApi.setMinimumStock(request)) }
export function useCreateInventoryShortage() {
  const client = useQueryClient()
  return useMutation<InventoryShortageMutationResponse, Error, CreateInventoryShortageRequest>({ mutationFn: request => inventoryApi.createShortage(request), onSuccess: () => { void client.invalidateQueries({ queryKey: ['inventory', 'shortages'] }) } })
}
export function useResolveInventoryShortage() { return useShortageMutation((request: { id: string; reason: string }) => inventoryApi.resolveShortage(request.id, request.reason)) }

// Queries
export function useInventoryStock(params: QueryInventoryStockParams) {
  return useQuery({
    queryKey: INVENTORY_QUERY_KEYS.stock(params),
    queryFn: () => inventoryApi.stock(params),
  })
}

export function useInventoryStockDetail(productId: string | undefined) {
  return useQuery({
    queryKey: INVENTORY_QUERY_KEYS.stockDetail(productId ?? ''),
    queryFn: () => inventoryApi.stockDetail(productId!),
    enabled: Boolean(productId),
  })
}

export function useInventoryStores(params: QueryStoreLocationsParams = { page: 1, pageSize: 50 }) {
  return useQuery({
    queryKey: INVENTORY_QUERY_KEYS.stores(params),
    queryFn: () => inventoryApi.stores(params),
  })
}

export function useStockIdentities(params: QueryStockIdentitiesParams = { page: 1, pageSize: 50 }) {
  return useQuery({
    queryKey: INVENTORY_QUERY_KEYS.stockIdentities(params),
    queryFn: () => inventoryApi.stockIdentities(params),
  })
}

export function useOpeningBaselines(params: QueryOpeningBaselinesParams = { page: 1, pageSize: 25 }) {
  return useQuery({
    queryKey: INVENTORY_QUERY_KEYS.openingBaselines(params),
    queryFn: () => inventoryApi.openingBaselines(params),
  })
}

export function useInventoryMovements(params: QueryStockMovementsParams = { page: 1, pageSize: 25 }) {
  return useQuery({
    queryKey: INVENTORY_QUERY_KEYS.movements(params),
    queryFn: () => inventoryApi.movements(params),
  })
}

export function useCountSessions(params: QueryStockCountSessionsParams = { page: 1, pageSize: 25 }) {
  return useQuery({
    queryKey: INVENTORY_QUERY_KEYS.countSessions(params),
    queryFn: () => inventoryApi.countSessions(params),
  })
}

export function useCountSession(sessionId: string | undefined, params?: QueryStockCountLinesParams) {
  return useQuery({
    queryKey: INVENTORY_QUERY_KEYS.countSession(sessionId ?? '', params),
    queryFn: () => inventoryApi.countSession(sessionId!, params),
    enabled: Boolean(sessionId),
  })
}

export function useInventoryReconciliation() {
  return useQuery({
    queryKey: INVENTORY_QUERY_KEYS.reconciliation(),
    queryFn: () => inventoryApi.reconciliation(),
  })
}

export function useOpeningCostReview(params: { page: number; pageSize: number; search?: string; storeId?: string; expiryFrom?: string; expiryTo?: string }) {
  return useQuery({ queryKey: INVENTORY_QUERY_KEYS.openingCostReview(params), queryFn: () => inventoryApi.openingCostReview(params) })
}

export function useOpeningCostApprovalHistory(params: { page: number; pageSize: number; search?: string; storeId?: string }) {
  return useQuery({ queryKey: ['inventory', 'opening-cost-approval-history', params], queryFn: () => inventoryApi.openingCostApprovalHistory(params) })
}

export function useApproveOpeningCost() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ row, request }: { row: InventoryCostReviewRow; request: ApproveOpeningCostRequest }) => inventoryApi.approveOpeningCost(row.costLayerId, request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'opening-cost-review'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'opening-cost-approval-history'] })
      void queryClient.invalidateQueries({ queryKey: ['reports', 'costing-summary'] })
      void queryClient.invalidateQueries({ queryKey: ['reports', 'inventory'] })
    },
  })
}

export function useApproveOpeningCosts() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: BulkApproveOpeningCostRequest) => inventoryApi.approveOpeningCosts(request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'opening-cost-review'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'opening-cost-approval-history'] })
      void queryClient.invalidateQueries({ queryKey: ['reports', 'costing-summary'] })
    },
  })
}

export function usePreviewOpeningCostImport() {
  return useMutation({ mutationFn: (file: File) => inventoryApi.previewOpeningCostImport(file) })
}

// Mutations
export function useCreateStore() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: CreateStoreLocationDraftRequest) => inventoryApi.createStore(request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stores'] })
    },
  })
}

export function useActivateStore() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ storeId, request }: { storeId: string; request: ApproveWorkflowRequest }) =>
      inventoryApi.activateStore(storeId, request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stores'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock'] })
    },
  })
}

export function useSetPrimaryStore() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ storeId, request }: { storeId: string; request: ApproveWorkflowRequest }) =>
      inventoryApi.setPrimaryStore(storeId, request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stores'] })
      void queryClient.invalidateQueries({ queryKey: ['sales', 'pos-context'] })
    },
  })
}

export function useCreateStockIdentity() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: CreateStockIdentityRequest) => inventoryApi.createStockIdentity(request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock-identities'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock-detail'] })
    },
  })
}

export function useCreateOpeningBaseline() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: CreateOpeningBaselineRequest) => inventoryApi.createOpeningBaseline(request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'opening-baselines'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'reconciliation'] })
    },
  })
}

export function useApproveOpeningBaseline() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ baselineId, request }: { baselineId: string; request: ApproveWorkflowRequest }) =>
      inventoryApi.approveOpeningBaseline(baselineId, request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'opening-baselines'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'reconciliation'] })
    },
  })
}

export function useActivateOpeningBaseline() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ baselineId, request }: { baselineId: string; request: ApproveWorkflowRequest }) =>
      inventoryApi.activateOpeningBaseline(baselineId, request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'opening-baselines'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock-detail'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock-identities'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'reconciliation'] })
    },
  })
}

export function usePostMovement() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: PostStockMovementRequest) => inventoryApi.postMovement(request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock-detail'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock-identities'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'movements'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'reconciliation'] })
    },
  })
}

export function useReverseMovement() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ movementId, request }: { movementId: string; request: ReverseStockMovementRequest }) =>
      inventoryApi.reverseMovement(movementId, request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock-detail'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock-identities'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'movements'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'reconciliation'] })
    },
  })
}

export function usePostTransfer() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: PostInventoryTransferRequest) => inventoryApi.postTransfer(request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock-detail'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock-identities'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'movements'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'reconciliation'] })
    },
  })
}

export function useCreateCountSession() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (request: CreateStockCountSessionRequest) => inventoryApi.createCountSession(request),
    onSuccess: () => {
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'count-sessions'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'reconciliation'] })
    },
  })
}

export function useAddCountLine() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ sessionId, request }: { sessionId: string; request: AddStockCountLineRequest }) =>
      inventoryApi.addCountLine(sessionId, request),
    onSuccess: (_, variables) => {
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'count-session', variables.sessionId] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'count-sessions'] })
    },
  })
}

export function useApproveCountSession() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ sessionId, request }: { sessionId: string; request: ApproveWorkflowRequest }) =>
      inventoryApi.approveCountSession(sessionId, request),
    onSuccess: (_, variables) => {
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'count-session', variables.sessionId] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'count-sessions'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock-detail'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock-identities'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'movements'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'reconciliation'] })
    },
  })
}

export function useCountProduct(sessionId: string | undefined, productId: string | undefined) {
  return useQuery({
    queryKey: INVENTORY_QUERY_KEYS.countProduct(sessionId ?? '', productId ?? ''),
    queryFn: () => inventoryApi.countProduct(sessionId!, productId!),
    enabled: Boolean(sessionId && productId),
    staleTime: 0,
    gcTime: 0,
  })
}

export function usePostCountProduct() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ sessionId, productId, request }: { sessionId: string; productId: string; request: PostStockCountProductRequest }) =>
      inventoryApi.postCountProduct(sessionId, productId, request),
    onSuccess: (_, variables) => {
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'count-session', variables.sessionId] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'count-sessions'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'count-product', variables.sessionId, variables.productId] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock-detail'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'stock-identities'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'movements'] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'reconciliation'] })
    },
  })
}


export function useCompleteCountSession() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ sessionId, reason }: { sessionId: string; reason?: string }) =>
      inventoryApi.completeCountSession(sessionId, reason),
    onSuccess: (_, variables) => {
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'count-session', variables.sessionId] })
      void queryClient.invalidateQueries({ queryKey: ['inventory', 'count-sessions'] })
    },
  })
}
