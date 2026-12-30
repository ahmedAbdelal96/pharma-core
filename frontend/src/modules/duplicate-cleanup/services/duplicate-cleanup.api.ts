import { apiClient } from '@/common/api/api-client'
import type { DuplicateCandidate, DuplicateMergeRequest, DuplicateMergeResponse, DuplicatePreview } from '../types/duplicate-cleanup.types'
const qs=(p:Record<string,string|number|undefined>)=>new URLSearchParams(Object.entries(p).filter(([,v])=>v!==undefined&&v!=='').map(([k,v])=>[k,String(v)])).toString()
export const duplicateCleanupApi={
 candidates:(entityType?:string,limit=100)=>apiClient.get<DuplicateCandidate[]>(`/duplicates/candidates?${qs({entityType,limit})}`,{activity:'user'}),
 preview:(entityType:string,loserId:string,survivorId:string)=>apiClient.get<DuplicatePreview>(`/duplicates/preview?${qs({entityType,loserId,survivorId})}`,{activity:'user'}),
 merge:(request:DuplicateMergeRequest)=>apiClient.post<DuplicateMergeResponse>('/duplicates/merge',request,{activity:'user'}),
}
