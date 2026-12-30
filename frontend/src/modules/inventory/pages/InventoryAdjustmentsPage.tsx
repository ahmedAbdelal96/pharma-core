import { useMemo, useState } from 'react'
import { ArrowLeft, CheckCircle2, Minus, Plus } from 'lucide-react'
import { useNavigate, useSearchParams } from 'react-router-dom'
import {
  Button,
  Card,
  Combobox,
  ExpiryBadge,
  GlobalBarcodeScannerCapture,
  Input,
  PackQuantityDisplay,
  PageHeader,
} from '@/common/components'
import { useCurrentUser } from '@/modules/identity'
import { productsApi } from '@/modules/products-catalog'
import { useInventoryStock, useInventoryStockDetail, useInventoryStores, usePostMovement } from '../hooks/use-inventory'
import { parseInventoryError } from '../utils/inventory-error'
import { isValidPositiveQuantity } from '../utils/packaging-quantity'

export function InventoryAdjustmentsPage() {
  const navigate = useNavigate()
  const [searchParams] = useSearchParams()
  const preselectedProductId = searchParams.get('productId') ?? ''
  const preselectedIdentityId = searchParams.get('stockIdentityId') ?? ''

  const { data: currentUser } = useCurrentUser()
  const permissions = useMemo(() => new Set(currentUser?.permissions ?? []), [currentUser?.permissions])
  const canAdjust = permissions.has('inventory.stock.adjust')

  // Fast selection states
  const [selectedProductId, setSelectedProductId] = useState(preselectedProductId)
  const [selectedIdentityId, setSelectedIdentityId] = useState(preselectedIdentityId)
  const [adjustmentType, setAdjustmentType] = useState<'deduct' | 'add'>('deduct') // deduct (عجز/تلف) or add (زيادة)
  const [lossReason, setLossReason] = useState<'ExpiryWriteOff' | 'DamageWriteOff' | 'DestructionWriteOff' | 'ShortageWriteOff' | 'OtherAuthorizedLoss'>('ShortageWriteOff')
  const [amount, setAmount] = useState('1')
  const [selectedUnitId, setSelectedUnitId] = useState('')
  const [quickReason, setQuickReason] = useState('عجز جردي')
  const [customReason, setCustomReason] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [successResult, setSuccessResult] = useState<{ docId: string; newQtyDisplay?: string } | null>(null)
  const [idempotencyKey, setIdempotencyKey] = useState(
    () => `adj-${Date.now()}-${Math.random().toString(36).slice(2, 7)}`
  )

  // Autocomplete medicine query
  const stockSearchQuery = useInventoryStock({
    page: 1,
    pageSize: 50,
  })

  const [scannedOption, setScannedOption] = useState<{ value: string; label: string; description: string | undefined } | null>(null)
  const medicineOptions = useMemo(() => {
    const options = (stockSearchQuery.data?.items ?? []).map((item) => ({
      value: item.productId,
      label: item.nameAr,
      description: item.primaryIdentifier ? `كود: ${item.primaryIdentifier}` : undefined,
    }))
    if (scannedOption && !options.some((option) => option.value === scannedOption.value)) {
      options.unshift(scannedOption)
    }
    return options
  }, [stockSearchQuery.data?.items, scannedOption])

  // Fetch stores map
  const storesQuery = useInventoryStores({ page: 1, pageSize: 100 })
  const storeMap = useMemo(() => {
    const map = new Map<string, string>()
    for (const s of storesQuery.data?.items ?? []) {
      map.set(s.id, `${s.nameAr} (${s.code})`)
    }
    return map
  }, [storesQuery.data?.items])

  // Fetch full details of selected medicine
  const detailQuery = useInventoryStockDetail(selectedProductId || undefined)
  const detail = detailQuery.data
  const positions = detail?.positions ?? []
  const packaging = detail?.approvedPackaging

  // Auto-select position if there's only 1 position
  const activePosition = useMemo(() => {
    if (selectedIdentityId) {
      return positions.find((p) => p.id === selectedIdentityId) ?? null
    }
    if (positions.length === 1) {
      return positions[0]
    }
    return null
  }, [positions, selectedIdentityId])

  // Sync unit with packaging
  const unitOptions = useMemo(() => {
    if (!packaging?.levels || packaging.levels.length === 0) {
      return activePosition ? [{ value: activePosition.unitDefinitionId, label: 'الوحدة المعتمدة' }] : []
    }
    return packaging.levels.map((level) => ({
      value: level.unit.id,
      label: `${level.unit.nameAr} ${
        level.levelOrder === 1 ? '(العبوة الأساسية)' : `(${level.unitsPerReferenceUnit} لكل عبوة)`
      }`,
    }))
  }, [packaging, activePosition])

  const postMutation = usePostMovement()

  const handleSelectMedicine = (val: string | null) => {
    const pId = val ?? ''
    setSelectedProductId(pId)
    setSelectedIdentityId('')
    setSelectedUnitId('')
    setError(null)
    setSuccessResult(null)
  }

  const handleScan = async (barcode: string) => {
    try {
      const resolution = await productsApi.resolve(barcode)
      if (resolution.outcome === 'SINGLE_MATCH') {
        const match = resolution.matches[0]
        setScannedOption({ value: match.productId, label: match.nameAr, description: `كود: ${barcode}` })
        handleSelectMedicine(match.productId)
      } else {
        setError(resolution.outcome === 'AMBIGUOUS_MATCHES'
          ? 'الباركود ده مرتبط بأكتر من صنف — اختار الصنف الصح من البحث بالاسم.'
          : `مش لاقي صنف بالباركود ده: ${barcode}`)
      }
    } catch {
      setError('حصلت مشكلة واحنا بندور على الصنف، جرّب تمسح تاني.')
    }
  }

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setError(null)
    setSuccessResult(null)

    const posToUse = activePosition || (positions.length === 1 ? positions[0] : null)
    if (!posToUse) {
      setError('يرجى اختيار موضع المخزون أو التشغيلة المراد تعديلها.')
      return
    }

    const unitToUse = selectedUnitId || posToUse.unitDefinitionId || unitOptions[0]?.value
    if (!unitToUse) {
      setError('يرجى تحديد وحدة القياس.')
      return
    }

    if (!isValidPositiveQuantity(amount)) {
      setError('يرجى إدخال كمية صحيحة أكبر من الصفر.')
      return
    }

    const finalQuantity = adjustmentType === 'deduct' ? `-${amount.trim()}` : amount.trim()
    const finalReason = customReason.trim() || quickReason
    const docId = `ADJ-${Date.now().toString().slice(-6)}`

    try {
      await postMutation.mutateAsync({
        stockIdentityId: posToUse.id,
        unitDefinitionId: unitToUse,
        movementType: 'Adjustment',
        quantityText: finalQuantity,
        sourceModule: 'inventory',
        sourceDocumentId: docId,
        idempotencyKey,
        reason: finalReason,
        lossReason: adjustmentType === 'deduct' ? lossReason : undefined,
        postingVersion: 1,
      })

      setSuccessResult({ docId })
      setAmount('1')
      setCustomReason('')
      // Reset idempotency for next adjustment
      setIdempotencyKey(`adj-${Date.now()}-${Math.random().toString(36).slice(2, 7)}`)
    } catch (err) {
      const parsed = parseInventoryError(err, 'تعذر تسجيل التسوية.')
      setError(parsed.message)
    }
  }

  return (
    <div className="mx-auto max-w-4xl space-y-6">
      <GlobalBarcodeScannerCapture onScan={handleScan} enabled={canAdjust} />
      <div className="flex items-center justify-between">
        <Button variant="ghost" size="sm" onClick={() => navigate('/inventory/stock')}>
          <ArrowLeft className="me-1.5 size-4" />
          العودة للمخزون
        </Button>
      </div>

      <PageHeader
        title="تعديل رصيد صنف (تسوية سريعة)"
        subtitle="تسجيل عجز أو زيادة في رصيد الدواء بضغطة زر وتحديث المخزن فوراً."
      />

      {successResult && (
        <Card className="border-emerald-200 bg-emerald-50 p-4 text-emerald-900 shadow-xs">
          <div className="flex items-center gap-2 font-bold">
            <CheckCircle2 className="size-5 text-emerald-600" />
            تم تسجيل التسوية وتحديث الرصيد بالمخزن فوراً! (إذن: {successResult.docId})
          </div>
          <div className="mt-3 flex gap-2">
            {selectedProductId && (
              <Button size="sm" onClick={() => navigate(`/inventory/stock/${selectedProductId}`)}>
                عرض كشف رصيد الصنف
              </Button>
            )}
            <Button
              variant="outline"
              size="sm"
              onClick={() => {
                setSuccessResult(null)
                setAmount('1')
              }}
            >
              تسوية أخرى
            </Button>
          </div>
        </Card>
      )}

      {error && (
        <Card className="border-rose-200 bg-rose-50 p-4 text-rose-900 font-semibold shadow-xs">
          {error}
        </Card>
      )}

      <form onSubmit={handleSubmit} className="space-y-5">
        {/* Step 1: Search & Pick Medicine */}
        <Card className="border-slate-200 bg-white p-5 shadow-xs space-y-4">
          <h2 className="text-sm font-bold text-slate-800 flex items-center gap-2">
            <span className="flex size-6 items-center justify-center rounded-full bg-emerald-100 text-xs text-emerald-800 font-extrabold">1</span>
            اختر الدواء
          </h2>

          <div className="space-y-2">
            <Combobox
              options={medicineOptions}
              value={selectedProductId}
              onChange={handleSelectMedicine}
              placeholder="اكتب اسم الدواء أو الباركود..."
            />
          </div>

          {/* If positions exist, show quick chips */}
          {positions.length > 0 && (
            <div className="space-y-2 pt-2 border-t border-slate-100">
              <label className="text-xs font-semibold text-slate-600">اختر الموقع أو التشغيلة المراد تعديلها:</label>
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
                {positions.map((pos) => {
                  const isSelected = activePosition?.id === pos.id
                  return (
                    <button
                      key={pos.id}
                      type="button"
                      onClick={() => setSelectedIdentityId(pos.id)}
                      className={`flex flex-col text-start p-3 rounded-xl border transition-all ${
                        isSelected
                          ? 'border-emerald-500 bg-emerald-50/70 shadow-xs ring-2 ring-emerald-500/20'
                          : 'border-slate-200 bg-slate-50/50 hover:bg-slate-100/60'
                      }`}
                    >
                      <div className="flex items-center justify-between">
                        <span className="font-bold text-xs text-slate-900">
                          {storeMap.get(pos.storeLocationId) ?? 'المخزن'}
                        </span>
                        {pos.expiryDate && <ExpiryBadge expiryDate={pos.expiryDate} />}
                      </div>
                      <div className="text-[11px] text-slate-500">
                        {pos.batchReference ? `تشغيلة: ${pos.batchReference}` : 'مخزون عام بدون تشغيلة'}
                      </div>
                      <div className="mt-1 flex items-center gap-2 text-xs text-slate-600">
                        <span>الرصيد:</span>
                        <PackQuantityDisplay
                          display={pos.quantityDisplay}
                          quantity={pos.quantity}
                          exactNumerator={pos.exactQuantityNumerator}
                          exactDenominator={pos.exactQuantityDenominator}
                          isUnestablished={pos.stockStatus === 'NotEstablished' || pos.quantity === null}
                          unestablishedMessage="غير مثبت"
                        />
                      </div>
                    </button>
                  )
                })}
              </div>
            </div>
          )}
        </Card>

        {/* Step 2: Fast Quantity & Reason */}
        {activePosition && (
          <Card className="border-slate-200 bg-white p-5 shadow-xs space-y-4">
            <h2 className="text-sm font-bold text-slate-800 flex items-center gap-2">
              <span className="flex size-6 items-center justify-center rounded-full bg-emerald-100 text-xs text-emerald-800 font-extrabold">2</span>
              بيانات التسوية
            </h2>

            {/* Quick Action Selector: Deduct vs Add */}
            <div className="grid grid-cols-2 gap-3">
              <button
                type="button"
                onClick={() => setAdjustmentType('deduct')}
                className={`flex items-center justify-center gap-2 py-3 rounded-xl border font-bold text-sm transition-all ${
                  adjustmentType === 'deduct'
                    ? 'border-rose-400 bg-rose-50 text-rose-700 shadow-xs ring-2 ring-rose-400/20'
                    : 'border-slate-200 bg-slate-50 text-slate-600 hover:bg-slate-100'
                }`}
              >
                <Minus className="size-4 text-rose-600" />
                عجز / تلف (خصم من الرصيد)
              </button>

              <button
                type="button"
                onClick={() => setAdjustmentType('add')}
                className={`flex items-center justify-center gap-2 py-3 rounded-xl border font-bold text-sm transition-all ${
                  adjustmentType === 'add'
                    ? 'border-emerald-400 bg-emerald-50 text-emerald-700 shadow-xs ring-2 ring-emerald-400/20'
                    : 'border-slate-200 bg-slate-50 text-slate-600 hover:bg-slate-100'
                }`}
              >
                <Plus className="size-4 text-emerald-600" />
                زيادة جردية (إضافة للرصيد)
              </button>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
              {/* Amount */}
              <div className="space-y-1.5">
                <label className="text-xs font-semibold text-slate-700">الكمية المراد تعديلها:</label>
                <Input
                  type="text"
                  value={amount}
                  onChange={(e) => setAmount(e.target.value)}
                  placeholder="مثال: 1 أو 2..."
                  className="font-bold text-lg text-center"
                  required
                />
              </div>

              {/* Unit definition */}
              <div className="space-y-1.5">
                <label className="text-xs font-semibold text-slate-700">الوحدة:</label>
                <Combobox
                  options={unitOptions}
                  value={selectedUnitId || activePosition.unitDefinitionId}
                  onChange={(val) => setSelectedUnitId(val ?? '')}
                  placeholder="اختر الوحدة (علبة / شريط)..."
                />
              </div>
            </div>

            {adjustmentType === 'deduct' && <div className="space-y-1.5"><label className="text-xs font-semibold text-slate-700">تصنيف الشطب</label><Combobox value={lossReason} onChange={value => { if (value) setLossReason(value as typeof lossReason) }} options={[{ value: 'ShortageWriteOff', label: 'عجز فعلي' }, { value: 'ExpiryWriteOff', label: 'منتهي الصلاحية' }, { value: 'DamageWriteOff', label: 'تلف أو كسر' }, { value: 'DestructionWriteOff', label: 'إتلاف معتمد' }, { value: 'OtherAuthorizedLoss', label: 'سبب خسارة معتمد آخر' }]} placeholder="اختار سبب الشطب" /></div>}

            {/* Quick Reason Chips */}
            <div className="space-y-1.5 pt-2">
              <label className="text-xs font-semibold text-slate-600">سبب التسوية:</label>
              <div className="flex flex-wrap gap-2">
                {['عجز جردي', 'تلف أو كسر في العبوة', 'منتهي الصلاحية (إكسباير)'].map((r) => (
                  <button
                    key={r}
                    type="button"
                    onClick={() => {
                      setQuickReason(r)
                      setCustomReason('')
                      setLossReason(r.includes('تلف') ? 'DamageWriteOff' : r.includes('منتهي') ? 'ExpiryWriteOff' : 'ShortageWriteOff')
                    }}
                    className={`px-3 py-1.5 rounded-lg text-xs font-semibold border transition-all ${
                      quickReason === r && !customReason
                        ? 'border-emerald-500 bg-emerald-100 text-emerald-900 font-bold'
                        : 'border-slate-200 bg-slate-50 text-slate-700 hover:bg-slate-100'
                    }`}
                  >
                    {r}
                  </button>
                ))}
              </div>
            </div>

            {/* Optional note */}
            <div className="space-y-1">
              <label className="text-[11px] text-slate-500">ملاحظات إضافية (اختياري):</label>
              <Input
                value={customReason}
                onChange={(e) => setCustomReason(e.target.value)}
                placeholder="اكتب ملاحظة تفصيلية إن لزم الأمر..."
              />
            </div>
          </Card>
        )}

        {/* Submit Bar */}
        <div className="flex items-center justify-between border-t border-slate-200 pt-4">
          <Button type="button" variant="outline" onClick={() => navigate('/inventory/stock')}>
            إلغاء
          </Button>

          <Button
            type="submit"
            disabled={!canAdjust || !activePosition || postMutation.isPending}
            className={`px-6 py-2.5 font-bold shadow-xs ${
              adjustmentType === 'deduct' ? 'bg-rose-600 hover:bg-rose-700' : 'bg-emerald-600 hover:bg-emerald-700'
            }`}
          >
            {postMutation.isPending ? 'جاري الحفظ...' : adjustmentType === 'deduct' ? 'تأكيد خصم الكمية' : 'تأكيد إضافة الكمية'}
          </Button>
        </div>
      </form>
    </div>
  )
}
