import { useState, useEffect } from 'react'
import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter } from '@/common/components/ui/dialog'
import { Input } from '@/common/components/ui/input'
import { FormField } from '@/common/components/forms/form-field'
import { FormActions } from '@/common/components/forms/form-actions'
import { useCreateSupplier, useUpdateSupplier } from '../hooks/usePurchases'
import type { SupplierSummary, SupplierLifecycle } from '../types/purchases.types'
import { ApiError } from '@/common/api/api-error'

interface SupplierDialogProps {
  readonly open: boolean
  readonly onOpenChange: (open: boolean) => void
  readonly supplier?: SupplierSummary | null
}

export function SupplierDialog({ open, onOpenChange, supplier }: SupplierDialogProps) {
  const [code, setCode] = useState('')
  const [nameAr, setNameAr] = useState('')
  const [nameEn, setNameEn] = useState('')
  const [phone, setPhone] = useState('')
  const [address, setAddress] = useState('')
  const [maxPayableLimit, setMaxPayableLimit] = useState('')
  const [lifecycle, setLifecycle] = useState<SupplierLifecycle>('Active')
  const [errorMessage, setErrorMessage] = useState<string | null>(null)

  const createMutation = useCreateSupplier()
  const updateMutation = useUpdateSupplier()
  const isEditing = Boolean(supplier)
  const isPending = createMutation.isPending || updateMutation.isPending

  useEffect(() => {
    if (supplier) {
      setCode(supplier.code)
      setNameAr(supplier.nameAr)
      setNameEn(supplier.nameEn ?? '')
      setPhone(supplier.phone ?? '')
      setAddress(supplier.address ?? '')
      setMaxPayableLimit(supplier.maxPayableLimit ?? '')
      setLifecycle(supplier.lifecycle)
    } else {
      setCode('')
      setNameAr('')
      setNameEn('')
      setPhone('')
      setAddress('')
      setMaxPayableLimit('')
      setLifecycle('Active')
    }
    setErrorMessage(null)
  }, [supplier, open])

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setErrorMessage(null)

    if (!code.trim()) {
      setErrorMessage('كود المورد مطلوب.')
      return
    }
    if (!nameAr.trim()) {
      setErrorMessage('اسم شركة التوزيع / المورد بالعربية مطلوب.')
      return
    }
    if (maxPayableLimit.trim() && !/^\d+(?:\.\d{1,2})?$/.test(maxPayableLimit.trim())) {
      setErrorMessage('حد المديونية لازم يكون رقم صحيح، أو سيبه فاضي لو مش عايز حد أقصى.')
      return
    }

    try {
      if (isEditing && supplier) {
        await updateMutation.mutateAsync({
          id: supplier.id,
          data: {
            code: code.trim(),
            nameAr: nameAr.trim(),
            nameEn: nameEn.trim() || null,
            phone: phone.trim() || null,
            address: address.trim() || null,
            maxPayableLimit: maxPayableLimit.trim() || null,
            lifecycle,
            concurrencyToken: supplier.concurrencyToken,
          },
        })
      } else {
        await createMutation.mutateAsync({
          code: code.trim(),
          nameAr: nameAr.trim(),
          nameEn: nameEn.trim() || null,
          phone: phone.trim() || null,
          address: address.trim() || null,
          maxPayableLimit: maxPayableLimit.trim() || null,
        })
      }
      onOpenChange(false)
    } catch (err) {
      if (err instanceof ApiError) {
        setErrorMessage(err.message)
      } else {
        setErrorMessage('حدث خطأ أثناء حفظ بيانات المورد.')
      }
    }
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-lg" dir="rtl">
        <DialogHeader>
          <DialogTitle>{isEditing ? 'تعديل بيانات شركة التوزيع' : 'إضافة شركة توزيع / مورد جديد'}</DialogTitle>
        </DialogHeader>

        <form onSubmit={handleSubmit} className="space-y-4 pt-2">
          {errorMessage && (
            <div className="rounded-lg border border-destructive/20 bg-destructive/10 p-3 text-xs font-semibold text-destructive">
              {errorMessage}
            </div>
          )}

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <FormField label="كود المورد" required>
              <Input
                value={code}
                onChange={(e) => setCode(e.target.value)}
                placeholder="مثال: SUP-001"
                disabled={isEditing}
                required
              />
            </FormField>

            <FormField label="اسم المورد / الشركة بالعربية" required>
              <Input
                value={nameAr}
                onChange={(e) => setNameAr(e.target.value)}
                placeholder="مثال: المتحدة للصيادلة"
                required
              />
            </FormField>
          </div>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <FormField label="الاسم بالإنجليزية (اختياري)">
              <Input
                value={nameEn}
                onChange={(e) => setNameEn(e.target.value)}
                placeholder="مثال: United Pharma"
                dir="ltr"
              />
            </FormField>

            <FormField label="رقم الهاتف">
              <Input
                value={phone}
                onChange={(e) => setPhone(e.target.value)}
                placeholder="مثال: 01012345678"
                dir="ltr"
              />
            </FormField>
          </div>

          <FormField label="أقصى مديونية للمورد (اختياري)" hint="سيبه فاضي لو مش عايز حد أقصى. لو الفاتورة هتعدي الحد، الحفظ هيقف وتقدر تعلّق الفاتورة وترفع الحد من هنا.">
            <Input value={maxPayableLimit} onChange={(e) => setMaxPayableLimit(e.target.value)} inputMode="decimal" dir="ltr" placeholder="مثال: 100000 — فاضي يعني بدون حد" />
          </FormField>

          <FormField label="العنوان ومقر التوزيع">
            <Input
              value={address}
              onChange={(e) => setAddress(e.target.value)}
              placeholder="مثال: مخازن المنطقة الصناعية - مدينة نصر"
            />
          </FormField>

          {isEditing && (
            <FormField label="حالة التعامل مع المورد">
              <select
                value={lifecycle}
                onChange={(e) => setLifecycle(e.target.value as SupplierLifecycle)}
                className="flex h-9 w-full rounded-md border border-input bg-transparent px-3 py-1 text-sm shadow-xs transition-colors focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring"
              >
                <option value="Active">نشط - معتمد للتوريد</option>
                <option value="Inactive">غير نشط</option>
                <option value="Blocked">محظور التعامل</option>
              </select>
            </FormField>
          )}

          <DialogFooter className="pt-2">
            <FormActions
              submitLabel={isEditing ? 'حفظ التعديلات' : 'إضافة المورد'}
              isSubmitting={isPending}
              onCancel={() => onOpenChange(false)}
            />
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
