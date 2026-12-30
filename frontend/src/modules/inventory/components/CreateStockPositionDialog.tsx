import { useEffect, useMemo, useState } from 'react'
import { AlertCircle, CheckCircle2, Layers, Plus } from 'lucide-react'
import { useNavigate } from 'react-router-dom'
import {
  Alert,
  AlertDescription,
  AlertTitle,
  BidiText,
  Button,
  Combobox,
  Dialog,
  DialogCancelButton,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  FormField,
  GlobalBarcodeScannerCapture,
  Input,
} from '@/common/components'
import { useCreateStockIdentity, useInventoryStockDetail, useInventoryStores } from '../hooks/use-inventory'
import { inventoryApi } from '../services/inventory.api'
import type { BatchIdentityStatus, StockIdentity } from '../types/inventory.types'
import { parseInventoryError } from '../utils/inventory-error'

export interface CreateStockPositionDialogProps {
  readonly open: boolean
  readonly onOpenChange: (open: boolean) => void
  readonly initialProductId?: string
  readonly initialStoreId?: string
  readonly onSuccess?: (identity: StockIdentity) => void
  readonly onProceedToOpening?: (identity: StockIdentity) => void
}

const batchStatusOptions = [
  { value: 'NotSupplied', label: 'بدون رقم تشغيلة' },
  { value: 'Verified', label: 'تشغيلة مسجلة وموثقة' },
  { value: 'Absent', label: 'تشغيلة غير متوفرة' },
  { value: 'ExpiryOnly', label: 'تاريخ صلاحية فقط' },
]

