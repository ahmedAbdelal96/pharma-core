import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { duplicateCleanupApi } from '../services/duplicate-cleanup.api'
import type { DuplicateMergeRequest } from '../types/duplicate-cleanup.types'
export function useDuplicateCandidates(entityType?:string){return useQuery({queryKey:['duplicates','candidates',entityType],queryFn:()=>duplicateCleanupApi.candidates(entityType),retry:false})}
export function useDuplicatePreview(entityType:string,loserId?:string,survivorId?:string){return useQuery({queryKey:['duplicates','preview',entityType,loserId,survivorId],queryFn:()=>duplicateCleanupApi.preview(entityType,loserId!,survivorId!),enabled:Boolean(loserId&&survivorId&&loserId!==survivorId),retry:false})}
export function useMergeDuplicates(){const client=useQueryClient();return useMutation({mutationFn:(request:DuplicateMergeRequest)=>duplicateCleanupApi.merge(request),onSuccess:()=>{void client.invalidateQueries({queryKey:['duplicates']});void client.invalidateQueries({queryKey:['products']});void client.invalidateQueries({queryKey:['customers']});void client.invalidateQueries({queryKey:['suppliers']})}})}
