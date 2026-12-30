import { useMemo, useState } from 'react'
import { ArrowLeft, CheckCircle2, Truck } from 'lucide-react'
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
import {
  useInventoryStock,
  useInventoryStockDetail,
  useInventoryStores,
  usePostTransfer,
} from '../hooks/use-inventory'
import { parseInventoryError } from '../utils/inventory-error'
import { isValidPositiveQuantity } from '../utils/packaging-quantity'

export function InventoryTransfersPage() {
  const navigate = useNavigate()
  const [searchParams] = useSearchParams()
  const preselectedProductId = searchParams.get('productId') ?? ''

  const { data: currentUser } = useCurrentUser()
  const permissions = useMemo(() => new Set(currentUser?.permissions ?? []), [currentUser?.permissions])
  const canTransfer = permissions.has('inventory.transfer.create')

  // Search & Selection states
  const [selectedProductId, setSelectedProductId] = useState(preselectedProductId)
  const [sourcePositionId, setSourcePositionId] = useState('')
  const [targetStoreId, setTargetStoreId] = useState('')
  const [quantity, setQuantity] = useState('1')
  const [selectedUnitId, setSelectedUnitId] = useState('')
  const [reason, setReason] = useState('تحويل بين الفروع')
  const [error, setError] = useState<string | null>(null)
  const [successResult, setSuccessResult] = useState<{ docId: string } | null>(null)
  const [idempotencyKey, setIdempotencyKey] = useState(
    () => `trf-${Date.now()}-${Math.random().toString(36).slice(2, 7)}`
  )

  // Medicine Autocomplete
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

  const selectMedicine = (val: string | null) => {
    setSelectedProductId(val ?? '')
    setSourcePositionId('')
    setTargetStoreId('')
    setError(null)
  }

  const handleScan = async (barcode: string) => {
    try {
      const resolution = await productsApi.resolve(barcode)
      if (resolution.outcome === 'SINGLE_MATCH') {
        const match = resolution.matches[0]
        setScannedOption({ value: match.productId, label: match.nameAr, description: `كود: ${barcode}` })
        selectMedicine(match.productId)
      } else {
        setError(resolution.outcome === 'AMBIGUOUS_MATCHES'
          ? 'الباركود ده مرتبط بأكتر من صنف — اختار الصنف الصح من البحث بالاسم.'
          : `مش لاقي صنف بالباركود ده: ${barcode}`)
      }
    } catch {
      setError('حصلت مشكلة واحنا بندور على الصنف، جرّب تمسح تاني.')
    }
  }

  // Stores
  const storesQuery = useInventoryStores({ page: 1, pageSize: 100 })
  const activeStores = useMemo(() => {
    return (storesQuery.data?.items ?? []).filter((s) => s.lifecycle === 'Active')
  }, [storesQuery.data?.items])

  const storeMap = useMemo(() => {
    const map = new Map<string, string>()
    for (const s of activeStores) map.set(s.id, `${s.nameAr} (${s.code})`)
    return map
  }, [activeStores])

  // Medicine Details & Packaging
  const detailQuery = useInventoryStockDetail(selectedProductId || undefined)
  const detail = detailQuery.data
  const positions = detail?.positions ?? []
  const packaging = detail?.approvedPackaging

  // Auto-pick first available source position
  const sourcePosition = useMemo(() => {
    if (sourcePositionId) {
      return positions.find((p) => p.id === sourcePositionId) ?? null
    }
    return positions[0] ?? null
  }, [positions, sourcePositionId])

  // Auto-pick unit
  const unitOptions = useMemo(() => {
    if (!packaging?.levels || packaging.levels.length === 0) {
      return sourcePosition ? [{ value: sourcePosition.unitDefinitionId, label: 'الوحدة المعتمدة' }] : []
    }
    return packaging.levels.map((level) => ({
      value: level.unit.id,
      label: `${level.unit.nameAr} ${
        level.levelOrder === 1 ? '(العبوة الأساسية)' : `(${level.unitsPerReferenceUnit} لكل عبوة)`
      }`,
    }))
  }, [packaging, sourcePosition])

  // Destination store options: all active stores EXCEPT source store
  const destinationStoreOptions = useMemo(() => {
    if (!sourcePosition) return []
    return activeStores
      .filter((s) => s.id !== sourcePosition.storeLocationId)
      .map((s) => ({
        value: s.id,
        label: `${s.nameAr} (${s.code})`,
      }))
  }, [activeStores, sourcePosition])

  // Match destination position for the chosen target store
  const matchingDestinationPos = useMemo(() => {
    if (!targetStoreId || !sourcePosition) return null
    return (
      positions.find(
        (p) =>
          p.storeLocationId === targetStoreId &&
          p.unitDefinitionId === sourcePosition.unitDefinitionId &&
          p.expiryDate === sourcePosition.expiryDate &&
          p.batchReference === sourcePosition.batchReference
      ) ?? null
    )
  }, [positions, targetStoreId, sourcePosition])

  const transferMutation = usePostTransfer()

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setError(null)
    setSuccessResult(null)

    if (!sourcePosition) {
      setError('يرجى اختيار الصنف ومخزن المصدر.')
      return
    }

    if (!targetStoreId) {
      setError('يرجى اختيار المخزن المحول إليه.')
      return
    }

    const unitToUse = selectedUnitId || sourcePosition.unitDefinitionId || unitOptions[0]?.value
    if (!unitToUse) {
      setError('يرجى اختيار وحدة التحويل.')
      return
    }

    if (!isValidPositiveQuantity(quantity)) {
      setError('يرجى إدخال كمية تحويل صحيحة أكبر من الصفر.')
      return
    }

    const docId = `TRF-${Date.now().toString().slice(-6)}`

    try {
      await transferMutation.mutateAsync({
        sourceStockIdentityId: sourcePosition.id,
        destinationStockIdentityId: matchingDestinationPos?.id,
        destinationStoreLocationId: targetStoreId,
        unitDefinitionId: unitToUse,
        quantityText: quantity.trim(),
        sourceModule: 'inventory',
        sourceDocumentId: docId,
        idempotencyKey,
        reason: reason.trim() || 'تحويل مخزني',
      })

      setSuccessResult({ docId })
      setQuantity('1')
      setIdempotencyKey(`trf-${Date.now()}-${Math.random().toString(36).slice(2, 7)}`)
    } catch (err) {
      const parsed = parseInventoryError(err, 'تعذر تنفيذ عملية التحويل.')
      setError(parsed.message)
    }
  }

  return (
    <div className="mx-auto max-w-4xl space-y-6">
      <GlobalBarcodeScannerCapture onScan={handleScan} enabled={canTransfer} />
      <div className="flex items-center justify-between">
        <Button variant="ghost" size="sm" onClick={() => navigate('/inventory/stock')}>
          <ArrowLeft className="me-1.5 size-4" />
          العودة للمخزون
        </Button>
      </div>

      <PageHeader
        title="التحويل بين المخازن (نقل بضاعة)"
        subtitle="نقل كمية معتمدة من صنف من مخزن لآخر مع خصمها وإضافتها وتوثيقها تلقائياً."
      />

      {successResult && (
        <Card className="border-emerald-200 bg-emerald-50 p-4 text-emerald-900 shadow-xs">
          <div className="flex items-center gap-2 font-bold">
            <CheckCircle2 className="size-5 text-emerald-600" />
            تم التحويل بنجاح ونقل الرصيد بين المخزنين! (إذن التحويل: {successResult.docId})
          </div>
          <div className="mt-3 flex gap-2">
            {selectedProductId && (
              <Button size="sm" onClick={() => navigate(`/inventory/stock/${selectedProductId}`)}>
                عرض أرصدة الصنف بالمخازن
              </Button>
            )}
            <Button
              variant="outline"
              size="sm"
              onClick={() => {
                setSuccessResult(null)
                setQuantity('1')
              }}
            >
              تحويل جديد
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
        {/* Step 1: Select Medicine */}
        <Card className="border-slate-200 bg-white p-5 shadow-xs space-y-4">
          <h2 className="text-sm font-bold text-slate-800 flex items-center gap-2">
            <span className="flex size-6 items-center justify-center rounded-full bg-emerald-100 text-xs text-emerald-800 font-extrabold">1</span>
            اختر الصنف المراد نقله
          </h2>

          <Combobox
            options={medicineOptions}
            value={selectedProductId}
            onChange={selectMedicine}
            placeholder="ابحث باسم الدواء أو الباركود..."
          />

          {/* Source Position Picker */}
          {positions.length > 0 && (
            <div className="space-y-2 pt-2 border-t border-slate-100">
              <label className="text-xs font-semibold text-slate-700">المخزن المحول منه (المصدر):</label>
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
                {positions.map((pos) => {
                  const isSelected = (sourcePosition?.id === pos.id)
                  const storeName = storeMap.get(pos.storeLocationId) ?? 'المخزن'
                  return (
                    <button
                      key={pos.id}
                      type="button"
                      onClick={() => setSourcePositionId(pos.id)}
                      className={`flex flex-col text-start p-3 rounded-xl border transition-all ${
                        isSelected
                          ? 'border-emerald-500 bg-emerald-50/70 shadow-xs ring-2 ring-emerald-500/20'
                          : 'border-slate-200 bg-slate-50/50 hover:bg-slate-100/60'
                      }`}
                    >
                      <div className="flex items-center justify-between">
                        <span className="font-bold text-xs text-slate-900">{storeName}</span>
                        {pos.expiryDate && <ExpiryBadge expiryDate={pos.expiryDate} />}
                      </div>
                      <div className="mt-1 flex items-center gap-2 text-xs text-slate-600">
                        <span>الرصيد المتاح:</span>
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

        {/* Step 2: Destination & Quantity */}
        {sourcePosition && (
          <Card className="border-slate-200 bg-white p-5 shadow-xs space-y-4">
            <h2 className="text-sm font-bold text-slate-800 flex items-center gap-2">
              <span className="flex size-6 items-center justify-center rounded-full bg-emerald-100 text-xs text-emerald-800 font-extrabold">2</span>
              المخزن المستلم والكمية
            </h2>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
              {/* Destination Store */}
              <div className="space-y-1.5">
                <label className="text-xs font-semibold text-slate-700">المخزن المحول إليه:</label>
                <Combobox
                  options={destinationStoreOptions}
                  value={targetStoreId}
                  onChange={(val) => {
                    setTargetStoreId(val ?? '')
                    setError(null)
                  }}
                  placeholder="اختر المخزن المستلم..."
                />
              </div>

              {/* Unit */}
              <div className="space-y-1.5">
                <label className="text-xs font-semibold text-slate-700">الوحدة:</label>
                <Combobox
                  options={unitOptions}
                  value={selectedUnitId || sourcePosition.unitDefinitionId}
                  onChange={(val) => setSelectedUnitId(val ?? '')}
                  placeholder="اختر الوحدة (علبة / شريط)..."
                />
              </div>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
              {/* Quantity */}
              <div className="space-y-1.5">
                <label className="text-xs font-semibold text-slate-700">الكمية المنقولة:</label>
                <Input
                  type="text"
                  value={quantity}
                  onChange={(e) => setQuantity(e.target.value)}
                  placeholder="مثال: 1 أو 5..."
                  className="font-bold text-lg text-center"
                  required
                />
              </div>

              {/* Reason */}
              <div className="space-y-1.5">
                <label className="text-xs font-semibold text-slate-700">ملاحظات / سبب النقل:</label>
                <Input
                  value={reason}
                  onChange={(e) => setReason(e.target.value)}
                  placeholder="مثال: تغذية الرف أو طلبية فرع..."
                />
              </div>
            </div>
          </Card>
        )}

        {/* Submit */}
        <div className="flex items-center justify-between border-t border-slate-200 pt-4">
          <Button type="button" variant="outline" onClick={() => navigate('/inventory/stock')}>
            إلغاء
          </Button>

          <Button
            type="submit"
            disabled={!canTransfer || !sourcePosition || !targetStoreId || transferMutation.isPending}
            className="px-6 py-2.5 font-bold shadow-xs bg-emerald-600 hover:bg-emerald-700"
          >
            <Truck className="me-2 size-4 shrink-0" />
            {transferMutation.isPending ? 'جاري التحويل...' : 'تأكيد نقل الكمية'}
          </Button>
        </div>
      </form>
    </div>
  )
}
