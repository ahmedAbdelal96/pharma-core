import { formatFullDateTime } from '@/common/utils/date-formatter'
import { useMemo, useState } from 'react'
import { ArrowLeft, CheckCircle2, ClipboardCheck, ListChecks } from 'lucide-react'
import { useNavigate, useParams } from 'react-router-dom'
import {
  Badge,
  BidiText,
  Button,
  Card,
  CardContent,
  CardHeader,
  CardTitle,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogHeader,
  DialogTitle,
  PageHeader,
} from '@/common/components'
import { useCurrentUser } from '@/modules/identity'
import { CountProductEditor } from '../components/CountProductEditor'
import { CountProductSearch, type ProductSearchSelection } from '../components/ProductSearchCombobox'
import { useCompleteCountSession, useCountProduct, useCountSession, usePostCountProduct } from '../hooks/use-inventory'
import { inventoryApi } from '../services/inventory.api'
import type { StockCountProductPostResult } from '../types/inventory.types'
import { parseInventoryError } from '../utils/inventory-error'

export function InventoryCountDetailPage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const { data: currentUser } = useCurrentUser()
  const permissions = useMemo(() => new Set(currentUser?.permissions ?? []), [currentUser?.permissions])
  const canPerform = permissions.has('inventory.count.perform')

  const [selected, setSelected] = useState<ProductSearchSelection | null>(null)
  const [searchKey, setSearchKey] = useState(0)
  const [savedNotice, setSavedNotice] = useState<string | null>(null)
  const [uncountedOpen, setUncountedOpen] = useState(false)
  const [lastProgress, setLastProgress] = useState<StockCountProductPostResult['progress']>(null)
  const [completeOpen, setCompleteOpen] = useState(false)
  const [completeError, setCompleteError] = useState<string | null>(null)

  const sessionQuery = useCountSession(id)
  const session = sessionQuery.data
  const productQuery = useCountProduct(id, selected?.catalogProductId)
  const postMutation = usePostCountProduct()
  const completeMutation = useCompleteCountSession()

  const progress = lastProgress ?? session?.progress ?? null
  const isFull = session?.kind === 'Full'
  const isClosed = session?.status === 'Posted' || session?.status === 'Cancelled'
  const uncounted = session?.uncountedProducts ?? []
  const countedProducts = session?.countedProducts ?? []
  const progressPercent =
    progress && progress.totalProductCount > 0
      ? Math.min(100, Math.round((progress.countedProductCount / progress.totalProductCount) * 100))
      : 0

  const openProduct = (selection: ProductSearchSelection) => {
    setSavedNotice(null)
    setSelected(selection)
  }

  const handleSaved = (result: StockCountProductPostResult) => {
    if (result.progress) setLastProgress(result.progress)
    setSelected(null)
    setSearchKey((key) => key + 1)
    setSavedNotice(
      `اتحفظ جرد ${result.productNameAr} واتعدل الرصيد على طول. امسح أو ابحث عن الصنف اللي بعده.`
    )
    void sessionQuery.refetch()
  }

  const handleComplete = async () => {
    setCompleteError(null)
    try {
      await completeMutation.mutateAsync({ sessionId: id! })
      setCompleteOpen(false)
      setSelected(null)
      setSavedNotice('اتقفلت جلسة الجرد. كل صنف حفظته كان اترحل على طول وقت حفظه.')
      await sessionQuery.refetch()
    } catch (error) {
      setCompleteError(parseInventoryError(error, 'تعذر إنهاء جلسة الجرد.').message)
    }
  }

  if (sessionQuery.isLoading) {
    return (
      <div className="flex min-h-[350px] items-center justify-center text-sm text-slate-500">
        <ClipboardCheck className="me-2 size-5 animate-pulse text-emerald-600" />
        جاري تحميل جلسة الجرد...
      </div>
    )
  }

  if (sessionQuery.isError || !session) {
    const error = parseInventoryError(sessionQuery.error, 'تعذر تحميل جلسة الجرد.')
    return (
      <div className="space-y-4">
        <Button variant="ghost" size="sm" onClick={() => navigate('/inventory/counts')}>
          <ArrowLeft className="me-1.5 size-4" />
          العودة لقائمة الجرد
        </Button>
        <Card className="border-rose-200 bg-rose-50 p-6 text-rose-900">
          <h3 className="font-bold">{error.title}</h3>
          <p className="mt-1 text-sm">{error.message}</p>
        </Card>
      </div>
    )
  }

  return (
    <div className="space-y-5">
      <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <div className="space-y-1">
          <Button variant="ghost" size="sm" className="mb-1 text-xs text-slate-500" onClick={() => navigate('/inventory/counts')}>
            <ArrowLeft className="me-1 size-3.5" />
            العودة لجلسات الجرد
          </Button>
          <PageHeader
            title={isFull ? 'جرد كامل للصيدلية' : 'جرد عشوائي'}
            subtitle={
              <span>
                {session.storeNameAr ?? 'المخزن'}
                {session.scopeReference ? ` · ${session.scopeReference}` : ''} · بدأت{' '}
                <BidiText>{formatFullDateTime(session.createdAtUtc)}</BidiText>
              </span>
            }
          />
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <Badge variant={isClosed ? 'success' : 'warning'} size="lg" className="text-sm font-semibold">
            {isClosed ? 'الجلسة مقفولة' : 'الجلسة مفتوحة، البيع شغال عادي'}
          </Badge>
          {!isClosed && canPerform && (
            <Button type="button" onClick={() => { setCompleteError(null); setCompleteOpen(true) }}>
              <ClipboardCheck className="me-1.5 size-4" />
              إنهاء الجرد
            </Button>
          )}
        </div>
      </div>

      {isFull && progress && (
        <Card className="border-slate-200 bg-white shadow-xs">
          <CardContent className="space-y-2 pt-4">
            <div className="flex flex-wrap items-center justify-between gap-2 text-sm">
              <span className="font-semibold text-slate-800">
                جردت <BidiText className="font-mono">{progress.countedProductCount}</BidiText> من{' '}
                <BidiText className="font-mono">{progress.totalProductCount}</BidiText> صنف
                {progress.remainingProductCount > 0 ? (
                  <>
                    {' '}· لسه <BidiText className="font-mono">{progress.remainingProductCount}</BidiText> صنف
                  </>
                ) : (
                  ' · خلصت كل الأصناف'
                )}
              </span>
              {uncounted.length > 0 && (
                <Button type="button" variant="outline" size="sm" onClick={() => setUncountedOpen(true)}>
                  <ListChecks className="me-1.5 size-4" />
                  الأصناف اللي لسه ما اتجردتش
                </Button>
              )}
            </div>
            <div
              className="h-2.5 overflow-hidden rounded-full bg-slate-100"
              role="progressbar"
              aria-valuenow={progressPercent}
              aria-valuemin={0}
              aria-valuemax={100}
              aria-label="تقدم الجرد الكامل"
            >
              <div className="h-full rounded-full bg-emerald-600 transition-all" style={{ width: `${progressPercent}%` }} />
            </div>
          </CardContent>
        </Card>
      )}

      {savedNotice && (
        <Card className="border-emerald-200 bg-emerald-50 p-4 text-emerald-900">
          <div className="flex items-center gap-2 text-sm font-semibold">
            <CheckCircle2 className="size-5 text-emerald-600" />
            {savedNotice}
          </div>
        </Card>
      )}

      {!isClosed && (
        <Card className="border-slate-200 bg-white shadow-xs">
          <CardHeader className="pb-3">
            <CardTitle className="text-base">امسح أو ابحث عن الصنف</CardTitle>
            <p className="text-xs text-slate-500">
              {isFull
                ? 'امسح باركود العلبة أو اكتب حرف أو اتنين من اسم الصنف، وكل صنف تحفظه بيعدل رصيده على طول من غير ما تقفل الجلسة.'
                : 'اختار الأصناف اللي عايز تجردها بس، وكل صنف تحفظه بيعدل رصيده على طول من غير ما تقفل الجلسة.'}
            </p>
          </CardHeader>
          <CardContent>
            <CountProductSearch onSelect={openProduct} disabled={!canPerform} searchKey={searchKey} />
            {!canPerform && (
              <p className="mt-2 text-xs text-slate-500">انت شايف الجرد بس، معندكش صلاحية تنفيذ الجرد.</p>
            )}
          </CardContent>
        </Card>
      )}

      {selected && productQuery.isLoading && (
        <Card className="border-slate-200 bg-white p-6 text-sm text-slate-500">
          جاري فتح {selected.productNameAr || 'الصنف'} وسطور الصلاحية بتاعته...
        </Card>
      )}

      {selected && productQuery.isError && (
        <Card className="border-rose-200 bg-rose-50 p-4 text-sm text-rose-900">
          {parseInventoryError(productQuery.error, 'تعذر فتح الصنف في الجرد.').message}
          <Button type="button" variant="outline" size="sm" className="ms-3" onClick={() => void productQuery.refetch()}>
            جرّب تاني
          </Button>
        </Card>
      )}

      {selected && productQuery.data && (
        <CountProductEditor
          key={`${productQuery.data.catalogProductId}-${productQuery.data.expectedFingerprint}`}
          detail={productQuery.data}
          canPerform={canPerform && !isClosed}
          onPost={(request) =>
            postMutation.mutateAsync({
              sessionId: id!,
              productId: productQuery.data.catalogProductId,
              request,
            })
          }
          onRefetchDetail={() => inventoryApi.countProduct(id!, productQuery.data.catalogProductId)}
          onSaved={handleSaved}
          onClose={() => setSelected(null)}
        />
      )}

      {countedProducts.length > 0 && (
        <Card className="border-slate-200 bg-white shadow-xs">
          <CardHeader className="pb-3">
            <CardTitle className="text-base">
              اللي اتجرد في الجلسة دي ({progress?.countedProductCount ?? countedProducts.length})
            </CardTitle>
            {progress && progress.countedProductCount > countedProducts.length && (
              <p className="text-xs text-slate-500">
                معروض أول {countedProducts.length} صنف بس عشان الشاشة ما تتقلش؛ العدد الكلي اللي فوق هو الصح، وابحث بالباركود أو الاسم عن أي صنف تاني.
              </p>
            )}
          </CardHeader>
          <CardContent className="space-y-1.5">
            {countedProducts.map((product) => (
              <button
                key={product.catalogProductId}
                type="button"
                className="flex w-full flex-wrap items-center justify-between gap-2 rounded-lg border border-slate-200 px-3 py-2 text-start text-sm transition-colors hover:border-emerald-300 hover:bg-emerald-50/50"
                onClick={() =>
                  openProduct({
                    catalogProductId: product.catalogProductId,
                    productNameAr: product.productNameAr,
                    primaryIdentifier: product.primaryIdentifier,
                  })
                }
              >
                <span className="font-semibold text-slate-800">{product.productNameAr}</span>
                <span className="text-xs text-slate-500">
                  {product.beforeQuantityDisplay && product.afterQuantityDisplay
                    ? `كان ${product.beforeQuantityDisplay} وبقى ${product.afterQuantityDisplay}`
                    : ''}
                  {product.countedByName ? ` · جرده ${product.countedByName}` : ''}
                  {product.countedAtUtc ? (
                    <>
                      {' '}· <BidiText>{formatFullDateTime(product.countedAtUtc)}</BidiText>
                    </>
                  ) : null}
                </span>
              </button>
            ))}
          </CardContent>
        </Card>
      )}

      <Dialog open={uncountedOpen} onOpenChange={setUncountedOpen}>
        <DialogContent className="max-w-lg">
          <DialogHeader>
            <DialogTitle>الأصناف اللي لسه ما اتجردتش</DialogTitle>
            <DialogDescription>
              {progress
                ? `لسه ${progress.remainingProductCount} صنف. دوس على أي صنف وهيفتح في الجرد على طول.${progress.remainingProductCount > uncounted.length ? ` معروض أول ${uncounted.length} بس؛ كمّل دول وهيظهر اللي بعدهم، أو ابحث بالباركود/الاسم.` : ''}`
                : 'دوس على أي صنف وهيفتح في الجرد على طول.'}
            </DialogDescription>
          </DialogHeader>
          <div className="max-h-96 space-y-1.5 overflow-y-auto py-1">
            {uncounted.map((product) => (
              <button
                key={product.catalogProductId}
                type="button"
                className="flex w-full items-center justify-between gap-2 rounded-lg border border-slate-200 px-3 py-2 text-start text-sm transition-colors hover:border-emerald-300 hover:bg-emerald-50/50"
                onClick={() => {
                  setUncountedOpen(false)
                  openProduct({
                    catalogProductId: product.catalogProductId,
                    productNameAr: product.productNameAr,
                    primaryIdentifier: product.primaryIdentifier,
                  })
                }}
              >
                <span className="font-semibold text-slate-800">{product.productNameAr}</span>
                {product.primaryIdentifier && (
                  <BidiText className="font-mono text-xs text-slate-500">{product.primaryIdentifier}</BidiText>
                )}
              </button>
            ))}
            {uncounted.length === 0 && (
              <p className="py-6 text-center text-sm text-slate-500">مفيش أصناف باقية، خلصت الجرد الكامل.</p>
            )}
          </div>
        </DialogContent>
      </Dialog>

      <Dialog open={completeOpen} onOpenChange={setCompleteOpen}>
        <DialogContent className="max-w-md">
          <DialogHeader>
            <DialogTitle>إنهاء جلسة الجرد؟</DialogTitle>
            <DialogDescription>
              {isFull && progress
                ? progress.remainingProductCount > 0
                  ? `لسه ${progress.remainingProductCount} صنف ما اتجردش، فالجرد الكامل مش هيتقفل دلوقتي. الأصناف اللي حفظتها اترحلت خلاص والجلسة هتفضل مفتوحة تكملها بعدين.`
                  : 'جردت كل الأصناف. الإنهاء هيقفل الجلسة، وكل صنف حفظته اترحل على طول وقت حفظه.'
                : (progress?.countedProductCount ?? countedProducts.length) > 0
                  ? `حفظت ${progress?.countedProductCount ?? countedProducts.length} صنف وكلهم اترحلوا على طول. الإنهاء هيقفل الجلسة بس.`
                  : 'لسه ما حفظتش أي صنف في الجرد العشوائي، فمش هينفع تنهي الجلسة دلوقتي.'}
            </DialogDescription>
          </DialogHeader>
          {completeError && <p role="alert" className="rounded-lg border border-rose-200 bg-rose-50 p-3 text-sm font-semibold text-rose-900">{completeError}</p>}
          <div className="flex flex-wrap justify-end gap-2">
            <Button type="button" variant="outline" onClick={() => setCompleteOpen(false)} disabled={completeMutation.isPending}>لسه هكمل جرد</Button>
            <Button
              type="button"
              onClick={() => void handleComplete()}
              disabled={completeMutation.isPending || (isFull ? Boolean(progress && progress.remainingProductCount > 0) : (progress?.countedProductCount ?? countedProducts.length) === 0)}
            >
              {completeMutation.isPending ? 'جاري الإنهاء…' : 'إنهاء وقفل الجلسة'}
            </Button>
          </div>
        </DialogContent>
      </Dialog>
    </div>
  )
}
