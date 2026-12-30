import { useMemo, useRef, useState } from 'react'
import { AlertTriangle, CheckCircle2, Plus, Trash2, X } from 'lucide-react'
import {
  Badge,
  BidiText,
  Button,
  Card,
  CardContent,
  CardHeader,
  CardTitle,
  Dialog,
  DialogCancelButton,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  ExpiryBadge,
  FormField,
  Input,
} from '@/common/components'
import { ApiError } from '@/common/api/api-error'
import type {
  PostStockCountProductRequest,
  StockCountProductDetail,
  StockCountProductPostResult,
  StockCountUnitComponent,
} from '../types/inventory.types'
import { parseInventoryError } from '../utils/inventory-error'
import {
  componentsToReferenceQuantity,
  formatQuantityText,
  formatReferenceQuantity,
  isValidCountComponentText,
  referenceQuantityToComponents,
  sortCountUnits,
  subtractFractions,
  ZERO_FRACTION,
} from '../utils/count-quantity'
import { parseExactQuantity } from '../utils/packaging-quantity'

interface EditableLine {
  key: string
  stockIdentityId: string | null
  expiryDate: string
  batchReference: string
  expectedQuantityText: string
  components: StockCountUnitComponent[]
  isAdded: boolean
  isNewFromConflict?: boolean
}

let lineKeyCounter = 0
const nextLineKey = () => `count-line-${++lineKeyCounter}`

function linesFromDetail(detail: StockCountProductDetail): EditableLine[] {
  const units = sortCountUnits(detail.units)
  if (detail.lines.length === 0) {
    return [
      {
        key: nextLineKey(),
        stockIdentityId: null,
        expiryDate: '',
        batchReference: '',
        expectedQuantityText: '0',
        components: units.map((unit) => ({ unitDefinitionId: unit.unitDefinitionId, quantityText: '0' })),
        isAdded: true,
      },
    ]
  }
  return detail.lines.map((line) => ({
    key: nextLineKey(),
    stockIdentityId: line.stockIdentityId ?? null,
    expiryDate: line.expiryDate?.slice(0, 10) ?? '',
    batchReference: line.batchReference ?? '',
    expectedQuantityText: line.expectedQuantityText,
    components: referenceQuantityToComponents(line.expectedQuantityText, units),
    isAdded: false,
  }))
}

const lineIdentity = (line: Pick<EditableLine, 'stockIdentityId' | 'expiryDate' | 'batchReference'>) =>
  line.stockIdentityId ?? `${line.expiryDate}|${line.batchReference.trim().toLowerCase()}`

/**
 * بعد تعارض تغيّر الرصيد: ناخد الرصيد المحدّث من السيرفر ونحتفظ باللي الموظف عدّه،
 * والسطور الجديدة بتتعلّم عشان يراجعها قبل ما يأكد تاني.
 */
export function mergeConflictLines(
  current: EditableLine[],
  refreshed: StockCountProductDetail
): EditableLine[] {
  const refreshedLines = linesFromDetail(refreshed)
  const currentByIdentity = new Map(current.map((line) => [lineIdentity(line), line]))
  const usedKeys = new Set<string>()

  const merged = refreshedLines.map((line) => {
    const previous = currentByIdentity.get(lineIdentity(line))
    if (!previous) return { ...line, isNewFromConflict: true }
    usedKeys.add(previous.key)
    return { ...line, key: previous.key, components: previous.components }
  })

  for (const line of current) {
    if (!usedKeys.has(line.key)) {
      merged.push({ ...line, stockIdentityId: null, expectedQuantityText: '0', isAdded: true })
    }
  }
  return merged
}

