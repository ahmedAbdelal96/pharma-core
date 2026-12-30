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
  Combobox,
} from '@/common/components'
import { useUpdateFinancialAccount } from '../hooks/use-cash-financial'
import type { FinancialAccount } from '../types/cash-financial.types'
import { useCurrentUser } from '@/modules/identity'

interface EditAccountDialogProps {
  readonly account?: FinancialAccount | null
  readonly onOpenChange: (open: boolean) => void
}

export function EditAccountDialog({ account, onOpenChange }: EditAccountDialogProps) {
  const [name, setName] = useState('')
  const [isActive, setIsActive] = useState(true)
  const [isDefault, setIsDefault] = useState(false)
  const [requireCashierShift, setRequireCashierShift] = useState(false)
  const [feeMode, setFeeMode] = useState<'None' | 'Fixed' | 'Percentage'>('None')
  const [feeValue, setFeeValue] = useState('0')
  const [feeMinimum, setFeeMinimum] = useState('')
  const [feeMaximum, setFeeMaximum] = useState('')
  const [feeBearer, setFeeBearer] = useState<'Pharmacy' | 'Customer'>('Pharmacy')
  const [allowCustomerFee, setAllowCustomerFee] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const update = useUpdateFinancialAccount()
  const canManageFees = useCurrentUser().data?.permissions.includes('cash.payment-fee.manage') ?? false

  useEffect(() => {
    if (account) {
      setName(account.name)
      setIsActive(account.isActive)
      setIsDefault(account.isDefault)
      setRequireCashierShift(account.requireCashierShift)
      setFeeMode(account.paymentFeeMode ?? 'None')
      setFeeValue(account.paymentFeeValueText ?? '0')
      setFeeMinimum(account.paymentFeeMinimumText ?? '')
      setFeeMaximum(account.paymentFeeMaximumText ?? '')
      setFeeBearer(account.paymentFeeBearer ?? 'Pharmacy')
      setAllowCustomerFee(account.allowCustomerFee ?? false)
      setError(null)
    }
  }, [account])

  if (!account) return null

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setError(null)

    if (!name.trim()) {
      setError('اسم الحساب مطلوب.')
      return
    }

    try {
      await update.mutateAsync({
        accountId: account.id,
        request: {
          name: name.trim(),
          isActive,
          isDefault,
          requireCashierShift,
            ...(canManageFees ? { paymentFeeMode: feeMode, paymentFeeValueText: feeMode === 'None' ? '0' : feeValue, paymentFeeMinimumText: feeMinimum.trim() || null, paymentFeeMaximumText: feeMaximum.trim() || null, paymentFeeBearer: feeBearer, allowCustomerFee: allowCustomerFee && feeBearer === 'Customer' } : {}),
          concurrencyToken: account.concurrencyToken,
        },
      })
      onOpenChange(false)
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر تحديث بيانات الحساب.')
    }
  }

  return (
    <Dialog open={Boolean(account)} onOpenChange={onOpenChange} size="md">
      <DialogHeader onClose={() => onOpenChange(false)}>
        <DialogTitle>تعديل بيانات الحساب المالي</DialogTitle>
        <DialogDescription>
          تعديل الاسم أو حالة التفعيل أو التعيين الافتراضي للحساب.
        </DialogDescription>
      </DialogHeader>
      <form onSubmit={handleSubmit}>
        <DialogContent className="space-y-4">
          {error && (
            <div className="rounded-lg border border-destructive/30 bg-destructive/10 p-3 text-xs font-bold text-destructive">
              {error}
            </div>
          )}

          <div className="space-y-1 text-xs font-bold text-slate-800 dark:text-slate-200">
            <label htmlFor="edit-account-name">اسم الحساب أو الدرج</label>
            <Input
              id="edit-account-name"
              value={name}
              onChange={(e) => setName(e.target.value)}
              autoFocus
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
              <span>الحساب نشط ويقبل العمليات</span>
            </label>

            <label className="flex items-center gap-2 text-xs font-bold text-slate-700 dark:text-slate-300 cursor-pointer">
              <input
                type="checkbox"
                checked={isDefault}
                onChange={(e) => setIsDefault(e.target.checked)}
                className="rounded border-slate-300 text-primary focus:ring-primary size-4"
              />
              <span>حساب افتراضي لنوع الدفع ده</span>
            </label>
            {account.type === 'CashDrawer' && <label className="flex items-center gap-2 text-xs font-bold text-slate-700 dark:text-slate-300 cursor-pointer">
              <input type="checkbox" checked={requireCashierShift} onChange={(e) => setRequireCashierShift(e.target.checked)} className="rounded border-slate-300 text-primary focus:ring-primary size-4" />
              <span>اشترط فتح وردية قبل استخدام الدرج</span>
            </label>}
            {canManageFees && account.type !== 'CashDrawer' && account.type !== 'Safe' && <section className="space-y-3 rounded-lg border p-3">
              <h3 className="text-sm font-bold">رسوم التحصيل</h3>
              <Combobox value={feeMode} onChange={(value) => setFeeMode((value as 'None' | 'Fixed' | 'Percentage') ?? 'None')} options={[{ value: 'None', label: 'بدون رسوم' }, { value: 'Fixed', label: 'مبلغ ثابت' }, { value: 'Percentage', label: 'نسبة مئوية' }]} clearable={false} />
              {feeMode !== 'None' && <>
                <Input aria-label="قيمة رسوم التحصيل" inputMode="decimal" value={feeValue} onChange={(event) => setFeeValue(event.target.value)} placeholder={feeMode === 'Percentage' ? 'النسبة %' : 'المبلغ بالجنيه'} />
                <div className="grid grid-cols-2 gap-2"><Input aria-label="أقل رسوم" inputMode="decimal" value={feeMinimum} onChange={(event) => setFeeMinimum(event.target.value)} placeholder="أقل رسوم (اختياري)" /><Input aria-label="أقصى رسوم" inputMode="decimal" value={feeMaximum} onChange={(event) => setFeeMaximum(event.target.value)} placeholder="أقصى رسوم (اختياري)" /></div>
                <Combobox value={feeBearer} onChange={(value) => setFeeBearer((value as 'Pharmacy' | 'Customer') ?? 'Pharmacy')} options={[{ value: 'Pharmacy', label: 'على الصيدلية' }, { value: 'Customer', label: 'على العميل' }]} clearable={false} />
                {feeBearer === 'Customer' && <label className="flex items-center gap-2 text-xs"><input type="checkbox" checked={allowCustomerFee} onChange={(event) => setAllowCustomerFee(event.target.checked)} />تفعيل الرسوم على العميل بعد موافقته في البيع</label>}
              </>}
            </section>}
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
