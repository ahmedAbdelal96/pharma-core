import { useEffect, useMemo, useState } from 'react'
import { AlertTriangle, CalendarClock, Plus, Trash2 } from 'lucide-react'
import { ApiError } from '@/common/api/api-error'
import { Button, Combobox, Dialog, DialogCancelButton, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, FormField, GlobalBarcodeScannerCapture, Input } from '@/common/components'
import { productsApi } from '../services/products.api'
import { usePackagingUnits } from '../hooks/use-packaging'
import { useQuickCreateProduct } from '../hooks/use-products'
import { deriveUnitPriceText, manualPriceDiffersFromDerived, multiplyPackagingFactors } from '../utils/packaging-decimal'
import type { QuickProductResponse, QuickProductUnit } from '../types/products.types'

export interface QuickProductCreated {
  product: QuickProductResponse
  publicPrice: string
  isExpiryTracked: boolean
  units: QuickProductUnit[]
}

interface UnitRow {
  unitDefinitionId: string | null
  /** Count of this unit inside the previous (larger) unit. Row 0 is the base unit. */
  countInPrevious: string
  manualPriceText: string
  isManualPrice: boolean
}

const emptyRow = (isBase: boolean): UnitRow => ({ unitDefinitionId: null, countInPrevious: isBase ? '1' : '', manualPriceText: '', isManualPrice: false })

function isPositiveDecimalText(text: string): boolean {
  return /^\d+(?:\.\d{1,4})?$/.test(text.trim()) && /[1-9]/.test(text)
}

/**
 * Quick-add item modal that sits on top of the current screen (e.g. a purchase
 * invoice) so the operator never loses the invoice being entered. On save the
 * created item is handed straight back to the caller for the same line.
 */
