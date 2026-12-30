import { apiClient } from '@/common/api/api-client'
import type { PagedResult } from '../types/products.types'
import type { BulkPriceApplyResponse, BulkPricePreviewResponse, BulkPriceRowRequest, EnqueueLabelRequest, ProductAlternativeData, ProductLabelQueueItem, UpdateAlternativeDataRequest } from '../types/product-operations.types'
export const productOperationsApi={
 previewBulk:(rows:BulkPriceRowRequest[])=>apiClient.post<BulkPricePreviewResponse>('/products/prices/bulk/preview',{rows},{activity:'user'}),
 previewBulkCsv:(file:File)=>{const form=new FormData();form.append('file',file);return apiClient.post<BulkPricePreviewResponse>('/products/prices/bulk/preview-csv',form,{activity:'user'})},
 applyBulk:(request:{idempotencyKey:string;reason:string;rows:BulkPriceRowRequest[]})=>apiClient.post<BulkPriceApplyResponse>('/products/prices/bulk/apply',request,{activity:'user'}),
 labelQueue:(status='Pending',page=1,pageSize=100)=>apiClient.get<PagedResult<ProductLabelQueueItem>>(`/products/label-queue?status=${encodeURIComponent(status)}&page=${page}&pageSize=${pageSize}`,{activity:'user'}),
 enqueueLabel:(request:EnqueueLabelRequest)=>apiClient.post<ProductLabelQueueItem>('/products/label-queue',request,{activity:'user'}),
 enqueueLabels:(request:EnqueueLabelRequest[])=>apiClient.post<ProductLabelQueueItem[]>('/products/label-queue/batch',request,{activity:'user'}),
 markLabelsPrinted:(ids:string[])=>apiClient.post<{changedCount:number}>('/products/label-queue/mark-printed',{ids},{activity:'user'}),
 cancelLabels:(ids:string[])=>apiClient.post<{changedCount:number}>('/products/label-queue/cancel',{ids},{activity:'user'}),
 alternativeData:(productId:string)=>apiClient.get<ProductAlternativeData>(`/products/${productId}/alternative-data`,{activity:'user'}),
 updateAlternativeData:(productId:string,request:UpdateAlternativeDataRequest)=>apiClient.put<ProductAlternativeData>(`/products/${productId}/alternative-data`,request,{activity:'user'}),
}
