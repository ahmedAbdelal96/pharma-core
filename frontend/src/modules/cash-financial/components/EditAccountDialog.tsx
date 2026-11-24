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
import { useUpdateFinancialAccount } from '../hooks/use-cash-financial'
import type { FinancialAccount } from '../types/cash-financial.types'

interface EditAccountDialogProps {
  readonly account?: FinancialAccount | null
  readonly onOpenChange: (open: boolean) => void
}

export function EditAccountDialog({ account, onOpenChange }: EditAccountDialogProps) {
  const [name, setName] = useState('')
  const [isActive, setIsActive] = useState(true)
  const [isDefault, setIsDefault] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const update = useUpdateFinancialAccount()

  useEffect(() => {
    if (account) {
      setName(account.name)
      setIsActive(account.isActive)
      setIsDefault(account.isDefault)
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
