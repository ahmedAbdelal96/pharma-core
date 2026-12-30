import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { purchasesApi, suppliersApi } from '../services/purchases.api'
import type {
  CancelPurchaseRequest,
  CreatePurchaseRequest,
  CreatePurchaseStockIdentityRequest,
  CreateReceiptRequest,
  CreateReturnRequest,
  CreateSupplierAssociationRequest,
  CreateSupplierRequest,
  QueryPurchasesRequest,
  QueryLegacyPurchaseEvidenceRequest,
  QuerySupplierAssociationsRequest,
  QuerySuppliersRequest,
  SavePurchaseRequest,
  UpdatePurchaseRequest,
  UpdateSupplierAssociationRequest,
  UpdateSupplierRequest,
} from '../types/purchases.types'

export const purchasesKeys = {
  allSuppliers: ['suppliers'] as const,
  suppliersList: (params: QuerySuppliersRequest) => ['suppliers', 'list', params] as const,
  supplierDetail: (id: string) => ['suppliers', 'detail', id] as const,
  supplierAssociations: (id: string, params: QuerySupplierAssociationsRequest) =>
    ['suppliers', 'associations', id, params] as const,
  allPurchases: ['purchases'] as const,
  legacyPurchasesList: (params: QueryLegacyPurchaseEvidenceRequest) => ['purchases', 'legacy', params] as const,
  purchasesList: (params: QueryPurchasesRequest) => ['purchases', 'list', params] as const,
  purchaseDetail: (id: string) => ['purchases', 'detail', id] as const,
  receiptsList: (id: string, page: number) => ['purchases', 'receipts', id, page] as const,
  returnsList: (id: string, page: number) => ['purchases', 'returns', id, page] as const,
}

export function useLegacyPurchases(params: QueryLegacyPurchaseEvidenceRequest = {}) {
  return useQuery({
    queryKey: purchasesKeys.legacyPurchasesList(params),
    queryFn: () => purchasesApi.queryLegacy(params),
  })
}

export function useSuppliers(params: QuerySuppliersRequest = {}) {
  return useQuery({
    queryKey: purchasesKeys.suppliersList(params),
    queryFn: () => suppliersApi.query(params),
  })
}

export function useSupplier(id?: string) {
  return useQuery({
    queryKey: purchasesKeys.supplierDetail(id ?? ''),
    queryFn: () => suppliersApi.get(id!),
    enabled: Boolean(id),
  })
}

export function useSupplierAssociations(supplierId?: string, params: QuerySupplierAssociationsRequest = {}) {
  return useQuery({
    queryKey: purchasesKeys.supplierAssociations(supplierId ?? '', params),
    queryFn: () => suppliersApi.queryAssociations(supplierId!, params),
    enabled: Boolean(supplierId),
  })
}

export function useCreateSupplier() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (data: CreateSupplierRequest) => suppliersApi.create(data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: purchasesKeys.allSuppliers })
    },
  })
}

export function useUpdateSupplier() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: UpdateSupplierRequest }) => suppliersApi.update(id, data),
    onSuccess: (_, variables) => {
      queryClient.invalidateQueries({ queryKey: purchasesKeys.allSuppliers })
      queryClient.invalidateQueries({ queryKey: purchasesKeys.supplierDetail(variables.id) })
    },
  })
}

export function useAddSupplierAssociation() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ supplierId, data }: { supplierId: string; data: CreateSupplierAssociationRequest }) =>
      suppliersApi.addAssociation(supplierId, data),
    onSuccess: (_, variables) => {
      queryClient.invalidateQueries({ queryKey: ['suppliers', 'associations', variables.supplierId] })
      queryClient.invalidateQueries({ queryKey: purchasesKeys.supplierDetail(variables.supplierId) })
    },
  })
}

export function useUpdateSupplierAssociation() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({
      supplierId,
      associationId,
      data,
    }: {
      supplierId: string
      associationId: string
      data: UpdateSupplierAssociationRequest
    }) => suppliersApi.updateAssociation(supplierId, associationId, data),
    onSuccess: (_, variables) => {
      queryClient.invalidateQueries({ queryKey: ['suppliers', 'associations', variables.supplierId] })
    },
  })
}

export function usePurchases(params: QueryPurchasesRequest = {}) {
  return useQuery({
    queryKey: purchasesKeys.purchasesList(params),
    queryFn: () => purchasesApi.query(params),
  })
}

export function usePurchase(id?: string) {
  return useQuery({
    queryKey: purchasesKeys.purchaseDetail(id ?? ''),
    queryFn: () => purchasesApi.get(id!),
    enabled: Boolean(id),
  })
}

export function usePurchaseReceipts(purchaseId?: string, page = 1) {
  return useQuery({
    queryKey: purchasesKeys.receiptsList(purchaseId ?? '', page),
    queryFn: () => purchasesApi.queryReceipts(purchaseId!, page),
    enabled: Boolean(purchaseId),
  })
}

export function usePurchaseReturns(purchaseId?: string, page = 1) {
  return useQuery({
    queryKey: purchasesKeys.returnsList(purchaseId ?? '', page),
    queryFn: () => purchasesApi.queryReturns(purchaseId!, page),
    enabled: Boolean(purchaseId),
  })
}

