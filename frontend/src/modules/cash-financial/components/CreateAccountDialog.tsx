import { useState } from 'react'
import { ApiError } from '@/common/api/api-error'
import {
  Button,
  Combobox,
  Dialog,
  DialogCancelButton,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  Input,
} from '@/common/components'
import { useCreateFinancialAccount } from '../hooks/use-cash-financial'
import type { FinancialAccountType } from '../types/cash-financial.types'
import { useCurrentUser } from '@/modules/identity'

interface CreateAccountDialogProps {
  readonly open: boolean
  readonly storeLocationId: string
  readonly onOpenChange: (open: boolean) => void
}

const typeOptions = [
  { value: 'CashDrawer', label: 'درج الشغل' },
  { value: 'Safe', label: 'الخزنة' },
  { value: 'InstaPay', label: 'إنستاباي' },
  { value: 'VodafoneCash', label: 'فودافون كاش' },
  { value: 'Wallet', label: 'محفظة ذكية' },
  { value: 'BankAccount', label: 'حساب بنكي' },
  { value: 'CardSettlement', label: 'تسوية بطاقات' },
  { value: 'Other', label: 'حساب آخر' },
]

export function CreateAccountDialog({ open, storeLocationId, onOpenChange }: CreateAccountDialogProps) {
  const [type, setType] = useState<FinancialAccountType>('CashDrawer')
  const [name, setName] = useState('')
  const [reference, setReference] = useState('')
  const [isDefault, setIsDefault] = useState(false)
  const [requireCashierShift, setRequireCashierShift] = useState(false)
  const [feeMode, setFeeMode] = useState<'None' | 'Fixed' | 'Percentage'>('None')
  const [feeValue, setFeeValue] = useState('0')
  const [feeMinimum, setFeeMinimum] = useState('')
  const [feeMaximum, setFeeMaximum] = useState('')
  const [feeBearer, setFeeBearer] = useState<'Pharmacy' | 'Customer'>('Pharmacy')
  const [allowCustomerFee, setAllowCustomerFee] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const create = useCreateFinancialAccount()
  const canManageFees = useCurrentUser().data?.permissions.includes('cash.payment-fee.manage') ?? false

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setError(null)

    if (!name.trim()) {
      setError('اسم الحساب مطلوب.')
      return
    }

    try {
      await create.mutateAsync({
        storeLocationId,
        type,
        name: name.trim(),
        externalReferenceMasked: reference.trim() || null,
        isDefault,
        requireCashierShift: type === 'CashDrawer' && requireCashierShift,
        ...(canManageFees ? { paymentFeeMode: feeMode, paymentFeeValueText: feeMode === 'None' ? '0' : feeValue, paymentFeeMinimumText: feeMinimum.trim() || null, paymentFeeMaximumText: feeMaximum.trim() || null, paymentFeeBearer: feeBearer, allowCustomerFee: allowCustomerFee && feeBearer === 'Customer' } : {}),
      })
      onOpenChange(false)
      setName('')
      setReference('')
      setIsDefault(false)
      setRequireCashierShift(false)
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر إنشاء الحساب المالي.')
    }
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange} size="md">
      <DialogHeader onClose={() => onOpenChange(false)}>
        <DialogTitle>إضافة درج أو خزنة أو حساب</DialogTitle>
        <DialogDescription>
          اختار النوع واكتب اسم واضح، زي درج الشغل أو الخزنة أو رقم فودافون كاش.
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
            <label htmlFor="account-type">نوع الحساب</label>
            <Combobox
              value={type}
              onChange={(val) => setType((val as FinancialAccountType) ?? 'CashDrawer')}
              options={typeOptions}
              clearable={false}
            />
          </div>

          <div className="space-y-1 text-xs font-bold text-slate-800 dark:text-slate-200">
            <label htmlFor="account-name">اسم الحساب أو الدرج</label>
            <Input
              id="account-name"
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder="مثال: درج الشغل، الخزنة، فودافون كاش الصيدلية"
              autoFocus
            />
          </div>

          {type !== 'CashDrawer' && (
            <div className="space-y-1 text-xs font-bold text-slate-800 dark:text-slate-200">
              <label htmlFor="account-ref">الرقم أو المرجع المقنع (اختياري)</label>
              <Input
                id="account-ref"
                value={reference}
                onChange={(e) => setReference(e.target.value)}
              placeholder="مرجع مقنع فقط، بدون رقم حساب كامل"
              />
            </div>
          )}

          <label className="flex items-center gap-2 text-xs font-bold text-slate-700 dark:text-slate-300 cursor-pointer pt-2">
            <input
              type="checkbox"
              checked={isDefault}
              onChange={(e) => setIsDefault(e.target.checked)}
              className="rounded border-slate-300 text-primary focus:ring-primary size-4"
            />
            <span>ده الحساب الافتراضي للنوع ده في الفرع</span>
          </label>
          {type === 'CashDrawer' && <label className="flex items-center gap-2 text-xs font-bold text-slate-700 dark:text-slate-300 cursor-pointer">
            <input type="checkbox" checked={requireCashierShift} onChange={(e) => setRequireCashierShift(e.target.checked)} className="rounded border-slate-300 text-primary focus:ring-primary size-4" />
            <span>اشترط فتح وردية قبل استخدام الدرج</span>
          </label>}
          {canManageFees && type !== 'CashDrawer' && type !== 'Safe' && <section className="space-y-3 rounded-lg border p-3">
            <h3 className="text-sm font-bold">رسوم التحصيل</h3>
            <Combobox value={feeMode} onChange={(value) => setFeeMode((value as 'None' | 'Fixed' | 'Percentage') ?? 'None')} options={[{ value: 'None', label: 'بدون رسوم' }, { value: 'Fixed', label: 'مبلغ ثابت' }, { value: 'Percentage', label: 'نسبة مئوية' }]} clearable={false} />
            {feeMode !== 'None' && <>
              <Input aria-label="قيمة رسوم التحصيل" inputMode="decimal" value={feeValue} onChange={(event) => setFeeValue(event.target.value)} placeholder={feeMode === 'Percentage' ? 'النسبة %' : 'المبلغ بالجنيه'} />
              <div className="grid grid-cols-2 gap-2"><Input aria-label="أقل رسوم" inputMode="decimal" value={feeMinimum} onChange={(event) => setFeeMinimum(event.target.value)} placeholder="أقل رسوم (اختياري)" /><Input aria-label="أقصى رسوم" inputMode="decimal" value={feeMaximum} onChange={(event) => setFeeMaximum(event.target.value)} placeholder="أقصى رسوم (اختياري)" /></div>
              <Combobox value={feeBearer} onChange={(value) => setFeeBearer((value as 'Pharmacy' | 'Customer') ?? 'Pharmacy')} options={[{ value: 'Pharmacy', label: 'على الصيدلية' }, { value: 'Customer', label: 'على العميل' }]} clearable={false} />
              {feeBearer === 'Customer' && <label className="flex items-center gap-2 text-xs"><input type="checkbox" checked={allowCustomerFee} onChange={(event) => setAllowCustomerFee(event.target.checked)} />تفعيل الرسوم على العميل بعد موافقته في البيع</label>}
            </>}
          </section>}
        </DialogContent>
        <DialogFooter className="gap-2">
          <DialogCancelButton onClick={() => onOpenChange(false)}>
            إلغاء
          </DialogCancelButton>
          <Button type="submit" disabled={create.isPending}>
            {create.isPending ? 'جاري الحفظ...' : 'حفظ الحساب'}
          </Button>
        </DialogFooter>
      </form>
    </Dialog>
  )
}
