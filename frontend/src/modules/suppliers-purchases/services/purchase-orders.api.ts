import { apiClient } from '@/common/api/api-client'
import type { PagedResult } from '../types/purchases.types'
import type { CreatePurchaseOrdersRequest, PurchaseOrder, PurchaseOrderSuggestionsResponse, ReceivePurchaseOrderRequest, ReceivePurchaseOrderResponse, UpdatePurchaseOrderRequest } from '../types/purchase-orders.types'
const qs=(params:Record<string,string|number|undefined|null>)=>new URLSearchParams(Object.entries(params).filter(([,v])=>v!==undefined&&v!==null&&v!=='').map(([k,v])=>[k,String(v)])).toString()
export const purchaseOrdersApi={
 suggestions:(storeId?:string)=>apiClient.get<PurchaseOrderSuggestionsResponse>(`/purchase-orders/suggestions?${qs({storeId})}`,{activity:'user'}),
 create:(request:CreatePurchaseOrdersRequest)=>apiClient.post<PurchaseOrder[]>('/purchase-orders',request,{activity:'user'}),
 query:(params:{status?:string;supplierId?:string;page?:number;pageSize?:number}={})=>apiClient.get<PagedResult<PurchaseOrder>>(`/purchase-orders?${qs(params)}`,{activity:'background'}),
 get:(id:string)=>apiClient.get<PurchaseOrder>(`/purchase-orders/${id}`,{activity:'user'}),
 update:(id:string,request:UpdatePurchaseOrderRequest)=>apiClient.put<PurchaseOrder>(`/purchase-orders/${id}`,request,{activity:'user'}),
 send:(id:string)=>apiClient.post<PurchaseOrder>(`/purchase-orders/${id}/send`,undefined,{activity:'user'}),
 cancel:(id:string,reason:string)=>apiClient.post<PurchaseOrder>(`/purchase-orders/${id}/cancel`,{reason},{activity:'user'}),
 closeShort:(id:string,reason:string)=>apiClient.post<PurchaseOrder>(`/purchase-orders/${id}/close-short`,{reason},{activity:'user'}),
 receive:(id:string,request:ReceivePurchaseOrderRequest)=>apiClient.post<ReceivePurchaseOrderResponse>(`/purchase-orders/${id}/receive`,request,{activity:'user'}),
}
