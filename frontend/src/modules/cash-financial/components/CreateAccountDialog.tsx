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

interface CreateAccountDialogProps {
  readonly open: boolean
  readonly storeLocationId: string
  readonly onOpenChange: (open: boolean) => void
}

const typeOptions = [
  { value: 'CashDrawer', label: 'درج نقدية (كاشير)' },
  { value: 'InstaPay', label: 'حساب إنستا باي (InstaPay)' },
  { value: 'Wallet', label: 'محفظة إلكترونية (Smart Wallet)' },
]

export function CreateAccountDialog({ open, storeLocationId, onOpenChange }: CreateAccountDialogProps) {
  const [type, setType] = useState<FinancialAccountType>('CashDrawer')
  const [name, setName] = useState('')
  const [reference, setReference] = useState('')
  const [isDefault, setIsDefault] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const create = useCreateFinancialAccount()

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
      })
      onOpenChange(false)
      setName('')
      setReference('')
      setIsDefault(false)
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'تعذر إنشاء الحساب المالي.')
    }
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange} size="md">
      <DialogHeader onClose={() => onOpenChange(false)}>
        <DialogTitle>إضافة حساب مالي / درج جديد</DialogTitle>
        <DialogDescription>
          تسجيل درج نقدية أو حساب دفع رقمي مرتبط بالفرع المعتمد.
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
              placeholder="مثال: درج كاشير 1 أو محفظة فودافون كاش"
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
                placeholder="مثال: 010****1234 أو user@instapay"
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
            <span>تعيين كحساب افتراضي لنوع الدفع ده في الفرع</span>
          </label>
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