export function CountProductEditor({
  detail: initialDetail,
  canPerform,
  onPost,
  onRefetchDetail,
  onSaved,
  onClose,
}: {
  readonly detail: StockCountProductDetail
  readonly canPerform: boolean
  readonly onPost: (request: PostStockCountProductRequest) => Promise<StockCountProductPostResult>
  readonly onRefetchDetail: () => Promise<StockCountProductDetail>
  readonly onSaved: (result: StockCountProductPostResult) => void
  readonly onClose: () => void
}) {
  const [detail, setDetail] = useState(initialDetail)
  const [lines, setLines] = useState<EditableLine[]>(() => linesFromDetail(initialDetail))
  const [confirmOpen, setConfirmOpen] = useState(false)
  const [conflictNotice, setConflictNotice] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [isSaving, setIsSaving] = useState(false)
  const idempotencyKeyRef = useRef<string | null>(null)

  const units = useMemo(() => sortCountUnits(detail.units), [detail.units])

  const lineTotals = useMemo(
    () => lines.map((line) => componentsToReferenceQuantity(line.components, units)),
    [lines, units]
  )
  const countedTotal = useMemo(() => {
    let total = ZERO_FRACTION
    for (const lineTotal of lineTotals) {
      if (!lineTotal) return null
      total = {
        numerator: total.numerator * lineTotal.denominator + lineTotal.numerator * total.denominator,
        denominator: total.denominator * lineTotal.denominator,
      }
    }
    return total
  }, [lineTotals])
  const expectedTotal = useMemo(() => {
    if (detail.expectedTotalQuantityText) {
      return parseExactQuantity(detail.expectedTotalQuantityText) ?? ZERO_FRACTION
    }
    let total = ZERO_FRACTION
    for (const line of lines) {
      const expected = parseExactQuantity(line.expectedQuantityText) ?? ZERO_FRACTION
      total = {
        numerator: total.numerator * expected.denominator + expected.numerator * total.denominator,
        denominator: total.denominator * expected.denominator,
      }
    }
    return total
  }, [detail.expectedTotalQuantityText, lines])

  const validationErrors = useMemo(() => {
    const errors: Record<string, string> = {}
    const seen = new Map<string, string>()
    for (const line of lines) {
      if (detail.expiryTracked && !line.expiryDate) {
        errors[line.key] = 'السطر ده ناقص تاريخ الصلاحية، اكتبه قبل الحفظ.'
      }
      if (line.components.some((component) => !isValidCountComponentText(component.quantityText))) {
        errors[line.key] = 'اكتب الكمية أرقام صحيحة بس، والفاضي أو الصفر يعني مفيش.'
      }
      const identity = `${line.expiryDate}|${line.batchReference.trim().toLowerCase()}`
      if (detail.expiryTracked && line.expiryDate && seen.has(identity)) {
        errors[line.key] = 'في سطرين بنفس الصلاحية والتشغيلة، اجمعهم في سطر واحد.'
      }
      seen.set(identity, line.key)
    }
    return errors
  }, [detail.expiryTracked, lines])
  const hasValidationErrors = Object.keys(validationErrors).length > 0

  const updateLine = (key: string, patch: Partial<EditableLine>) =>
    setLines((current) => current.map((line) => (line.key === key ? { ...line, ...patch } : line)))

  const updateComponent = (lineKey: string, unitDefinitionId: string, quantityText: string) =>
    setLines((current) =>
      current.map((line) =>
        line.key === lineKey
          ? {
              ...line,
              components: line.components.map((component) =>
                component.unitDefinitionId === unitDefinitionId
                  ? { ...component, quantityText }
                  : component
              ),
            }
          : line
      )
    )

  const addLine = () =>
    setLines((current) => [
      ...current,
      {
        key: nextLineKey(),
        stockIdentityId: null,
        expiryDate: '',
        batchReference: '',
        expectedQuantityText: '0',
        components: units.map((unit) => ({ unitDefinitionId: unit.unitDefinitionId, quantityText: '0' })),
        isAdded: true,
      },
    ])

  const openConfirm = () => {
    setError(null)
    if (hasValidationErrors) {
      setError('راجع السطور المعلّمة بالأحمر الأول، وبعدين احفظ.')
      return
    }
    idempotencyKeyRef.current = crypto.randomUUID()
    setConfirmOpen(true)
  }

  const handleConfirmSave = async () => {
    setIsSaving(true)
    setError(null)
    const request: PostStockCountProductRequest = {
      expectedFingerprint: detail.expectedFingerprint,
      idempotencyKey: idempotencyKeyRef.current ?? crypto.randomUUID(),
      lines: lines.map((line) => ({
        stockIdentityId: line.stockIdentityId,
        expiryDate: detail.expiryTracked ? line.expiryDate || null : line.expiryDate || null,
        batchReference: line.batchReference.trim() || null,
        components: line.components.map((component) => ({
          unitDefinitionId: component.unitDefinitionId,
          quantityText: component.quantityText.trim() || '0',
        })),
      })),
    }
    try {
      const result = await onPost(request)
      setConfirmOpen(false)
      onSaved(result)
    } catch (err) {
      const parsed = parseInventoryError(err, 'تعذر حفظ جرد الصنف.')
      if (parsed.isConflict) {
        // الرصيد اتغير وانت بتجرد (بيع/شراء حصل): نجيب المحدّث ونعيد التأكيد
        try {
          const fromProblem =
            err instanceof ApiError
              ? ((err.problem.currentProduct ?? err.problem.current) as StockCountProductDetail | undefined)
              : undefined
          const refreshed = fromProblem ?? (await onRefetchDetail())
          setLines((current) => mergeConflictLines(current, refreshed))
          setDetail(refreshed)
          idempotencyKeyRef.current = crypto.randomUUID()
          setConflictNotice(
            'الرصيد اتغير وانت بتجرد، جبنا الرصيد المحدّث قدامك. راجع قبل وبعد، والسطور الجديدة معلّمة، وبعدين أكّد الحفظ تاني.'
          )
        } catch {
          setError('الرصيد اتغير وانت بتجرد، ومقدرناش نجيب الرصيد المحدّث. اقفل الصنف وافتحه تاني.')
          setConfirmOpen(false)
        }
      } else {
        setError(parsed.message)
        setConfirmOpen(false)
      }
    } finally {
      setIsSaving(false)
    }
  }

  return (
    <Card className="border-emerald-200 bg-white shadow-xs">
      <CardHeader className="pb-3">
        <CardTitle className="flex flex-wrap items-center justify-between gap-2 text-base">
          <span className="flex flex-wrap items-center gap-2">
            {detail.productNameAr}
            {detail.primaryIdentifier && (
              <Badge variant="outline" size="sm">
                كود: <BidiText className="font-mono">{detail.primaryIdentifier}</BidiText>
              </Badge>
            )}
            <Badge variant={detail.expiryTracked ? 'info' : 'secondary'} size="sm">
              {detail.expiryTracked ? 'بيتحسب بالصلاحية' : 'من غير صلاحية'}
            </Badge>
            {detail.alreadyCounted && (
              <Badge variant="warning" size="sm">
                اتجرد قبل كده في الجلسة دي
              </Badge>
            )}
          </span>
          <Button type="button" variant="ghost" size="sm" onClick={onClose} aria-label="قفل الصنف">
            <X className="size-4" />
          </Button>
        </CardTitle>
        <p className="text-xs text-slate-500">
          الرصيد اللي في النظام دلوقتي:{' '}
          <strong className="text-slate-800">
            {detail.expectedTotalQuantityDisplay ?? formatReferenceQuantity(expectedTotal, units)}
          </strong>{' '}
          · عدّل الكمية والصلاحية في نفس السطر زي ما شايف على الرف بالظبط، والسطر اللي مش موجود اكتبه صفر.
        </p>
      </CardHeader>
      <CardContent className="space-y-3">
        {conflictNotice && (
          <div role="alert" className="flex gap-2 rounded-md border border-amber-200 bg-amber-50 p-3 text-xs font-medium text-amber-900">
            <AlertTriangle className="size-4 shrink-0" />
            {conflictNotice}
          </div>
        )}
        {error && (
          <div role="alert" className="rounded-md border border-rose-200 bg-rose-50 p-3 text-xs font-medium text-rose-800">
            {error}
          </div>
        )}

        {lines.map((line, lineIndex) => {
          const lineTotal = lineTotals[lineIndex]
          const lineError = validationErrors[line.key]
          return (
            <div
              key={line.key}
              className={`space-y-3 rounded-xl border p-3 ${
                lineError ? 'border-rose-300 bg-rose-50/40' : 'border-slate-200 bg-slate-50/60'
              }`}
            >
              <div className="flex flex-wrap items-center justify-between gap-2">
                <span className="flex flex-wrap items-center gap-2 text-xs font-semibold text-slate-700">
                  سطر {lineIndex + 1}
                  {line.isNewFromConflict && <Badge variant="warning" size="sm">سطر جديد بعد تحديث الرصيد</Badge>}
                  {line.isAdded && !line.isNewFromConflict && <Badge variant="secondary" size="sm">سطر مضاف</Badge>}
                  <span className="font-normal text-slate-500">
                    كان في النظام: {formatQuantityText(line.expectedQuantityText, units)}
                  </span>
                </span>
                <span className="flex items-center gap-1">
                  <Button
                    type="button"
                    variant="ghost"
                    size="sm"
                    className="h-7 text-xs text-slate-600"
                    disabled={!canPerform}
                    onClick={() =>
                      updateLine(line.key, {
                        components: line.components.map((component) => ({
                          ...component,
                          quantityText: '0',
                        })),
                      })
                    }
                  >
                    تصفير السطر
                  </Button>
                  {line.isAdded && (
                    <Button
                      type="button"
                      variant="ghost"
                      size="sm"
                      className="h-7 text-xs text-rose-700 hover:bg-rose-50"
                      disabled={!canPerform}
                      onClick={() => setLines((current) => current.filter((item) => item.key !== line.key))}
                    >
                      <Trash2 className="me-1 size-3.5" />
                      حذف السطر
                    </Button>
                  )}
                </span>
              </div>

              <div className="flex flex-wrap items-end gap-3">
                {detail.expiryTracked && (
                  <div className="w-44">
                    <FormField label="تاريخ الصلاحية" required>
                      <Input
                        type="date"
                        value={line.expiryDate}
                        disabled={!canPerform}
                        error={Boolean(lineError && !line.expiryDate)}
                        onChange={(event) => updateLine(line.key, { expiryDate: event.target.value })}
                      />
                    </FormField>
                    {line.expiryDate && (
                      <div className="mt-1">
                        <ExpiryBadge expiryDate={line.expiryDate} />
                      </div>
                    )}
                  </div>
                )}
                <div className="w-36">
                  <FormField label="رقم التشغيلة (اختياري)">
                    <Input
                      value={line.batchReference}
                      disabled={!canPerform}
                      placeholder="لو مكتوب على العلبة"
                      onChange={(event) => updateLine(line.key, { batchReference: event.target.value })}
                    />
                  </FormField>
                </div>
                {units.map((unit) => {
                  const component = line.components.find(
                    (item) => item.unitDefinitionId === unit.unitDefinitionId
                  )
                  return (
                    <div key={unit.unitDefinitionId} className="w-24">
                      <FormField label={unit.unitNameAr}>
                        <Input
                          inputMode="numeric"
                          value={component?.quantityText ?? '0'}
                          disabled={!canPerform}
                          aria-label={`${unit.unitNameAr} في سطر ${lineIndex + 1}`}
                          onFocus={(event) => event.target.select()}
                          onChange={(event) =>
                            updateComponent(line.key, unit.unitDefinitionId, event.target.value)
                          }
                        />
                      </FormField>
                    </div>
                  )
                })}
                <div className="pb-1 text-xs text-slate-600">
                  إجمالي السطر:{' '}
                  <strong className="text-sm text-slate-900">
                    {lineTotal ? formatReferenceQuantity(lineTotal, units) : '—'}
                  </strong>
                </div>
              </div>
              {lineError && <p className="text-xs font-medium text-rose-700">{lineError}</p>}
            </div>
          )
        })}

        <div className="flex flex-wrap items-center justify-between gap-3 pt-1">
          <Button type="button" variant="outline" size="sm" disabled={!canPerform} onClick={addLine}>
            <Plus className="me-1.5 size-4" />
            {detail.expiryTracked ? 'إضافة سطر صلاحية' : 'إضافة سطر'}
          </Button>
          <div className="flex flex-wrap items-center gap-3">
            <span className="text-sm text-slate-600">
              الإجمالي اللي عدّيته:{' '}
              <strong className="text-base text-emerald-700">
                {countedTotal ? formatReferenceQuantity(countedTotal, units) : '—'}
              </strong>
              {countedTotal && (
                <span className="ms-2 text-xs text-slate-500">
                  الفرق:{' '}
                  {formatReferenceQuantity(subtractFractions(countedTotal, expectedTotal), units)}
                </span>
              )}
            </span>
            <Button type="button" size="sm" disabled={!canPerform} onClick={openConfirm}>
              <CheckCircle2 className="me-1.5 size-4" />
              حفظ الصنف
            </Button>
          </div>
        </div>
        {!canPerform && (
          <p className="text-xs text-slate-500">انت شايف الجرد بس، معندكش صلاحية تعديل الكميات.</p>
        )}
      </CardContent>

      <Dialog open={confirmOpen} onOpenChange={(open) => !isSaving && setConfirmOpen(open)}>
        <DialogContent className="max-w-lg">
          <DialogHeader>
            <DialogTitle>تأكيد جرد: {detail.productNameAr}</DialogTitle>
            <DialogDescription>
              ده اللي هيتغير في الرصيد على طول بعد التأكيد، والجلسة هتفضل مفتوحة تكمل باقي الأصناف.
            </DialogDescription>
          </DialogHeader>
          {conflictNotice && (
            <div role="alert" className="flex gap-2 rounded-md border border-amber-200 bg-amber-50 p-3 text-xs font-medium text-amber-900">
              <AlertTriangle className="size-4 shrink-0" />
              {conflictNotice}
            </div>
          )}
          <div className="space-y-2 py-1 text-sm">
            {lines.map((line, lineIndex) => {
              const lineTotal = lineTotals[lineIndex]
              return (
                <div key={line.key} className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-slate-200 bg-slate-50 px-3 py-2">
                  <span className="text-xs text-slate-600">
                    {detail.expiryTracked ? (
                      <>
                        صلاحية <BidiText className="font-mono font-semibold">{line.expiryDate || '—'}</BidiText>
                      </>
                    ) : (
                      'سطر الجرد'
                    )}
                    {line.batchReference.trim() && (
                      <>
                        {' '}· تشغيلة <BidiText className="font-mono">{line.batchReference.trim()}</BidiText>
                      </>
                    )}
                    {line.isNewFromConflict && <Badge variant="warning" size="sm" className="ms-2">جديد</Badge>}
                  </span>
                  <span className="font-semibold text-slate-900">
                    كان {formatQuantityText(line.expectedQuantityText, units)}
                    {' ← '}
                    بقى {lineTotal ? formatReferenceQuantity(lineTotal, units) : '—'}
                  </span>
                </div>
              )
            })}
            <div className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-emerald-200 bg-emerald-50 px-3 py-2 font-bold text-emerald-900">
              <span>الإجمالي</span>
              <span>
                كان {formatReferenceQuantity(expectedTotal, units)}
                {' ← '}
                بقى {countedTotal ? formatReferenceQuantity(countedTotal, units) : '—'}
              </span>
            </div>
          </div>
          <DialogFooter>
            <DialogCancelButton onClick={() => setConfirmOpen(false)}>رجوع للتعديل</DialogCancelButton>
            <Button type="button" disabled={isSaving} onClick={() => void handleConfirmSave()}>
              {isSaving ? 'جاري الحفظ...' : 'تأكيد وحفظ الصنف'}
            </Button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </Card>
  )
}
