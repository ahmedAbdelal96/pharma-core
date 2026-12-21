import { useState, useEffect, useCallback, useMemo } from 'react'
import { useNavigate, useParams, Link, useLocation } from 'react-router-dom'
import { Plus, Trash2, ArrowRight, Save, Package, AlertCircle, AlertTriangle } from 'lucide-react'
import { Button } from '@/common/components/ui/button'
import { Input } from '@/common/components/ui/input'
import { FormField } from '@/common/components/forms/form-field'
import { Combobox, type ComboboxOption } from '@/common/components/primitives/combobox'
import { useSuppliers, usePurchase, useCreatePurchase, useUpdatePurchase } from '../hooks/usePurchases'
import { inventoryApi, useInventoryStores, type InventoryShortageItem } from '@/modules/inventory'
import { productsApi, usePackagingDefinition } from '@/modules/products-catalog'
import type { CreatePurchaseLineRequest } from '../types/purchases.types'
import { ApiError } from '@/common/api/api-error'
import { MoneyDisplay } from '@/common/components/pharmacy/money-display'
import {
  isValidPositiveQuantity,
  isValidNonNegativeQuantity,
  calculateProvisionalSubtotal,
  calculateProvisionalLineTotal,
} from '../utils/purchases-arithmetic'

interface EditableLine extends CreatePurchaseLineRequest {
  id: string // local client row id
  productName: string
  unitName: string
  availableUnits: Array<{ id: string; nameAr: string; levelOrder: number }>
}

