import { useEffect, useRef } from 'react'
import { AlertTriangle, PackageSearch, Plus, Replace } from 'lucide-react'
import { ApiError } from '@/common/api/api-error'
import { Badge, Button, Dialog, DialogCancelButton, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, EmptyState, ErrorState } from '@/common/components'
import { usePosAlternatives } from '../hooks/use-sales'
import type { PosAlternativeItem, PosAlternativeUnit } from '../types/sales.types'

export interface PosAlternativesSource { productId:string; productNameAr:string; mode:'add'|'replace'; replaceKey?:string }
export function PosAlternativesDialog({source,storeId,onClose,onChoose}:{source:PosAlternativesSource|null;storeId?:string;onClose:()=>void;onChoose:(item:PosAlternativeItem,unit:PosAlternativeUnit,source:PosAlternativesSource)=>void}){
 const query=usePosAlternatives(source?.productId,storeId,Boolean(source))
 const returnFocus=useRef<HTMLElement|null>(null)
 useEffect(()=>{if(source){returnFocus.current=document.activeElement instanceof HTMLElement?document.activeElement:null}},[source])
 const close=()=>{onClose();window.setTimeout(()=>{const scanner=document.querySelector<HTMLInputElement>('input[placeholder*="F2"]');(scanner??returnFocus.current)?.focus();scanner?.select()},50)}
 if(!source) return null
 return <Dialog open onOpenChange={open=>!open&&close()} size="4xl"><DialogHeader onClose={close}><DialogTitle className="flex items-center gap-2"><PackageSearch className="size-5 text-primary"/>بدائل {source.productNameAr}</DialogTitle><DialogDescription>البديل بيظهر بس لو المادة الفعالة والتركيز والشكل موثقين ومتطابقين، والصنف نفسه قابل للبيع دلوقتي. ده مش إثبات تكافؤ علاجي؛ راجع العبوة وحالة العميل.</DialogDescription></DialogHeader>
 <DialogContent className="max-h-[72vh] space-y-4 overflow-y-auto">
 {query.isLoading?<p className="py-8 text-center text-sm text-muted-foreground">جاري البحث عن بدائل موثقة ومتاحة…</p>:query.isError?<ErrorState message={query.error instanceof ApiError?query.error.message:'تعذر تحميل البدائل.'} onRetry={()=>void query.refetch()}/>:query.data&&<>
  <div className="rounded-xl border border-warning/30 bg-warning-muted/40 p-3 text-sm"><p className="flex items-start gap-2 font-bold"><AlertTriangle className="mt-0.5 size-4 shrink-0"/>{query.data.messageAr}</p>{query.data.documentedMatchAr&&<p className="mt-1 text-muted-foreground">{query.data.documentedMatchAr}</p>}</div>
  {query.data.items.length===0?<EmptyState title={query.data.status==='NOT_DOCUMENTED'?'بيانات البدائل مش موثقة':'مفيش بديل متاح للبيع'} description={query.data.status==='NOT_DOCUMENTED'?'وثّق المادة والتركيز والشكل من صفحة الصنف الأول، وبعدين جرّب تاني. النظام مش هيخمن من الاسم.':'مفيش صنف بنفس المادة والتركيز والشكل وله رصيد وسعر قابل للبيع دلوقتي.'}/>:<div className="space-y-3">{query.data.items.map(item=><article key={item.product.product.id} className="rounded-xl border p-4"><div className="flex flex-wrap items-start justify-between gap-2"><div><h3 className="font-extrabold">{item.product.product.nameAr}</h3>{item.product.product.nameEn&&<p className="text-sm text-muted-foreground" dir="ltr">{item.product.product.nameEn}</p>}<p className="mt-1 text-sm font-semibold text-success">{item.matchSummaryAr}</p></div><Badge variant="success">متاح للبيع</Badge></div>
   {item.differencesAr.length>0&&<ul className="mt-2 list-disc space-y-1 ps-5 text-sm text-muted-foreground">{item.differencesAr.map(diff=><li key={diff}>{diff}</li>)}</ul>}
   <div className="mt-3 flex flex-wrap gap-2">{item.sellableUnits.map(unit=><Button key={unit.priceId} type="button" variant="outline" className="h-auto min-h-10 flex-col items-start gap-0.5 px-3 py-2 text-start" onClick={()=>{onChoose(item,unit,source);close()}}><span className="flex items-center gap-1 font-extrabold">{source.mode==='replace'?<Replace className="size-4"/>:<Plus className="size-4"/>}{source.mode==='replace'?'استبدل بـ':'ضيف'} {unit.unitNameAr} — {unit.priceText} ج.م</span><span className="text-xs font-normal text-muted-foreground">المتاح {unit.sellableQuantityText}{(unit.nearestExpiryDate??item.nearestExpiryDate)?` · أقرب صلاحية ${unit.nearestExpiryDate??item.nearestExpiryDate}`:''}</span></Button>)}</div>
  </article>)}</div>}
 </>}
 </DialogContent><DialogFooter><DialogCancelButton onClick={close}>رجوع للبيع</DialogCancelButton></DialogFooter></Dialog>
}