export function QuickProductDialog({ open, onOpenChange, initialName = '', initialBarcode = '', onCreated }: {
  open: boolean
  onOpenChange: (open: boolean) => void
  initialName?: string
  initialBarcode?: string
  onCreated: (created: QuickProductCreated) => void
}) {
  const [nameAr, setNameAr] = useState('')
  const [barcode, setBarcode] = useState('')
  const [isExpiryTracked, setIsExpiryTracked] = useState(true)
  const [publicPrice, setPublicPrice] = useState('')
  const [rows, setRows] = useState<UnitRow[]>([emptyRow(true)])
  const [unitSearch, setUnitSearch] = useState('')
  const [knownUnits, setKnownUnits] = useState<Map<string, string>>(new Map())
  const [errors, setErrors] = useState<string[]>([])
  const unitsQuery = usePackagingUnits(unitSearch)
  const quickCreate = useQuickCreateProduct()

  useEffect(() => {
    if (!open) return
    setNameAr(initialName)
    setBarcode(initialBarcode)
    setIsExpiryTracked(true)
    setPublicPrice('')
    setRows([emptyRow(true)])
    setErrors([])
  }, [open, initialName, initialBarcode])

  useEffect(() => {
    const items = unitsQuery.data?.items ?? []
    if (items.length === 0) return
    setKnownUnits((current) => {
      const next = new Map(current)
      for (const unit of items) next.set(unit.id, unit.nameAr)
      return next
    })
  }, [unitsQuery.data])

  const unitOptions = useMemo(() => {
    const byId = new Map<string, { value: string; label: string; description?: string }>()
    for (const unit of unitsQuery.data?.items ?? []) byId.set(unit.id, { value: unit.id, label: unit.nameAr, description: unit.nameEn ?? unit.code ?? undefined })
    for (const row of rows) if (row.unitDefinitionId && !byId.has(row.unitDefinitionId)) byId.set(row.unitDefinitionId, { value: row.unitDefinitionId, label: knownUnits.get(row.unitDefinitionId) ?? 'وحدة مختارة' })
    return [...byId.values()]
  }, [unitsQuery.data, rows, knownUnits])

  /** Cumulative count of each row inside one base unit ("1", "3", "30", ...), null while incomplete. */
  const cumulative = useMemo(() => {
    const result: (string | null)[] = ['1']
    for (let index = 1; index < rows.length; index += 1) {
      const previous = result[index - 1]
      result.push(previous && rows[index].countInPrevious.trim() ? multiplyPackagingFactors(previous, rows[index].countInPrevious.trim()) : null)
    }
    return result
  }, [rows])

  const derivedPrice = (index: number) => (index === 0 || !cumulative[index] ? null : deriveUnitPriceText(publicPrice.trim(), cumulative[index]!))
  const effectivePrice = (index: number) => (index === 0 ? publicPrice : rows[index].isManualPrice ? rows[index].manualPriceText : derivedPrice(index) ?? '')

  const updateRow = (index: number, patch: Partial<UnitRow>) => setRows((current) => current.map((row, rowIndex) => (rowIndex === index ? { ...row, ...patch } : row)))

  const validate = (): string[] => {
    const problems: string[] = []
    if (!nameAr.trim()) problems.push('اكتب اسم الصنف.')
    if (!isPositiveDecimalText(publicPrice)) problems.push('اكتب سعر جمهور صحيح للعبوة الأساسية (أكبر من صفر).')
    rows.forEach((row, index) => {
      const label = index === 0 ? 'العبوة الأساسية' : `الوحدة رقم ${index + 1}`
      if (!row.unitDefinitionId) problems.push(`اختار ${label}.`)
      if (index > 0 && !isPositiveDecimalText(row.countInPrevious)) problems.push(`اكتب عدد ${label} داخل الوحدة الأكبر منها.`)
      if (index > 0 && row.isManualPrice && !isPositiveDecimalText(row.manualPriceText)) problems.push(`اكتب سعر ${label} اليدوي أو ارجع للسعر التلقائي.`)
    })
    const chosen = rows.map((row) => row.unitDefinitionId).filter(Boolean)
    if (new Set(chosen).size !== chosen.length) problems.push('كل وحدة لازم تظهر مرة واحدة بس في سطور الصنف.')
    return problems
  }

  const save = async () => {
    const problems = validate()
    setErrors(problems)
    if (problems.length > 0) return
    const baseUnitId = rows[0].unitDefinitionId!
    const units = rows.map((row, index) => ({
      unitDefinitionId: row.unitDefinitionId!,
      unitsPerReferenceUnit: cumulative[index]!,
      priceText: effectivePrice(index).trim() || null,
      priceKind: index === 0 || row.isManualPrice ? ('Manual' as const) : ('Derived' as const),
      baseUnitDefinitionId: index === 0 ? null : baseUnitId,
      sellable: true,
      purchasable: true,
    }))
    try {
      const product = await quickCreate.mutateAsync({
        nameAr: nameAr.trim(),
        barcode: barcode.trim() || null,
        isExpiryTracked,
        publicPrice: publicPrice.trim(),
        units,
      })
      onCreated({
        product,
        publicPrice: product.publicPrice ?? publicPrice.trim(),
        isExpiryTracked: product.isExpiryTracked ?? isExpiryTracked,
        units: product.units?.length ? product.units : units.map((unit) => ({ ...unit, unitNameAr: knownUnits.get(unit.unitDefinitionId) ?? 'وحدة' })),
      })
      onOpenChange(false)
    } catch (error) {
      setErrors([error instanceof ApiError && error.status === 403 ? 'لا تملك صلاحية إضافة صنف جديد.' : error instanceof ApiError && error.status === 409 ? 'الصنف أو الباركود موجود قبل كده؛ راجع الاسم والباركود.' : 'تعذر حفظ الصنف. راجع البيانات وحاول تاني — الفاتورة اللي شغال عليها زي ما هي.'])
    }
  }

  const handleScan = async (scanned: string) => {
    setBarcode(scanned)
    try {
      const resolution = await productsApi.resolve(scanned)
      if (resolution.outcome === 'SINGLE_MATCH') {
        setErrors([`الباركود ده مسجل قبل كده على صنف «${resolution.matches[0].nameAr}» — اقفل النافذة وابحث عنه بدل ما تضيفه تاني.`])
      } else if (resolution.outcome === 'AMBIGUOUS_MATCHES') {
        setErrors(['الباركود ده مرتبط بأكتر من صنف مسجل — راجع الأصناف قبل ما تضيف صنف جديد بيه.'])
      }
    } catch {
      // The duplicate check on save remains authoritative.
    }
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange} size="2xl">
      {open && <GlobalBarcodeScannerCapture scope="dialog" onScan={handleScan} />}
      <DialogHeader onClose={() => onOpenChange(false)}>
        <DialogTitle>إضافة صنف جديد بسرعة</DialogTitle>
        <DialogDescription>الصنف هيتحفظ ويرجع لنفس سطر الفاتورة اللي شغال عليها، من غير ما تخسر أي حاجة كتبتها.</DialogDescription>
      </DialogHeader>
      <DialogContent>
        <form id="quick-product-form" onSubmit={(event) => { event.preventDefault(); void save() }} className="space-y-4">
          {errors.length > 0 && (
            <div role="alert" className="rounded-xl border border-rose-200 bg-rose-50 p-3 text-sm text-rose-800">
              <p className="font-bold">ناقص تكمل الآتي:</p>
              <ul className="mt-1 list-disc space-y-0.5 ps-5">{errors.map((error) => <li key={error}>{error}</li>)}</ul>
            </div>
          )}
          <div className="grid gap-3 sm:grid-cols-2">
            <FormField label="اسم الصنف" required>
              <Input autoFocus value={nameAr} onChange={(event) => setNameAr(event.target.value)} placeholder="مثال: باراسيتامول 500 مجم" />
            </FormField>
            <FormField label="الباركود (لو موجود على العلبة)">
              <Input value={barcode} onChange={(event) => setBarcode(event.target.value)} dir="ltr" placeholder="امسح أو اكتب الباركود" />
            </FormField>
          </div>
          <label className="flex cursor-pointer items-start gap-2.5 rounded-xl border border-slate-200 bg-slate-50/60 p-3">
            <input type="checkbox" checked={isExpiryTracked} onChange={(event) => setIsExpiryTracked(event.target.checked)} className="mt-0.5 size-4 accent-emerald-600" />
            <span className="text-sm">
              <span className="flex items-center gap-1.5 font-bold text-slate-900"><CalendarClock className="size-4 text-emerald-700" />الصنف ده بيتلاحق بتاريخ الصلاحية</span>
              <span className="mt-0.5 block text-xs text-slate-500">لو متعلم عليها، كل فاتورة شراء للصنف ده لازم يتكتب فيها تاريخ الصلاحية ومش هتتحفظ من غيره. شيل العلامة للأصناف اللي مالهاش صلاحية.</span>
            </span>
          </label>
          <div className="space-y-2">
            <p className="text-sm font-bold text-slate-900">وحدات الصنف وسعر الجمهور</p>
            <p className="text-xs text-slate-500">ابدأ بالعبوة الأساسية (زي العلبة أو البرطمان أو الإزازة)، وبعدين ضيف الوحدات الأصغر لو الصنف بيتباع بيها. سعر الوحدة الأصغر بيتحسب لوحده من سعر العبوة، وتقدر تكتبه بإيدك لو عايز سعر ثابت مختلف.</p>
            {rows.map((row, index) => {
              const derived = derivedPrice(index)
              const differs = index > 0 && row.isManualPrice && cumulative[index] ? manualPriceDiffersFromDerived(row.manualPriceText, publicPrice.trim(), cumulative[index]!) : false
              return (
                <div key={index} className="rounded-xl border border-slate-200 bg-slate-50/60 p-3">
                  <div className="grid items-end gap-2 sm:grid-cols-[minmax(140px,1.2fr)_minmax(110px,0.8fr)_minmax(120px,0.8fr)_auto]">
                    <FormField label={index === 0 ? 'العبوة الأساسية' : `الوحدة الأصغر ${index}`} required>
                      <Combobox options={unitOptions} value={row.unitDefinitionId} onChange={(value) => updateRow(index, { unitDefinitionId: value })} onSearch={setUnitSearch} isLoading={unitsQuery.isFetching} placeholder="اختار الوحدة" searchPlaceholder="ابحث: علبة، شريط، قرص..." emptyMessage="مفيش وحدة بالاسم ده" />
                    </FormField>
                    <FormField label={index === 0 ? 'العدد' : 'عددها داخل اللي قبلها'} required={index > 0}>
                      <Input inputMode="decimal" dir="ltr" value={row.countInPrevious} disabled={index === 0} onChange={(event) => updateRow(index, { countInPrevious: event.target.value })} placeholder="مثال: 3" />
                    </FormField>
                    <FormField label={index === 0 ? 'سعر الجمهور (ج.م)' : 'سعر الوحدة (ج.م)'} required>
                      {index === 0 ? (
                        <Input inputMode="decimal" dir="ltr" value={publicPrice} onChange={(event) => setPublicPrice(event.target.value)} placeholder="مثال: 100" />
                      ) : (
                        <Input inputMode="decimal" dir="ltr" value={effectivePrice(index)} onChange={(event) => updateRow(index, { manualPriceText: event.target.value, isManualPrice: true })} placeholder={derived ?? 'بيتحسب لوحده'} />
                      )}
                    </FormField>
                    {index > 0 ? (
                      <Button type="button" variant="outline" size="sm" className="gap-1 text-rose-700 hover:bg-rose-50" aria-label={`حذف الوحدة ${index + 1}`} onClick={() => setRows((current) => current.filter((_, rowIndex) => rowIndex !== index))}><Trash2 className="size-4" />حذف</Button>
                    ) : <span />}
                  </div>
                  {index > 0 && (
                    <div className="mt-2 flex flex-wrap items-center gap-2 text-xs">
                      {row.isManualPrice ? (
                        <>
                          <span className="font-semibold text-slate-600">سعر يدوي ثابت — مش هيتغير لو سعر العبوة اتغير.</span>
                          {differs && <span className="flex items-center gap-1 rounded-md border border-amber-300 bg-amber-50 px-2 py-1 font-bold text-amber-900"><AlertTriangle className="size-3.5" />السعر ده مختلف عن المحسوب تلقائيًا ({derived} ج.م)</span>}
                          <button type="button" className="font-bold text-emerald-700 underline" onClick={() => updateRow(index, { isManualPrice: false, manualPriceText: '' })}>ارجع للسعر التلقائي</button>
                        </>
                      ) : (
                        <span className="text-slate-500">{derived ? `السعر بيتحسب تلقائيًا من سعر العبوة: ${derived} ج.م — اكتب فوقه لو عايز سعر ثابت مختلف.` : 'اكتب سعر جمهور العبوة وعدد الوحدة عشان سعرها يتحسب لوحده.'}</span>
                      )}
                    </div>
                  )}
                </div>
              )
            })}
            <Button type="button" variant="outline" size="sm" className="gap-1.5" onClick={() => setRows((current) => [...current, emptyRow(false)])}><Plus className="size-4" />ضيف وحدة أصغر</Button>
          </div>
        </form>
      </DialogContent>
      <DialogFooter>
        <DialogCancelButton onClick={() => onOpenChange(false)}>إلغاء</DialogCancelButton>
        <Button type="submit" form="quick-product-form" disabled={quickCreate.isPending}>{quickCreate.isPending ? 'جاري الحفظ...' : 'حفظ الصنف ورجوع للفاتورة'}</Button>
      </DialogFooter>
    </Dialog>
  )
}