export function PurchaseFormPage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const location = useLocation()
  const shortagePreset = (location.state as { shortage?: InventoryShortageItem } | null)?.shortage
  const isEditing = Boolean(id)

  // Stable session idempotency key initialized once per form session, reused across retries
  const [sessionKey] = useState(() => `purch-session-${Date.now()}-${Math.random().toString(36).substring(2, 9)}`)

  const [supplierId, setSupplierId] = useState('')
  const [storeLocationId, setStoreLocationId] = useState('')
  const [invoiceNumber, setInvoiceNumber] = useState('')
  const [invoiceDate, setInvoiceDate] = useState(() => new Date().toISOString().split('T')[0])
  const [notes, setNotes] = useState('')
  const [discountTotal, setDiscountTotal] = useState('0')
  const [chargesTotal, setChargesTotal] = useState('0')
  const [lines, setLines] = useState<EditableLine[]>([])
  const [errorMessage, setErrorMessage] = useState<string | null>(null)

  // Current line entry state
  const [selectedProductId, setSelectedProductId] = useState<string | null>(null)
  const [selectedUnitId, setSelectedUnitId] = useState('')
  const [quantityText, setQuantityText] = useState('')
  const [bonusQuantityText, setBonusQuantityText] = useState('')
  const [unitCost, setUnitCost] = useState('')
  const [expiryDate, setExpiryDate] = useState('')
  const [batchReference, setBatchReference] = useState('')

  const { data: suppliersData } = useSuppliers({ page: 1, pageSize: 100 })
  const { data: storesData } = useInventoryStores({ page: 1, pageSize: 50 })
  const { data: existingPurchase, isLoading: isLoadingPurchase } = usePurchase(id)

  // Query packaging definition specifically for selected medicine
  const {
    data: packagingDef,
    isLoading: isLoadingPackaging,
    isError: isPackagingError,
  } = usePackagingDefinition(selectedProductId || undefined)

  const createMutation = useCreatePurchase()
  const updateMutation = useUpdatePurchase()
  const isPending = createMutation.isPending || updateMutation.isPending

  // Pre-fill on editing draft
  useEffect(() => {
    if (existingPurchase && isEditing) {
      setSupplierId(existingPurchase.supplierId)
      setStoreLocationId(existingPurchase.storeLocationId)
      setInvoiceNumber(existingPurchase.invoiceNumber)
      setInvoiceDate(existingPurchase.invoiceDate)
      setNotes(existingPurchase.notes ?? '')
      setDiscountTotal(String(existingPurchase.discountTotal))
      setChargesTotal(String(existingPurchase.chargesTotal))

      const mappedLines: EditableLine[] = existingPurchase.lines.map((l) => ({
        id: l.id,
        catalogProductId: l.catalogProductId,
        unitDefinitionId: l.unitDefinitionId,
        packagingDefinitionId: l.packagingDefinitionId,
        packagingVersionNumber: l.packagingVersionNumber,
        quantityText: l.quantityText,
        bonusQuantityText: l.bonusQuantityText,
        unitCost: l.unitCost,
        packagingSnapshotJson: l.packagingSnapshotJson,
        expiryDate: l.expiryDate,
        batchReference: l.batchReference,
        productName: `صنف #${l.lineNumber}`,
        unitName: 'وحدة',
        availableUnits: [],
      }))
      setLines(mappedLines)
    }
  }, [existingPurchase, isEditing])

  // Set default active store when stores load
  useEffect(() => {
    if (!storeLocationId && storesData?.items.length) {
      const activeStore = storesData.items.find((s) => s.lifecycle === 'Active')
      if (activeStore) setStoreLocationId(activeStore.id)
    }
  }, [storesData, storeLocationId])

  // Known product options cache to preserve selection label across searches
  const [knownOptions, setKnownOptions] = useState<ComboboxOption[]>([])

  useEffect(() => {
    if (!shortagePreset || isEditing) return
    setSelectedProductId(shortagePreset.productId)
    setSelectedUnitId(shortagePreset.unitDefinitionId)
    setQuantityText(shortagePreset.suggestedQuantityText || shortagePreset.remainingQuantityText || shortagePreset.requestedQuantityText || '1')
    setSupplierId(shortagePreset.preferredSupplierId ?? '')
    setStoreLocationId(shortagePreset.storeId)
    setInvoiceNumber(`SHORT-${Date.now()}`)
    setNotes(`مسودة محضرة من النواقص: ${shortagePreset.productNameAr}`)
    setKnownOptions([{ value: shortagePreset.productId, label: shortagePreset.productNameAr }])
  }, [shortagePreset, isEditing])

  // Server-side searchable product fetcher for Combobox
  const handleAsyncProductSearch = useCallback(async (query: string): Promise<readonly ComboboxOption[]> => {
    try {
      const res = await productsApi.list({
        page: 1,
        pageSize: 30,
        search: query.trim() || undefined,
        lifecycle: 'Active',
      })
      const opts = res.items.map((prod) => ({
        value: prod.id,
        label: prod.nameAr,
        description: [prod.primaryIdentifier, prod.nameEn].filter(Boolean).join(' • '),
      }))
      setKnownOptions((prev) => {
        const map = new Map(prev.map((o) => [o.value, o]))
        opts.forEach((o) => map.set(o.value, o))
        return Array.from(map.values())
      })
      return opts
    } catch {
      return []
    }
  }, [])

  // Combobox options: preserve selected medicine so it remains visible
  const productOptions = useMemo(() => {
    if (selectedProductId) {
      const found = knownOptions.find((o) => o.value === selectedProductId)
      if (found) return [found]
    }
    return []
  }, [selectedProductId, knownOptions])

  // Determine approved purchasable units for selected medicine (PUR-D04)
  const isApprovedPackaging = Boolean(packagingDef && packagingDef.status === 'Approved')
  const purchasableLevels = useMemo(() => {
    if (!packagingDef || !isApprovedPackaging || !packagingDef.levels) return []
    return packagingDef.levels.filter((lvl) => lvl.purchasable)
  }, [packagingDef, isApprovedPackaging])

  const availableUnits = useMemo(() => {
    return purchasableLevels.map((lvl) => ({
      id: lvl.unit?.id ?? lvl.unitDefinitionId ?? '',
      nameAr: lvl.unit?.nameAr ?? 'وحدة',
      levelOrder: lvl.levelOrder,
    }))
  }, [purchasableLevels])

  // Auto-select lowest order purchasable unit (e.g. علبة / reference unit)
  useEffect(() => {
    if (availableUnits.length > 0) {
      if (!selectedUnitId || !availableUnits.some((u) => u.id === selectedUnitId)) {
        setSelectedUnitId(availableUnits[0].id)
      }
    } else {
      setSelectedUnitId('')
    }
  }, [availableUnits, selectedUnitId])

  const shortageUnitNeedsReview = Boolean(shortagePreset && packagingDef?.status === 'Approved'
    && !packagingDef.levels.some(level => level.unit.id === shortagePreset.unitDefinitionId && level.purchasable))
  useEffect(() => {
    if (shortageUnitNeedsReview) setQuantityText('')
  }, [shortageUnitNeedsReview])

  const handleAddLine = () => {
    setErrorMessage(null)
    if (!selectedProductId) {
      setErrorMessage('يرجى اختيار الدواء / الصنف أولاً.')
      return
    }

    if (!isApprovedPackaging || !packagingDef) {
      setErrorMessage('لا يمكن إضافة الصنف: الصنف ليس له تعريف عبوات ووحدات معتمد (PUR-D04).')
      return
    }

    if (availableUnits.length === 0) {
      setErrorMessage('لا توجد وحدات شراء معتمدة ومصرح بشرائها لهذا الصنف.')
      return
    }

    if (!selectedUnitId) {
      setErrorMessage('يرجى اختيار وحدة الشراء المعتمدة.')
      return
    }

    if (!isValidPositiveQuantity(quantityText)) {
      setErrorMessage('يرجى إدخال كمية شراء صحيحة وموجبة (مثال: 5 أو 0.5 أو 1/2).')
      return
    }

    if (bonusQuantityText.trim() && !isValidNonNegativeQuantity(bonusQuantityText)) {
      setErrorMessage('كمية البونص غير صحيحة، يرجى إدخال رقم موجب أو صفر.')
      return
    }

    const costNum = parseFloat(unitCost)
    if (isNaN(costNum) || costNum < 0 || !unitCost.trim()) {
      setErrorMessage('يرجى إدخال سعر شراء صحيح للصنف.')
      return
    }

    const selectedUnitObj = availableUnits.find((u) => u.id === selectedUnitId)
    const productLabel = knownOptions.find((o) => o.value === selectedProductId)?.label ?? 'صنف مسجل'

    const newLine: EditableLine = {
      id: `temp-${Date.now()}-${Math.random()}`,
      catalogProductId: selectedProductId,
      unitDefinitionId: selectedUnitId,
      packagingDefinitionId: packagingDef.id,
      packagingVersionNumber: packagingDef.versionNumber,
      quantityText: quantityText.trim(),
      bonusQuantityText: bonusQuantityText.trim() || null,
      unitCost: costNum,
      packagingSnapshotJson: null,
      expiryDate: expiryDate.trim() || null,
      batchReference: batchReference.trim() || null,
      productName: productLabel,
      unitName: selectedUnitObj?.nameAr ?? 'وحدة',
      availableUnits,
    }

    setLines([...lines, newLine])

    // Reset line input state
    setSelectedProductId(null)
    setSelectedUnitId('')
    setQuantityText('')
    setBonusQuantityText('')
    setUnitCost('')
    setExpiryDate('')
    setBatchReference('')
  }

  const handleRemoveLine = (idToRemove: string) => {
    setLines(lines.filter((l) => l.id !== idToRemove))
  }

  const subtotal = calculateProvisionalSubtotal(lines)
  const displayedGrandTotal = Math.max(0, subtotal - (Number(discountTotal) || 0) + (Number(chargesTotal) || 0))

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setErrorMessage(null)

    if (!supplierId) {
      setErrorMessage('يرجى اختيار شركة التوزيع / المورد.')
      return
    }
    if (!storeLocationId) {
      setErrorMessage('يرجى اختيار مخزن الاستلام.')
      return
    }
    if (!invoiceNumber.trim()) {
      setErrorMessage('يرجى إدخال رقم فاتورة المورد.')
      return
    }
    if (lines.length === 0) {
      setErrorMessage('لا يمكن حفظ الفاتورة بدون إضافة صنف واحد على الأقل.')
      return
    }

    const discountValue = Number(discountTotal || '0')
    const chargesValue = Number(chargesTotal || '0')
    if (!Number.isFinite(discountValue) || discountValue < 0 || discountValue > subtotal || !Number.isFinite(chargesValue) || chargesValue < 0) {
      setErrorMessage('راجع خصم الفاتورة ومصاريف الاستحواذ؛ الخصم لا يتجاوز إجمالي الأصناف.')
      return
    }

    try {
      const cleanLines = lines.map((l) => ({
        catalogProductId: l.catalogProductId,
        unitDefinitionId: l.unitDefinitionId,
        packagingDefinitionId: l.packagingDefinitionId ?? null,
        packagingVersionNumber: l.packagingVersionNumber ?? null,
        quantityText: l.quantityText,
        bonusQuantityText: l.bonusQuantityText || null,
        unitCost: l.unitCost,
        packagingSnapshotJson: l.packagingSnapshotJson ?? null,
        expiryDate: l.expiryDate || null,
        batchReference: l.batchReference || null,
        legacyCounterId: null,
        notes: null,
      }))

      if (isEditing && existingPurchase) {
        await updateMutation.mutateAsync({
          id: existingPurchase.id,
          data: {
            supplierId,
            storeLocationId,
            invoiceNumber: invoiceNumber.trim(),
            invoiceDate,
            discountTotal: discountValue,
            chargesTotal: chargesValue,
            idempotencyKey: `${sessionKey}-edit-${existingPurchase.id}`,
            notes: notes.trim() || null,
            lines: cleanLines,
            concurrencyToken: existingPurchase.concurrencyToken,
          },
        })
        navigate(`/purchases/${existingPurchase.id}`)
      } else {
        const created = await createMutation.mutateAsync({
          supplierId,
          storeLocationId,
          invoiceNumber: invoiceNumber.trim(),
          invoiceDate,
          discountTotal: discountValue,
          chargesTotal: chargesValue,
          idempotencyKey: `${sessionKey}-new`,
          notes: notes.trim() || null,
          lines: cleanLines,
        })
        if (shortagePreset) {
          const matched = created.lines.find(line => line.catalogProductId === shortagePreset.productId && line.unitDefinitionId === shortagePreset.unitDefinitionId)
          if (!matched) throw new Error('تم حفظ المسودة لكن تعذر تحديد سطر النقص لربطه.')
          await inventoryApi.linkShortagesToPurchaseDraft([{ shortageId: shortagePreset.id, purchaseDocumentId: created.id, purchaseLineId: matched.id, quantityText: matched.quantityText }])
        }
        navigate(`/purchases/${created.id}`)
      }
    } catch (err) {
      if (err instanceof ApiError) {
        setErrorMessage(err.message)
      } else {
        setErrorMessage('حدث خطأ أثناء حفظ الفاتورة.')
      }
    }
  }

  if (isLoadingPurchase && isEditing) {
    return <div className="p-8 text-center text-sm text-muted-foreground">جاري تحميل مسودة الفاتورة...</div>
  }

  return (
    <div className="space-y-6 max-w-6xl mx-auto" dir="rtl">
      {/* Top Header */}
      <div className="flex items-center justify-between border-b border-border pb-4">
        <div className="flex items-center gap-3">
          <Link to="/purchases">
            <Button variant="outline" size="sm" className="size-8 p-0" title="العودة لقائمة الفواتير">
              <ArrowRight className="size-4" />
            </Button>
          </Link>
          <div>
            <h1 className="text-xl font-black text-foreground">
              {isEditing ? `تعديل مسودة فاتورة التوريد (${invoiceNumber})` : 'تسجيل فاتورة مشتريات جديدة'}
            </h1>
            <p className="text-xs text-muted-foreground mt-0.5">
              إدخال تفاصيل الأصناف، وحدات الشراء المعتمدة، البونص وتواريخ الصلاحية
            </p>
          </div>
        </div>

        <Button
          type="submit"
          form="purchase-form"
          disabled={isPending}
          className="flex items-center gap-2 font-bold px-5"
        >
          <Save className="size-4" />
          <span>{isPending ? 'جاري الحفظ...' : isEditing ? 'حفظ التعديلات' : 'حفظ الفاتورة كمسودة'}</span>
        </Button>
      </div>

      {errorMessage && (
        <div className="flex items-center gap-2 rounded-xl border border-destructive/20 bg-destructive/10 p-3.5 text-xs font-bold text-destructive">
          <AlertCircle className="size-4 shrink-0" />
          <span>{errorMessage}</span>
        </div>
      )}

      <form id="purchase-form" onSubmit={handleSubmit} className="space-y-6">
        {/* Invoice Header Details */}
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4 bg-white dark:bg-card p-4 rounded-xl border border-border shadow-xs">
          <FormField label="شركة التوزيع / المورد" required>
            <div className="relative">
              <select
                value={supplierId}
                onChange={(e) => setSupplierId(e.target.value)}
                className="flex h-9 w-full rounded-md border border-input bg-transparent px-3 py-1 text-xs font-semibold shadow-xs transition-colors focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring"
                required
              >
                <option value="">-- اختر شركة التوزيع --</option>
                {suppliersData?.items.map((s) => (
                  <option key={s.id} value={s.id}>
                    {s.nameAr} ({s.code})
                  </option>
                ))}
              </select>
            </div>
          </FormField>

          <FormField label="رقم فاتورة المورد" required>
            <Input
              value={invoiceNumber}
              onChange={(e) => setInvoiceNumber(e.target.value)}
              placeholder="مثال: INV-98234"
              dir="ltr"
              required
            />
          </FormField>

          <FormField label="تاريخ الفاتورة" required>
            <Input
              type="date"
              value={invoiceDate}
              onChange={(e) => setInvoiceDate(e.target.value)}
              required
            />
          </FormField>

          <FormField label="مخزن الاستلام" required>
            <select
              value={storeLocationId}
              onChange={(e) => setStoreLocationId(e.target.value)}
              className="flex h-9 w-full rounded-md border border-input bg-transparent px-3 py-1 text-xs font-semibold shadow-xs transition-colors focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring"
              required
            >
              {storesData?.items.map((st) => (
                <option key={st.id} value={st.id}>
                  {st.nameAr} ({st.code})
                </option>
              ))}
            </select>
          </FormField>
        </div>

        {/* Fast Line Entry Bar */}
        <div className="bg-emerald-50/50 dark:bg-card p-4 rounded-xl border border-emerald-200/60 dark:border-border space-y-3">
          <div className="flex items-center justify-between border-b border-emerald-200/40 pb-2">
            <span className="text-xs font-extrabold text-foreground flex items-center gap-1.5">
              <Package className="size-4 text-primary" />
              <span>إضافة صنف للفاتورة (بحث خادم حي بالاسم أو الباركود)</span>
            </span>
          </div>

          {shortageUnitNeedsReview && <p role="status" className="mb-3 rounded-md border border-amber-300 bg-amber-50 p-3 text-sm text-amber-950">وحدة النقص مختلفة عن وحدات الشراء المعتمدة. اختار وحدة الشراء واكتب كميتها؛ ماحوّلناش الكمية تلقائيًا عشان ما نقرّبش الرصيد.</p>}
          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-7 gap-3 items-end">
            <div className="lg:col-span-2">
              <label className="text-[11px] font-bold text-foreground block mb-1">الصنف الدوائي *</label>
              <Combobox
                options={productOptions}
                value={selectedProductId}
                onChange={(val) => {
                  setSelectedProductId(val)
                  if (!val) {
                    setSelectedUnitId('')
                  }
                }}
                asyncSearch={async (q) => {
                  const opts = await handleAsyncProductSearch(q)
                  return opts
                }}
                placeholder="ابحث بالاسم أو الباركود..."
                searchPlaceholder="اكتب اسم الدواء أو الباركود..."
                emptyMessage="لم يتم العثور على أدوية مطابقة"
                className="w-full text-xs font-medium"
              />
            </div>

            <div>
              <label className="text-[11px] font-bold text-foreground block mb-1">وحدة الشراء المعتمدة *</label>
              <select
                value={selectedUnitId}
                onChange={(e) => setSelectedUnitId(e.target.value)}
                disabled={!selectedProductId || availableUnits.length === 0}
                className="flex h-9 w-full rounded-md border border-input bg-white dark:bg-card px-2.5 py-1 text-xs font-medium shadow-xs disabled:opacity-50"
              >
                {availableUnits.length === 0 ? (
                  <option value="">لا توجد وحدات شراء</option>
                ) : (
                  availableUnits.map((u) => (
                    <option key={u.id} value={u.id}>
                      {u.nameAr}
                    </option>
                  ))
                )}
              </select>
            </div>

            <div>
              <label className="text-[11px] font-bold text-foreground block mb-1">الكمية *</label>
              <Input
                type="text"
                value={quantityText}
                onChange={(e) => setQuantityText(e.target.value)}
                placeholder="مثال: 5 أو 0.5"
                className="h-9 bg-white dark:bg-card text-center font-bold"
                dir="ltr"
              />
            </div>

            <div>
              <label className="text-[11px] font-bold text-foreground block mb-1">البونص (مجاني)</label>
              <Input
                type="text"
                value={bonusQuantityText}
                onChange={(e) => setBonusQuantityText(e.target.value)}
                placeholder="0 (بونص)"
                className="h-9 bg-white dark:bg-card text-center"
                dir="ltr"
              />
            </div>

            <div>
              <label className="text-[11px] font-bold text-foreground block mb-1">سعر الشراء *</label>
              <Input
                type="number"
                step="0.01"
                min="0"
                value={unitCost}
                onChange={(e) => setUnitCost(e.target.value)}
                placeholder="0.00"
                className="h-9 bg-white dark:bg-card text-center font-mono font-bold"
                dir="ltr"
              />
            </div>

            <div>
              <Button
                type="button"
                onClick={handleAddLine}
                disabled={!selectedProductId || !isApprovedPackaging || availableUnits.length === 0}
                className="w-full h-9 font-bold flex items-center justify-center gap-1"
              >
                <Plus className="size-4" />
                <span>إدراج السطر</span>
              </Button>
            </div>
          </div>

          {/* PUR-D04 Packaging Compliance Feedback */}
          {selectedProductId && (
            <div className="pt-1">
              {isLoadingPackaging ? (
                <p className="text-[11px] text-muted-foreground animate-pulse">جاري التحقق من تعريف العبوات المعتمد لهذا الصنف...</p>
              ) : isPackagingError || !packagingDef ? (
                <div className="flex items-center gap-2 p-2 bg-rose-50 text-rose-800 border border-rose-200 rounded-md text-xs font-bold">
                  <AlertTriangle className="size-4 shrink-0 text-rose-600" />
                  <span>تنبيه (PUR-D04): هذا الصنف لا يمتلك تعريف عبوات مسجل. يجب تعريف واعتماد العبوات أولاً من شاشة الكتالوج قبل تسجيل فاتورة شراء.</span>
                </div>
              ) : packagingDef.status !== 'Approved' ? (
                <div className="flex items-center gap-2 p-2 bg-amber-50 text-amber-800 border border-amber-200 rounded-md text-xs font-bold">
                  <AlertTriangle className="size-4 shrink-0 text-amber-600" />
                  <span>تنبيه (PUR-D04): تعريف عبوات هذا الصنف بحالة ({packagingDef.status}) وغير معتمد. يقتصر التوريد على الأصناف ذات العبوات المعتمدة (Approved).</span>
                </div>
              ) : availableUnits.length === 0 ? (
                <div className="flex items-center gap-2 p-2 bg-amber-50 text-amber-800 border border-amber-200 rounded-md text-xs font-bold">
                  <AlertTriangle className="size-4 shrink-0 text-amber-600" />
                  <span>تنبيه: لا توجد وحدات مصرح بشرائها (purchasable) في تعريف عبوات هذا الصنف المعتمد.</span>
                </div>
              ) : (
                <p className="text-[11px] text-emerald-700 font-medium">
                  ✓ تعريف العبوات معتمد (الإصدار {packagingDef.versionNumber}) — الوحدات المتاحة للشراء: {availableUnits.map((u) => u.nameAr).join('، ')}
                </p>
              )}
            </div>
          )}

          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 pt-1 border-t border-emerald-200/30">
            <div>
              <label className="text-[11px] font-semibold text-muted-foreground block mb-1">تاريخ الصلاحية (اختياري الآن أو عند الاستلام)</label>
              <Input
                type="date"
                value={expiryDate}
                onChange={(e) => setExpiryDate(e.target.value)}
                className="h-8 bg-white dark:bg-card text-xs"
              />
            </div>
            <div>
              <label className="text-[11px] font-semibold text-muted-foreground block mb-1">رقم التشغيلة (Batch No)</label>
              <Input
                value={batchReference}
                onChange={(e) => setBatchReference(e.target.value)}
                placeholder="مثال: BN-2026-X"
                className="h-8 bg-white dark:bg-card text-xs font-mono"
                dir="ltr"
              />
            </div>
          </div>
        </div>

        {/* Invoice Lines Table */}
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-3 bg-white dark:bg-card p-3 rounded-xl border border-border shadow-xs">
          <div className="text-xs text-muted-foreground self-center">الخصم ومصاريف التوريد يتوزعوا على تكلفة الأصناف حسب قيمة كل سطر.</div>
          <FormField label="خصم الفاتورة">
            <Input inputMode="decimal" value={discountTotal} onChange={(event) => setDiscountTotal(event.target.value)} className="h-9" dir="ltr" />
          </FormField>
          <FormField label="مصاريف استحواذ موثقة">
            <Input inputMode="decimal" value={chargesTotal} onChange={(event) => setChargesTotal(event.target.value)} className="h-9" dir="ltr" />
          </FormField>
        </div>

        <div className="bg-white dark:bg-card rounded-xl border border-border shadow-xs overflow-hidden">
          <div className="p-3 border-b border-border bg-muted/30 flex items-center justify-between">
            <span className="text-xs font-bold text-foreground">أصناف الفاتورة المسجلة ({lines.length})</span>
            <div className="flex flex-col sm:flex-row sm:items-center gap-1 sm:gap-3 text-end">
              <span className="text-xs font-semibold text-muted-foreground">الإجمالي التقديري المؤقت:</span>
              <span className="text-sm font-extrabold text-primary"><MoneyDisplay value={displayedGrandTotal} /></span>
            </div>
          </div>
          <div className="flex flex-wrap justify-end gap-x-4 gap-y-1 border-t border-border px-3 py-2 text-xs">
            <span className="text-muted-foreground">إجمالي الأصناف: <MoneyDisplay value={subtotal} /></span>
            <span className="text-emerald-700">الخصم: <MoneyDisplay value={Number(discountTotal) || 0} /></span>
            <span className="text-muted-foreground">مصاريف الاستحواذ: <MoneyDisplay value={Number(chargesTotal) || 0} /></span>
            <strong className="text-foreground">المطلوب: <MoneyDisplay value={displayedGrandTotal} /></strong>
          </div>

          <div className="overflow-x-auto">
            <table className="w-full text-start text-xs">
              <thead className="bg-muted/50 border-b border-border text-muted-foreground font-bold">
                <tr>
                  <th className="p-2.5 text-center w-12">#</th>
                  <th className="p-2.5 text-start">الصنف</th>
                  <th className="p-2.5 text-center">الوحدة</th>
                  <th className="p-2.5 text-center">الكمية</th>
                  <th className="p-2.5 text-center">البونص</th>
                  <th className="p-2.5 text-center">سعر الشراء</th>
                  <th className="p-2.5 text-center">الإجمالي التقديري</th>
                  <th className="p-2.5 text-center">الصلاحية / التشغيلة</th>
                  <th className="p-2.5 text-center w-12">حذف</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {lines.length === 0 ? (
                  <tr>
                    <td colSpan={9} className="p-6 text-center text-muted-foreground">
                      لم يتم إدراج أي أصناف في الفاتورة بعد. استخدم شريط الإدخال السريع أعلاه لإضافة الأصناف.
                    </td>
                  </tr>
                ) : (
                  lines.map((l, index) => {
                    const lineTotal = calculateProvisionalLineTotal(l.quantityText, l.unitCost)

                    return (
                      <tr key={l.id} className="hover:bg-muted/40 transition-colors">
                        <td className="p-2.5 text-center font-mono font-bold text-muted-foreground">{index + 1}</td>
                        <td className="p-2.5 font-bold text-foreground">{l.productName}</td>
                        <td className="p-2.5 text-center font-medium">{l.unitName}</td>
                        <td className="p-2.5 text-center font-bold font-mono" dir="ltr">
                          {l.quantityText}
                        </td>
                        <td className="p-2.5 text-center font-mono text-emerald-600 font-bold" dir="ltr">
                          {l.bonusQuantityText || '—'}
                        </td>
                        <td className="p-2.5 text-center font-mono">
                          <MoneyDisplay value={l.unitCost} />
                        </td>
                        <td className="p-2.5 text-center font-bold text-foreground">
                          <MoneyDisplay value={lineTotal} />
                        </td>
                        <td className="p-2.5 text-center text-[11px] text-muted-foreground">
                          {l.expiryDate ? <span dir="ltr">{l.expiryDate}</span> : '—'}
                          {l.batchReference ? <span className="ms-1.5 font-mono">({l.batchReference})</span> : null}
                        </td>
                        <td className="p-2.5 text-center">
                          <button
                            type="button"
                            onClick={() => handleRemoveLine(l.id)}
                            className="text-muted-foreground hover:text-destructive transition-colors p-1"
                            title="حذف السطر"
                          >
                            <Trash2 className="size-4" />
                          </button>
                        </td>
                      </tr>
                    )
                  })
                )}
              </tbody>
            </table>
          </div>
          <div className="p-2 bg-muted/20 border-t border-border text-[11px] text-muted-foreground text-center">
            * الإجمالي المعروض تقديري مؤقت أثناء الإدخال — الإجمالي النهائي المعتمد والمرحل يحسبه الخادم بدقة فور الحفظ.
          </div>
        </div>

        {/* Notes */}
        <div className="bg-white dark:bg-card p-4 rounded-xl border border-border shadow-xs">
          <FormField label="ملاحظات الفاتورة والتوريد">
            <Input
              value={notes}
              onChange={(e) => setNotes(e.target.value)}
              placeholder="مثال: استلام دفعة من مندوب الشركة - بونص عرض نهاية الشهر"
            />
          </FormField>
        </div>
      </form>
    </div>
  )
}
