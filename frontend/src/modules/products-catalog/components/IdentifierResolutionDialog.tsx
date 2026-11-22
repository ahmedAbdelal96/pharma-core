import { AlertTriangle, CheckCircle2, X } from 'lucide-react'
import { Badge, BidiText, Button, Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/common/components'
import type { ProductIdentifierResolution } from '../types/products.types'

export function IdentifierResolutionDialog({
  resolution,
  onClose,
  onOpenProduct,
}: {
  readonly resolution?: ProductIdentifierResolution
  readonly onClose: () => void
  readonly onOpenProduct: (id: string) => void
}) {
  const open = Boolean(resolution && resolution.outcome === 'AMBIGUOUS_MATCHES')
  return (
    <Dialog open={open} onOpenChange={(next) => !next && onClose()} size="xl">
      <DialogHeader onClose={onClose}>
        <DialogTitle className="flex items-center gap-2 text-rose-900">
          <AlertTriangle className="size-5 text-rose-600" />
          الباركود مرتبط بأكثر من صنف
        </DialogTitle>
        <DialogDescription>
          اختار الصنف بنفسك. النظام لا يختار أول نتيجة ولا يعتمد على تشابه الاسم.
        </DialogDescription>
      </DialogHeader>
      <DialogContent>
        <div className="rounded-lg border border-amber-200 bg-amber-50 p-3 text-xs text-amber-900">
          <span className="font-bold">المعرّف الممسوح: </span>
          <BidiText>{resolution?.normalizedValue ?? ''}</BidiText>
        </div>
        <div className="space-y-2">
          {resolution?.matches.map((match) => (
            <button
              key={`${match.productId}-${match.kind}-${match.rawValue}`}
              type="button"
              onClick={() => onOpenProduct(match.productId)}
              className="flex w-full items-center justify-between rounded-xl border border-slate-200 bg-white p-3 text-start transition-colors hover:border-emerald-300 hover:bg-emerald-50/40 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-emerald-500/30"
            >
              <span>
                <span className="block font-bold text-slate-900">{match.nameAr}</span>
                <span className="mt-1 block text-xs text-slate-500">
                  {match.nameEn ? <BidiText>{match.nameEn}</BidiText> : 'بدون اسم إنجليزي'} · <BidiText>{match.rawValue}</BidiText>
                </span>
              </span>
              <Badge variant={match.lifecycle === 'Retired' ? 'warning' : 'success'} dot>
                {match.lifecycle === 'Retired' ? 'متوقف' : 'متاح للمراجعة'}
              </Badge>
            </button>
          ))}
        </div>
      </DialogContent>
      <DialogFooter>
        <Button variant="outline" onClick={onClose} className="gap-2">
          <X className="size-4" />
          إلغاء
        </Button>
      </DialogFooter>
    </Dialog>
  )
}

export function IdentifierResolutionMessage({ resolution }: { readonly resolution?: ProductIdentifierResolution }) {
  if (!resolution || resolution.outcome === 'AMBIGUOUS_MATCHES') return null
  if (resolution.outcome === 'NO_MATCH') return <div role="alert" className="flex items-center gap-2 rounded-lg border border-amber-200 bg-amber-50 p-3 text-xs text-amber-900"><AlertTriangle className="size-4" />لم يتم العثور على صنف بهذا المعرّف.</div>
  return <div role="status" className="flex items-center gap-2 rounded-lg border border-emerald-200 bg-emerald-50 p-3 text-xs text-emerald-800"><CheckCircle2 className="size-4" />تم العثور على صنف واحد.</div>
}
