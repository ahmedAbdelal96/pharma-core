import { useState, useEffect } from 'react'
import { useNavigate, useParams, Link } from 'react-router-dom'
import { Plus, Trash2, ArrowRight, Save, Package, AlertCircle } from 'lucide-react'
import { Button } from '@/common/components/ui/button'
import { Input } from '@/common/components/ui/input'
import { FormField } from '@/common/components/forms/form-field'
import { useSuppliers, usePurchase, useCreatePurchase, useUpdatePurchase } from '../hooks/usePurchases'
import { useInventoryStores } from '@/modules/inventory/hooks/use-inventory'
import { useProducts } from '@/modules/products-catalog/hooks/use-products'
import { usePackagingUnits, usePackagingDefinition } from '@/modules/products-catalog/hooks/use-packaging'
import type { CreatePurchaseLineRequest } from '../types/purchases.types'
import { ApiError } from '@/common/api/api-error'
import { MoneyDisplay } from '@/common/components/pharmacy/money-display'

interface EditableLine extends CreatePurchaseLineRequest {
  id: string // local client row id
  productName: string
  availableUnits: Array<{ id: string; nameAr: string; levelOrder: number }>
}

export function PurchaseFormPage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const isEditing = Boolean(id)

  const [supplierId, setSupplierId] = useState('')
  const [storeLocationId, setStoreLocationId] = useState('')
  const [invoiceNumber, setInvoiceNumber] = useState('')
  const [invoiceDate, setInvoiceDate] = useState(() => new Date().toISOString().split('T')[0])
  const [notes, setNotes] = useState('')
  const [lines, setLines] = useState<EditableLine[]>([])
  const [errorMessage, setErrorMessage] = useState<string | null>(null)

  // Current line entry state
  const [selectedProductId, setSelectedProductId] = useState('')
  const [selectedUnitId, setSelectedUnitId] = useState('')
  const [quantityText, setQuantityText] = useState('')
  const [bonusQuantityText, setBonusQuantityText] = useState('')
  const [unitCost, setUnitCost] = useState('')
  const [expiryDate, setExpiryDate] = useState('')
  const [batchReference, setBatchReference] = useState('')

  const { data: suppliersData } = useSuppliers({ page: 1, pageSize: 100 })
  const { data: storesData } = useInventoryStores({ page: 1, pageSize: 50 })
  const { data: productsData } = useProducts({ page: 1, pageSize: 200, search: '' })
  const { data: unitsData } = usePackagingUnits()
  const { data: packagingDef } = usePackagingDefinition(selectedProductId || undefined)
  const { data: existingPurchase, isLoading: isLoadingPurchase } = usePurchase(id)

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

      const mappedLines: EditableLine[] = existingPurchase.lines.map((l) => {
        const prod = productsData?.items.find((p) => p.id === l.catalogProductId)
        return {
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
          productName: prod?.nameAr ?? 'صنف مسجل',
          availableUnits: [],
        }
      })
      setLines(mappedLines)
    }
  }, [existingPurchase, isEditing, productsData])

  // Set default store when stores load
  useEffect(() => {
    if (!storeLocationId && storesData?.items.length) {
      const activeStore = storesData.items.find((s) => s.lifecycle === 'Active')
      if (activeStore) setStoreLocationId(activeStore.id)
    }
  }, [storesData, storeLocationId])

  // When product changes in line entry, update available units
  const currentProduct = productsData?.items.find((p) => p.id === selectedProductId)
  const availableUnits = (packagingDef?.levels && packagingDef.levels.length > 0)
    ? packagingDef.levels.map((lvl) => ({
        id: lvl.unit?.id ?? lvl.unitDefinitionId ?? '',
        nameAr: lvl.unit?.nameAr ?? 'وحدة',
        levelOrder: lvl.levelOrder,
      }))
    : (unitsData?.items ?? []).map((u, idx) => ({
        id: u.id,
        nameAr: u.nameAr,
        levelOrder: idx + 1,
      }))

  useEffect(() => {
    if (availableUnits.length > 0 && !selectedUnitId) {
      setSelectedUnitId(availableUnits[0].id)
    }
  }, [availableUnits, selectedUnitId])

  const handleAddLine = () => {
    setErrorMessage(null)
    if (!selectedProductId) {
      setErrorMessage('يرجى اختيار الدواء / الصنف.')
      return
    }
    if (!selectedUnitId) {
      setErrorMessage('يرجى اختيار وحدة الشراء المعتمدة.')
      return
    }
    if (!quantityText.trim() || parseFloat(quantityText) <= 0) {
      setErrorMessage('يرجى إدخال كمية صحيحة موجبة.')
      return
    }
    const costNum = parseFloat(unitCost)
    if (isNaN(costNum) || costNum < 0) {
      setErrorMessage('يرجى إدخال سعر شراء صحيح.')
      return
    }

    const newLine: EditableLine = {
      id: `temp-${Date.now()}-${Math.random()}`,
      catalogProductId: selectedProductId,
      unitDefinitionId: selectedUnitId,
      quantityText: quantityText.trim(),
      bonusQuantityText: bonusQuantityText.trim() || null,
      unitCost: costNum,
      expiryDate: expiryDate.trim() || null,
      batchReference: batchReference.trim() || null,
      productName: currentProduct?.nameAr ?? 'صنف دوائي',
      availableUnits,
    }

    setLines([...lines, newLine])
    // Reset line fields
    setSelectedProductId('')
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

  const calculateSubtotal = () => {
    return lines.reduce((acc, line) => {
      const qty = parseFloat(line.quantityText) || 0
      const cost = line.unitCost || 0
      return acc + qty * cost
    }, 0)
  }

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
            idempotencyKey: `purch-update-${existingPurchase.id}-${Date.now()}`,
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
          idempotencyKey: `purch-new-${invoiceNumber.trim()}-${Date.now()}`,
          notes: notes.trim() || null,
          lines: cleanLines,
        })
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

  const subtotal = calculateSubtotal()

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
              <span>إضافة صنف للفاتورة (إدخال سريع ومباشر)</span>
            </span>
          </div>

          <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-7 gap-3 items-end">
            <div className="lg:col-span-2">
              <label className="text-[11px] font-bold text-foreground block mb-1">الصنف الدوائي *</label>
              <select
                value={selectedProductId}
                onChange={(e) => {
                  setSelectedProductId(e.target.value)
                  setSelectedUnitId('')
                }}
                className="flex h-9 w-full rounded-md border border-input bg-white dark:bg-card px-2.5 py-1 text-xs font-medium shadow-xs"
              >
                <option value="">-- اختر الصنف من الكتالوج --</option>
                {productsData?.items.map((prod) => (
                  <option key={prod.id} value={prod.id}>
                    {prod.nameAr}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label className="text-[11px] font-bold text-foreground block mb-1">وحدة الشراء *</label>
              <select
                value={selectedUnitId}
                onChange={(e) => setSelectedUnitId(e.target.value)}
                className="flex h-9 w-full rounded-md border border-input bg-white dark:bg-card px-2.5 py-1 text-xs font-medium shadow-xs"
              >
                {availableUnits.map((u) => (
                  <option key={u.id} value={u.id}>
                    {u.nameAr}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label className="text-[11px] font-bold text-foreground block mb-1">الكمية *</label>
              <Input
                type="number"
                step="any"
                min="0.01"
                value={quantityText}
                onChange={(e) => setQuantityText(e.target.value)}
                placeholder="1"
                className="h-9 bg-white dark:bg-card text-center font-bold"
              />
            </div>

            <div>
              <label className="text-[11px] font-bold text-foreground block mb-1">البونص (مجاني)</label>
              <Input
                type="number"
                step="any"
                min="0"
                value={bonusQuantityText}
                onChange={(e) => setBonusQuantityText(e.target.value)}
                placeholder="0"
                className="h-9 bg-white dark:bg-card text-center"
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
                className="w-full h-9 font-bold flex items-center justify-center gap-1"
              >
                <Plus className="size-4" />
                <span>إدراج السطر</span>
              </Button>
            </div>
          </div>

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
        <div className="bg-white dark:bg-card rounded-xl border border-border shadow-xs overflow-hidden">
          <div className="p-3 border-b border-border bg-muted/30 flex items-center justify-between">
            <span className="text-xs font-bold text-foreground">أصناف الفاتورة المسجلة ({lines.length})</span>
            <div className="flex items-center gap-2">
              <span className="text-xs font-semibold text-muted-foreground">إجمالي الفاتورة:</span>
              <span className="text-sm font-extrabold text-primary">
                <MoneyDisplay value={subtotal} />
              </span>
            </div>
          </div>

          <div className="overflow-x-auto">
            <table className="w-full text-start text-xs">
              <thead className="bg-muted/50 border-b border-border text-muted-foreground font-bold">
                <tr>
                  <th className="p-2.5 text-center w-12">#</th>
                  <th className="p-2.5 text-start">الصنف</th>
                  <th className="p-2.5 text-center">الكمية</th>
                  <th className="p-2.5 text-center">البونص</th>
                  <th className="p-2.5 text-center">سعر الشراء</th>
                  <th className="p-2.5 text-center">الإجمالي</th>
                  <th className="p-2.5 text-center">الصلاحية / التشغيلة</th>
                  <th className="p-2.5 text-center w-12">حذف</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border">
                {lines.length === 0 ? (
                  <tr>
                    <td colSpan={8} className="p-6 text-center text-muted-foreground">
                      لم يتم إدراج أي أصناف في الفاتورة بعد. استخدم شريط الإدخال السريع أعلاه لإضافة الأصناف.
                    </td>
                  </tr>
                ) : (
                  lines.map((l, index) => {
                    const qty = parseFloat(l.quantityText) || 0
                    const lineTotal = qty * l.unitCost

                    return (
                      <tr key={l.id} className="hover:bg-muted/40 transition-colors">
                        <td className="p-2.5 text-center font-mono font-bold text-muted-foreground">{index + 1}</td>
                        <td className="p-2.5 font-bold text-foreground">{l.productName}</td>
                        <td className="p-2.5 text-center font-bold font-mono">
                          {l.quantityText}
                        </td>
                        <td className="p-2.5 text-center font-mono text-emerald-600 font-bold">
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
