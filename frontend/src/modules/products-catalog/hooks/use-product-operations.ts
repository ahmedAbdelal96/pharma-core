import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { productOperationsApi } from '../services/product-operations.api'
import type { BulkPriceRowRequest, EnqueueLabelRequest, UpdateAlternativeDataRequest } from '../types/product-operations.types'
export function useLabelQueue(status='Pending',enabled=true){return useQuery({queryKey:['products','label-queue',status],queryFn:()=>productOperationsApi.labelQueue(status),enabled,retry:false})}
export function useProductOperationsMutations(){
 const client=useQueryClient(); const invalidate=()=>{void client.invalidateQueries({queryKey:['products']})}
 return {
  previewBulk:useMutation({mutationFn:(rows:BulkPriceRowRequest[])=>productOperationsApi.previewBulk(rows)}),
  previewBulkCsv:useMutation({mutationFn:(file:File)=>productOperationsApi.previewBulkCsv(file)}),
  applyBulk:useMutation({mutationFn:(request:{idempotencyKey:string;reason:string;rows:BulkPriceRowRequest[]})=>productOperationsApi.applyBulk(request),onSuccess:invalidate}),
  enqueueLabel:useMutation({mutationFn:(request:EnqueueLabelRequest)=>productOperationsApi.enqueueLabel(request),onSuccess:invalidate}),
  enqueueLabels:useMutation({mutationFn:(request:EnqueueLabelRequest[])=>productOperationsApi.enqueueLabels(request),onSuccess:invalidate}),
  markPrinted:useMutation({mutationFn:(ids:string[])=>productOperationsApi.markLabelsPrinted(ids),onSuccess:invalidate}),
  cancelLabels:useMutation({mutationFn:(ids:string[])=>productOperationsApi.cancelLabels(ids),onSuccess:invalidate}),
 }
}
export function useAlternativeData(productId?:string,enabled=true){return useQuery({queryKey:['products','alternative-data',productId],queryFn:()=>productOperationsApi.alternativeData(productId!),enabled:Boolean(productId)&&enabled,retry:false})}
export function useUpdateAlternativeData(){const client=useQueryClient();return useMutation({mutationFn:({productId,request}:{productId:string;request:UpdateAlternativeDataRequest})=>productOperationsApi.updateAlternativeData(productId,request),onSuccess:(_,v)=>{void client.invalidateQueries({queryKey:['products','alternative-data',v.productId]});void client.invalidateQueries({queryKey:['products']})}})}
