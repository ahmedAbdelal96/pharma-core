import { useEffect, useState } from 'react'
import { ApiError } from '@/common/api/api-error'
import {
  Button,
  Dialog,
  DialogCancelButton,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  Input,
} from '@/common/components'
import { useUpdateCustomer } from '../hooks/use-customers'
import type { Customer } from '../types/customers.types'

interface CustomerEditDialogProps {
  readonly customer?: Customer | null
  readonly onOpenChange: (open: boolean) => void
}

export function CustomerEditDialog({ customer, onOpenChange }: CustomerEditDialogProps) {
  const [nameAr, setNameAr] = useState('')
  const [phone, setPhone] = useState('')
  const [isActive, setIsActive] = useState(true)
  const [creditEligible, setCreditEligible] = useState(false)
  const [creditLimitText, setCreditLimitText] = useState('')
  const [error, setError] = useState<string | null>(null)

  const update = useUpdateCustomer()

  useEffect(() => {
    if (customer) {
      setNameAr(customer.nameAr)
      setPhone(customer.phone ?? '')
      setIsActive(customer.isActive)
      setCreditEligible(customer.creditEligible)
      setCreditLimitText(customer.creditLimitText ?? '')
      setError(null)
    }
  }, [customer])

  if (!customer) return null

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setError(null)

    if (!nameAr.trim()) {
      setError('اسم العميل مطلوب.')
      return
    }

    try {
      await update.mutateAsync({
        id: customer.id,
        request: {
          nameAr: nameAr.trim(),
          phone: phone.trim() || null,
          isActive,
          creditEligible,
          creditLimitText: creditEligible && creditLimitText.trim() ? creditLimitText.trim() : null,
          concurrencyToken: customer.concurrencyToken,
        },
      })
      onOpenChange(false)
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر تحديث بيانات العميل.')
    }
  }

  return (
    <Dialog open={Boolean(customer)} onOpenChange={onOpenChange} size="md">
      <DialogHeader onClose={() => onOpenChange(false)}>
        <DialogTitle>تعديل بيانات العميل: {customer.nameAr}</DialogTitle>
        <DialogDescription>كود العميل: {customer.code} — تعديل الاسم ورقم الهاتف وصلاحية البيع الآجل.</DialogDescription>
      </DialogHeader>
      <form onSubmit={handleSubmit}>
        <DialogContent className="space-y-4">
          {error && (
            <div className="rounded-lg border border-destructive/30 bg-destructive/10 p-3 text-xs font-bold text-destructive">
              {error}
            </div>
          )}

          <div className="space-y-1 text-xs font-bold text-slate-800 dark:text-slate-200">
            <label htmlFor="customer-name-edit">اسم العميل (عربي)</label>
            <Input
              id="customer-name-edit"
              value={nameAr}
              onChange={(e) => setNameAr(e.target.value)}
              placeholder="اسم العميل الكامل"
              autoFocus
            />
          </div>

          <div className="space-y-1 text-xs font-bold text-slate-800 dark:text-slate-200">
            <label htmlFor="customer-phone-edit">رقم الهاتف (اختياري)</label>
            <Input
              id="customer-phone-edit"
              value={phone}
              onChange={(e) => setPhone(e.target.value)}
              placeholder="01XXXXXXXXX"
            />
          </div>

          <div className="space-y-3 pt-2">
            <label className="flex items-center gap-2 text-xs font-bold text-slate-700 dark:text-slate-300 cursor-pointer">
              <input
                type="checkbox"
                checked={isActive}
                onChange={(e) => setIsActive(e.target.checked)}
                className="rounded border-slate-300 text-primary focus:ring-primary size-4"
              />
              <span>العميل نشط ويسمح بالتعامل معه</span>
            </label>

            <label className="flex items-center gap-2 text-xs font-bold text-slate-700 dark:text-slate-300 cursor-pointer">
              <input
                type="checkbox"
                checked={creditEligible}
                onChange={(e) => setCreditEligible(e.target.checked)}
                className="rounded border-slate-300 text-primary focus:ring-primary size-4"
              />
              <span>السماح بالبيع الآجل للعميل (Credit Eligible)</span>
            </label>

            {creditEligible && (
              <div className="space-y-1 text-xs font-bold text-slate-800 dark:text-slate-200 ps-6">
                <label htmlFor="customer-credit-limit">الحد الائتماني (اختياري بالجنيه)</label>
                <Input
                  id="customer-credit-limit"
                  value={creditLimitText}
                  onChange={(e) => setCreditLimitText(e.target.value)}
                  placeholder="مثال: 5000"
                  inputMode="decimal"
                />
              </div>
            )}
          </div>
        </DialogContent>
        <DialogFooter className="gap-2">
          <DialogCancelButton onClick={() => onOpenChange(false)}>
            إلغاء
          </DialogCancelButton>
          <Button type="submit" disabled={update.isPending}>
            {update.isPending ? 'جاري الحفظ...' : 'حفظ التعديلات'}
          </Button>
        </DialogFooter>
      </form>
    </Dialog>
  )
}
