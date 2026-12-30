import { useState, useEffect } from 'react'
import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter } from '@/common/components/ui/dialog'
import { Input } from '@/common/components/ui/input'
import { FormField } from '@/common/components/forms/form-field'
import { FormActions } from '@/common/components/forms/form-actions'
import { useAddSupplierAssociation, useUpdateSupplierAssociation } from '../hooks/usePurchases'
import type { SupplierAssociation } from '../types/purchases.types'
import { ApiError } from '@/common/api/api-error'
import { productsApi, useProducts } from '@/modules/products-catalog'
import { Combobox } from '@/common/components'

interface SupplierAssociationDialogProps {
  readonly open: boolean
  readonly onOpenChange: (open: boolean) => void
  readonly supplierId: string
  readonly association?: SupplierAssociation | null
}

export function SupplierAssociationDialog({
  open,
  onOpenChange,
  supplierId,
  association,
}: SupplierAssociationDialogProps) {
  const [catalogProductId, setCatalogProductId] = useState('')
  const [supplierProductCode, setSupplierProductCode] = useState('')
  const [lastBuyPrice, setLastBuyPrice] = useState('')
  const [notes, setNotes] = useState('')
  const [isActive, setIsActive] = useState(true)
  const [errorMessage, setErrorMessage] = useState<string | null>(null)

  const { data: productsData, isLoading: isLoadingProducts } = useProducts({ page: 1, pageSize: 100, search: '' })
  const addMutation = useAddSupplierAssociation()
  const updateMutation = useUpdateSupplierAssociation()
  const isEditing = Boolean(association)
  const isPending = addMutation.isPending || updateMutation.isPending

  useEffect(() => {
    if (association) {
      setCatalogProductId(association.catalogProductId)
      setSupplierProductCode(association.supplierProductCode ?? '')
      setLastBuyPrice(association.lastBuyPrice ? String(association.lastBuyPrice) : '')
      setNotes(association.notes ?? '')
      setIsActive(association.isActive)
    } else {
      setCatalogProductId('')
      setSupplierProductCode('')
      setLastBuyPrice('')
      setNotes('')
      setIsActive(true)
    }
    setErrorMessage(null)
  }, [association, open])

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setErrorMessage(null)

    if (!isEditing && !catalogProductId) {
      setErrorMessage('يجب اختيار الدواء / الصنف أولاً.')
      return
    }

    try {
      const priceNum = lastBuyPrice.trim() ? parseFloat(lastBuyPrice) : undefined
      if (priceNum !== undefined && (isNaN(priceNum) || priceNum < 0)) {
        setErrorMessage('سعر الشراء يجب أن يكون رقماً صحيحاً أو عشرياً موجباً.')
        return
      }

      if (isEditing && association) {
        await updateMutation.mutateAsync({
          supplierId,
          associationId: association.id,
          data: {
            supplierProductCode: supplierProductCode.trim() || null,
            lastBuyPrice: priceNum ?? null,
            notes: notes.trim() || null,
            isActive,
            concurrencyToken: association.concurrencyToken,
          },
        })
      } else {
        await addMutation.mutateAsync({
          supplierId,
          data: {
            catalogProductId,
            supplierProductCode: supplierProductCode.trim() || null,
            lastBuyPrice: priceNum ?? null,
            notes: notes.trim() || null,
          },
        })
      }
      onOpenChange(false)
    } catch (err) {
      if (err instanceof ApiError) {
        setErrorMessage(err.message)
      } else {
        setErrorMessage('حدث خطأ أثناء ربط الصنف بالمورد.')
      }
    }
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-md" dir="rtl">
        <DialogHeader>
          <DialogTitle>{isEditing ? 'تعديل ربط الصنف بالمورد' : 'ربط صنف بقائمة أصناف المورد'}</DialogTitle>
        </DialogHeader>

        <form onSubmit={handleSubmit} className="space-y-4 pt-2">
          {errorMessage && (
            <div className="rounded-lg border border-destructive/20 bg-destructive/10 p-3 text-xs font-semibold text-destructive">
              {errorMessage}
            </div>
          )}

          {!isEditing ? (
            <FormField label="الدواء / الصنف" required>
              {/* Server search: the first 100 products are only a starting
                  list; typing reaches every product in the catalog. */}
              <Combobox
                value={catalogProductId || null}
                onChange={(value) => setCatalogProductId(value ?? '')}
                options={(productsData?.items ?? []).map((prod) => ({ value: prod.id, label: prod.nameAr }))}
                asyncSearch={async (query) => (await productsApi.list({ page: 1, pageSize: 100, search: query.trim() || undefined })).items.map((prod) => ({ value: prod.id, label: prod.nameAr }))}
                placeholder={isLoadingProducts ? 'جاري تحميل الأصناف…' : '-- اختر الدواء من الكتالوج --'}
                searchPlaceholder="ابحث باسم الصنف أو الباركود"
              />
            </FormField>
          ) : null}

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <FormField label="كود الصنف عند المورد">
              <Input
                value={supplierProductCode}
                onChange={(e) => setSupplierProductCode(e.target.value)}
                placeholder="مثال: U-10492"
                dir="ltr"
              />
            </FormField>

            <FormField label="آخر سعر شراء">
              <Input
                type="number"
                step="0.01"
                min="0"
                value={lastBuyPrice}
                onChange={(e) => setLastBuyPrice(e.target.value)}
                placeholder="0.00"
                dir="ltr"
              />
            </FormField>
          </div>

          <FormField label="ملاحظات توريد الصنف">
            <Input
              value={notes}
              onChange={(e) => setNotes(e.target.value)}
              placeholder="مثال: خصم إضافي 3% عند طلب 10 علب"
            />
          </FormField>

          {isEditing && (
            <div className="flex items-center gap-2 pt-1">
              <input
                type="checkbox"
                id="isAssociationActive"
                checked={isActive}
                onChange={(e) => setIsActive(e.target.checked)}
                className="size-4 rounded border-gray-300 text-primary focus:ring-primary"
              />
              <label htmlFor="isAssociationActive" className="text-xs font-bold text-foreground cursor-pointer">
                الصنف معتمد ومتاح للتوريد حالياً
              </label>
            </div>
          )}

          <DialogFooter className="pt-2">
            <FormActions
              submitLabel={isEditing ? 'حفظ التعديلات' : 'ربط الصنف'}
              isSubmitting={isPending}
              onCancel={() => onOpenChange(false)}
            />
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
