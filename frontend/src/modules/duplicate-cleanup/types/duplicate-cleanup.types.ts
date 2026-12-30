export type DuplicateEntityType='Product'|'Customer'|'Supplier'
export interface DuplicateRecordSummary { id:string; code?:string|null; nameAr:string; nameEn?:string|null; phone?:string|null; status:string; legacySourceId?:string|null; updatedAtUtc:string }
export interface DuplicateCandidate { entityType:string; left:DuplicateRecordSummary; right:DuplicateRecordSummary; score:number; signalsAr:string[] }
export interface DuplicateImpact { key:string; labelAr:string; count:number; detailAr?:string|null }
export interface DuplicateConflict { key:string; labelAr:string; loserValue?:string|null; survivorValue?:string|null; choiceRequired:boolean }
export interface DuplicatePreview { entityType:string; loser:DuplicateRecordSummary; survivor:DuplicateRecordSummary; canMerge:boolean; blockersAr:string[]; warningsAr:string[]; impacts:DuplicateImpact[]; conflicts:DuplicateConflict[]; previewFingerprint:string }
export interface DuplicateMergeRequest { entityType:string; loserId:string; survivorId:string; idempotencyKey:string; reason:string; previewFingerprint:string; choices:Record<string,string> }
export interface DuplicateMergeResponse { mergeId:string; entityType:string; loserId:string; survivorId:string; wasReplay:boolean; repointCounts:Record<string,number>; messageAr:string }