export function useCreatePurchase() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (data: CreatePurchaseRequest) => purchasesApi.create(data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: purchasesKeys.allPurchases })
    },
  })
}

export function useUpdatePurchase() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: UpdatePurchaseRequest }) => purchasesApi.update(id, data),
    onSuccess: (_, variables) => {
      queryClient.invalidateQueries({ queryKey: purchasesKeys.allPurchases })
      queryClient.invalidateQueries({ queryKey: purchasesKeys.purchaseDetail(variables.id) })
    },
  })
}

export function useSubmitPurchase() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => purchasesApi.submit(id),
    onSuccess: (_, id) => {
      queryClient.invalidateQueries({ queryKey: purchasesKeys.allPurchases })
      queryClient.invalidateQueries({ queryKey: purchasesKeys.purchaseDetail(id) })
    },
  })
}

export function useApprovePurchase() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: (id: string) => purchasesApi.approve(id),
    onSuccess: (_, id) => {
      queryClient.invalidateQueries({ queryKey: purchasesKeys.allPurchases })
      queryClient.invalidateQueries({ queryKey: purchasesKeys.purchaseDetail(id) })
    },
  })
}

export function useCancelPurchase() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: CancelPurchaseRequest }) => purchasesApi.cancel(id, data),
    onSuccess: (_, variables) => {
      queryClient.invalidateQueries({ queryKey: purchasesKeys.allPurchases })
      queryClient.invalidateQueries({ queryKey: purchasesKeys.purchaseDetail(variables.id) })
    },
  })
}

export function useReceivePurchase() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: CreateReceiptRequest }) => purchasesApi.receive(id, data),
    onSuccess: (_, variables) => {
      queryClient.invalidateQueries({ queryKey: purchasesKeys.allPurchases })
      queryClient.invalidateQueries({ queryKey: purchasesKeys.purchaseDetail(variables.id) })
      queryClient.invalidateQueries({ queryKey: ['inventory', 'stock'] })
      queryClient.invalidateQueries({ queryKey: ['inventory', 'movements'] })
    },
  })
}

export function useRecoverPurchaseReceipt() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ purchaseId, receiptId }: { purchaseId: string; receiptId: string }) =>
      purchasesApi.recoverReceipt(purchaseId, receiptId),
    onSuccess: (_, variables) => {
      queryClient.invalidateQueries({ queryKey: purchasesKeys.allPurchases })
      queryClient.invalidateQueries({ queryKey: purchasesKeys.purchaseDetail(variables.purchaseId) })
      queryClient.invalidateQueries({ queryKey: ['inventory', 'stock'] })
    },
  })
}

export function useReturnPurchase() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ id, data }: { id: string; data: CreateReturnRequest }) => purchasesApi.createReturn(id, data),
    onSuccess: (_, variables) => {
      queryClient.invalidateQueries({ queryKey: purchasesKeys.allPurchases })
      queryClient.invalidateQueries({ queryKey: purchasesKeys.purchaseDetail(variables.id) })
      queryClient.invalidateQueries({ queryKey: ['inventory', 'stock'] })
      queryClient.invalidateQueries({ queryKey: ['inventory', 'movements'] })
    },
  })
}

export function useEligibleStockIdentities(purchaseId?: string) {
  return useQuery({
    queryKey: ['purchases', 'eligible-stock-identities', purchaseId],
    queryFn: () => purchasesApi.getEligibleStockIdentities(purchaseId!),
    enabled: Boolean(purchaseId),
  })
}

export function useCreatePurchaseStockIdentity() {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn: ({ purchaseId, data }: { purchaseId: string; data: CreatePurchaseStockIdentityRequest }) =>
      purchasesApi.createStockIdentity(purchaseId, data),
    onSuccess: (_, variables) => {
      queryClient.invalidateQueries({ queryKey: ['purchases', 'eligible-stock-identities', variables.purchaseId] })
      queryClient.invalidateQueries({ queryKey: ['inventory', 'stock-identities'] })
      queryClient.invalidateQueries({ queryKey: ['inventory', 'stock'] })
    },
  })
}

function useSavePurchaseMutation<T>(mutationFn: (value: T) => Promise<unknown>) {
  const queryClient = useQueryClient()
  return useMutation({
    mutationFn,
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: purchasesKeys.allPurchases })
      queryClient.invalidateQueries({ queryKey: purchasesKeys.allSuppliers })
      queryClient.invalidateQueries({ queryKey: ['inventory', 'stock'] })
      queryClient.invalidateQueries({ queryKey: ['inventory', 'movements'] })
    },
  })
}

export function useSavePurchase() { return useSavePurchaseMutation((data: SavePurchaseRequest) => purchasesApi.save(data)) }
export function useHoldPurchase() { return useSavePurchaseMutation((data: SavePurchaseRequest) => purchasesApi.hold(data)) }
export function useDeleteHeldPurchase() { return useSavePurchaseMutation((id: string) => purchasesApi.deleteHeld(id)) }
export function useUpdatePostedPurchase() { return useSavePurchaseMutation(({ id, data }: { id: string; data: SavePurchaseRequest }) => purchasesApi.updatePosted(id, data)) }