export function CreateStockPositionDialog({
  open,
  onOpenChange,
  initialProductId,
  initialStoreId,
  onSuccess,
  onProceedToOpening,
}: CreateStockPositionDialogProps) {
  const navigate = useNavigate()
  const createMutation = useCreateStockIdentity()

  // Form states
  const [selectedProductId, setSelectedProductId] = useState<string>(initialProductId ?? '')
  const [selectedStoreId, setSelectedStoreId] = useState<string>(initialStoreId ?? '')
  const [selectedUnitId, setSelectedUnitId] = useState<string>('')
  const [expiryDate, setExpiryDate] = useState<string>('')
  const [batchStatus, setBatchStatus] = useState<BatchIdentityStatus>('NotSupplied')
  const [batchReference, setBatchReference] = useState<string>('')
  const [formError, setFormError] = useState<string | null>(null)
  const [createdIdentity, setCreatedIdentity] = useState<StockIdentity | null>(null)

  // Sync initial props
  useEffect(() => {
    if (open) {
      if (initialProductId) setSelectedProductId(initialProductId)
      if (initialStoreId) setSelectedStoreId(initialStoreId)
      setFormError(null)
      setCreatedIdentity(null)
    }
  }, [open, initialProductId, initialStoreId])

  // Queries
  const storesQuery = useInventoryStores({ page: 1, pageSize: 100 })
  const detailQuery = useInventoryStockDetail(selectedProductId || undefined)
  const detail = detailQuery.data

  const activeStores = useMemo(() => {
    return (storesQuery.data?.items ?? []).filter((s) => s.lifecycle === 'Active')
  }, [storesQuery.data?.items])

  const storeOptions = useMemo(() => {
    return activeStores.map((store) => ({
      value: store.id,
      label: `${store.nameAr} (${store.code})`,
    }))
  }, [activeStores])

  // Set default store when active stores load
  useEffect(() => {
    if (!selectedStoreId && activeStores.length > 0) {
      setSelectedStoreId(activeStores[0].id)
    }
  }, [selectedStoreId, activeStores])

  // Packaging units options
  const unitOptions = useMemo(() => {
    if (!detail?.approvedPackaging?.levels) return []
    return detail.approvedPackaging.levels.map((level) => ({
      value: level.unit.id,
      label: `${level.unit.nameAr} ${
        level.levelOrder === 1 ? '(الوحدة المرجعية - علبة)' : `(المستوى ${level.levelOrder})`
      }`,
    }))
  }, [detail?.approvedPackaging?.levels])

  // Set default unit to level 1 reference unit
  useEffect(() => {
    if (detail?.approvedPackaging?.levels && detail.approvedPackaging.levels.length > 0) {
      const refLevel = detail.approvedPackaging.levels.find((l) => l.levelOrder === 1)
      setSelectedUnitId(refLevel ? refLevel.unit.id : detail.approvedPackaging.levels[0].unit.id)
    } else {
      setSelectedUnitId('')
    }
  }, [detail?.approvedPackaging?.levels])

  // Check for duplicate positions
  const isDuplicate = useMemo(() => {
    if (!detail?.positions || !selectedStoreId || !selectedUnitId) return false
    const normExpiry = expiryDate || null
    const normBatch = batchStatus === 'Verified' ? batchReference.trim() || null : null

    return detail.positions.some(
      (pos) =>
        pos.storeLocationId === selectedStoreId &&
        pos.unitDefinitionId === selectedUnitId &&
        (pos.expiryDate ?? null) === normExpiry &&
        pos.batchIdentityStatus === batchStatus &&
        (pos.batchReference ?? null) === normBatch
    )
  }, [detail?.positions, selectedStoreId, selectedUnitId, expiryDate, batchStatus, batchReference])

  const handleScan = async (barcode: string) => {
    setFormError(null)
    try {
      const res = await inventoryApi.stock({ search: barcode, pageSize: 20 })
      const exact = res.items.filter((item) => item.primaryIdentifier?.trim().toLowerCase() === barcode.trim().toLowerCase())
      const candidates = exact.length ? exact : res.items
      const productIds = [...new Set(candidates.map((item) => item.productId))]
      if (productIds.length !== 1) {
        setFormError(productIds.length ? 'الباركود ده مرتبط بأكتر من صنف — اختار الصنف الصح من البحث بالاسم.' : `مش لاقي صنف بالباركود ده: ${barcode}`)
        return
      }
      setSelectedProductId(productIds[0])
    } catch {
      setFormError('حصلت مشكلة واحنا بندور على الصنف، جرّب تمسح تاني.')
    }
  }

  const handleSearchMedicines = async (query: string) => {
    if (!query.trim()) return []
    try {
      const res = await inventoryApi.stock({ search: query.trim(), pageSize: 20 })
      return res.items.map((item) => ({
        value: item.productId,
        label: item.nameAr,
        description: item.primaryIdentifier ? `كود: ${item.primaryIdentifier}` : undefined,
      }))
    } catch {
      return []
    }
  }

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setFormError(null)

    if (!selectedProductId) {
      setFormError('يرجى اختيار الصنف أولاً.')
      return
    }

    if (!detail?.approvedPackaging) {
      setFormError('الصنف لا يحتوي على تعريف عبوة معتمد. يجب اعتماد العبوة من كتالوج الأصناف أولاً.')
      return
    }

    if (!selectedStoreId) {
      setFormError('يرجى اختيار المخزن.')
      return
    }

    if (!selectedUnitId) {
      setFormError('يرجى اختيار وحدة المخزون.')
      return
    }

    if (batchStatus === 'Verified' && !batchReference.trim()) {
      setFormError('يرجى إدخال رقم التشغيلة عند اختيار حالة (تشغيلة موثقة).')
      return
    }

    if (isDuplicate) {
      setFormError('يوجد بالفعل موضع مخزون مسجل بنفس الصنف والمخزن والوحدة والتشغيلة وتاريخ الصلاحية.')
      return
    }

    try {
      const created = await createMutation.mutateAsync({
        catalogProductId: selectedProductId,
        storeLocationId: selectedStoreId,
        unitDefinitionId: selectedUnitId,
        provenance: 'MODERN',
        expiryDate: expiryDate ? expiryDate : null,
        batchIdentityStatus: batchStatus,
        batchReference: batchStatus === 'Verified' ? batchReference.trim() : null,
      })

      setCreatedIdentity(created)
      if (onSuccess) onSuccess(created)
    } catch (err) {
      const parsed = parseInventoryError(err, 'تعذر إنشاء موضع المخزون.')
      setFormError(parsed.message)
    }
  }

  const handleProceed = () => {
    if (!createdIdentity) return
    onOpenChange(false)
    if (onProceedToOpening) {
      onProceedToOpening(createdIdentity)
    } else {
      navigate(
        `/inventory/opening-balances?stockIdentityId=${createdIdentity.id}&productId=${selectedProductId}`
      )
    }
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      {open && <GlobalBarcodeScannerCapture scope="dialog" onScan={handleScan} />}
      <DialogContent className="max-w-xl" dir="rtl">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2 text-lg">
            <Layers className="size-5 text-emerald-600" />
            تحديد موقع ومواصفات الصنف بالمخزن
          </DialogTitle>
          <DialogDescription>
            تحديد المخزن التابع له الصنف، تاريخ الصلاحية، ورقم التشغيلة لربط الرصيد به.
          </DialogDescription>
        </DialogHeader>

        {createdIdentity ? (
          <div className="space-y-4 py-3">
            <Alert variant="default" className="border-emerald-200 bg-emerald-50 text-emerald-900">
              <CheckCircle2 className="size-5 text-emerald-600" />
              <AlertTitle className="font-bold">تم إنشاء موضع المخزون بنجاح!</AlertTitle>
              <AlertDescription className="mt-1 text-xs">
                تم تسجيل موضع المخزون في النظام الحديث. يمكنك الآن الانتقال مباشرة لتسجيل رصيد بداية تشغيلي معتمد
                لهذا الموضع.
              </AlertDescription>
            </Alert>

            <div className="rounded-lg border border-slate-200 bg-slate-50 p-3 text-xs space-y-1">
              <p>
                <span className="font-semibold text-slate-600">الصنف:</span>{' '}
                {detail?.item.nameAr}
              </p>
              <p>
                <span className="font-semibold text-slate-600">المخزن:</span>{' '}
                {activeStores.find((s) => s.id === createdIdentity.storeLocationId)?.nameAr ??
                  createdIdentity.storeLocationId}
              </p>
              <p>
                <span className="font-semibold text-slate-600">الوحدة:</span>{' '}
                {detail?.approvedPackaging?.levels.find((l) => l.unit.id === createdIdentity.unitDefinitionId)?.unit
                  .nameAr ?? 'وحدة معتمدة'}
              </p>
              {createdIdentity.expiryDate && (
                <p>
                  <span className="font-semibold text-slate-600">تاريخ الصلاحية:</span>{' '}
                  <BidiText>{createdIdentity.expiryDate}</BidiText>
                </p>
              )}
              {createdIdentity.batchReference && (
                <p>
                  <span className="font-semibold text-slate-600">التشغيلة:</span>{' '}
                  <BidiText>{createdIdentity.batchReference}</BidiText>
                </p>
              )}
            </div>

            <DialogFooter className="flex gap-2 sm:justify-start">
              <Button type="button" onClick={handleProceed} className="gap-1.5">
                <Plus className="size-4" />
                إضافة رصيد بداية للصنف
              </Button>
              <Button type="button" variant="outline" onClick={() => onOpenChange(false)}>
                إغلاق
              </Button>
            </DialogFooter>
          </div>
        ) : (
          <form onSubmit={handleSubmit} className="space-y-4 py-2">
            {formError && (
              <Alert variant="destructive">
                <AlertCircle className="size-4" />
                <AlertTitle>خطأ في إنشاء الموضع</AlertTitle>
                <AlertDescription>{formError}</AlertDescription>
              </Alert>
            )}

            {/* Medicine Selection */}
            {initialProductId && detail ? (
              <div className="rounded-lg border border-slate-200 bg-slate-50 p-3">
                <span className="text-xs font-semibold text-slate-500">الصنف المحدد:</span>
                <p className="font-bold text-slate-900">{detail.item.nameAr}</p>
                <p className="text-xs text-slate-500">
                  {detail.item.primaryIdentifier ? (
                    <span>كود الصنف: <BidiText className="font-mono">{detail.item.primaryIdentifier}</BidiText></span>
                  ) : (
                    'بدون كود'
                  )}
                </p>
              </div>
            ) : (
              <FormField label="الصنف" required hint="ابحث باسم الدواء أو الكود أو الباركود">
                <Combobox
                  value={selectedProductId}
                  onChange={(val) => {
                    setSelectedProductId(val ?? '')
                    setFormError(null)
                  }}
                  asyncSearch={handleSearchMedicines}
                  placeholder="ابحث واختر الصنف..."
                  searchPlaceholder="اكتب اسم الدواء..."
                />
              </FormField>
            )}

            {/* Packaging status alert if no packaging */}
            {selectedProductId && detailQuery.isSuccess && !detail?.approvedPackaging && (
              <Alert variant="warning">
                <AlertCircle className="size-4" />
                <AlertTitle>لا يوجد تعريف عبوة معتمد</AlertTitle>
                <AlertDescription className="text-xs">
                  هذا الصنف لا يملك تعريف عبوة معتمد في كتالوج الأصناف. وفقاً لمعايير الصيدلية، لا يمكن فتح موضع مخزون
                  أو رصيد للصنف قبل اعتماد تعريف العبوة ووحداتها أولاً.
                </AlertDescription>
              </Alert>
            )}

            {/* Store & Unit Selection */}
            <div className="grid gap-3 sm:grid-cols-2">
              <FormField label="المخزن" required>
                <Combobox
                  options={storeOptions}
                  value={selectedStoreId}
                  onChange={(val) => {
                    setSelectedStoreId(val ?? '')
                    setFormError(null)
                  }}
                  placeholder="اختر المخزن..."
                />
              </FormField>

              <FormField
                label="وحدة المخزون"
                required
                hint={
                  unitOptions.length > 0
                    ? 'يُفضّل اختيار الوحدة المرجعية (العلبة) لموضع المخزون'
                    : 'تتطلب وجود تعريف عبوة معتمد'
                }
              >
                <Combobox
                  options={unitOptions}
                  value={selectedUnitId}
                  onChange={(val) => {
                    setSelectedUnitId(val ?? '')
                    setFormError(null)
                  }}
                  placeholder={unitOptions.length > 0 ? 'اختر الوحدة...' : 'بانتظار العبوة...'}
                  disabled={unitOptions.length === 0}
                />
              </FormField>
            </div>

            {/* Expiry & Batch */}
            <div className="grid gap-3 sm:grid-cols-2">
              <FormField label="تاريخ الصلاحية (اختياري)">
                <Input
                  type="date"
                  value={expiryDate}
                  onChange={(e) => {
                    setExpiryDate(e.target.value)
                    setFormError(null)
                  }}
                  placeholder="YYYY-MM-DD"
                />
              </FormField>

              <FormField label="حالة التشغيلة" required>
                <Combobox
                  options={batchStatusOptions}
                  value={batchStatus}
                  onChange={(val) => {
                    const status = (val as BatchIdentityStatus) || 'NotSupplied'
                    setBatchStatus(status)
                    if (status !== 'Verified') setBatchReference('')
                    setFormError(null)
                  }}
                  clearable={false}
                />
              </FormField>
            </div>

            {batchStatus === 'Verified' && (
              <FormField label="رقم التشغيلة" required>
                <Input
                  value={batchReference}
                  onChange={(e) => {
                    setBatchReference(e.target.value)
                    setFormError(null)
                  }}
                  placeholder="أدخل رقم التشغيلة..."
                  className="font-mono"
                />
              </FormField>
            )}

            {isDuplicate && (
              <div className="rounded-lg border border-rose-200 bg-rose-50 p-2.5 text-xs text-rose-800 flex items-center gap-2">
                <AlertCircle className="size-4 text-rose-600 shrink-0" />
                <span>يوجد موضع مخزون مسجل مسبقاً بنفس الأبعاد المختارة. لا يمكن إنشاء موضع مكرر.</span>
              </div>
            )}

            <DialogFooter className="flex gap-2 sm:justify-start pt-2">
              <Button
                type="submit"
                disabled={createMutation.isPending || !selectedProductId || !detail?.approvedPackaging || isDuplicate}
              >
                {createMutation.isPending ? 'جاري الحفظ...' : 'حفظ موضع المخزون'}
              </Button>
              <DialogCancelButton onClick={() => onOpenChange(false)}>
                إلغاء
              </DialogCancelButton>
            </DialogFooter>
          </form>
        )}
      </DialogContent>
    </Dialog>
  )
}
