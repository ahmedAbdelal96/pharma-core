import { useState } from 'react'
import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter } from '@/common/components/ui/dialog'
import { Input } from '@/common/components/ui/input'
import { FormField } from '@/common/components/forms/form-field'
import { FormActions } from '@/common/components/forms/form-actions'
import { useCancelPurchase } from '../hooks/usePurchases'
import type { PurchaseDocument } from '../types/purchases.types'
import { ApiError } from '@/common/api/api-error'
import { Ban } from 'lucide-react'

interface PurchaseCancelDialogProps {
  readonly open: boolean
  readonly onOpenChange: (open: boolean) => void
  readonly purchase: PurchaseDocument
}

export function PurchaseCancelDialog({ open, onOpenChange, purchase }: PurchaseCancelDialogProps) {
  const [reason, setReason] = useState('')
  const [errorMessage, setErrorMessage] = useState<string | null>(null)
  const cancelMutation = useCancelPurchase()

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setErrorMessage(null)

    if (!reason.trim()) {
      setErrorMessage('سبب الإلغاء إلزامي.')
      return
    }

    try {
      await cancelMutation.mutateAsync({
        id: purchase.id,
        data: {
          reason: reason.trim(),
          concurrencyToken: purchase.concurrencyToken,
        },
      })
      onOpenChange(false)
    } catch (err) {
      if (err instanceof ApiError) {
        setErrorMessage(err.message)
      } else {
        setErrorMessage('تعذر إلغاء فاتورة الشراء.')
      }
    }
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-md" dir="rtl">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2 text-destructive">
            <Ban className="size-5" />
            <span>إلغاء فاتورة الشراء (#{purchase.invoiceNumber})</span>
          </DialogTitle>
        </DialogHeader>

        <form onSubmit={handleSubmit} className="space-y-4 pt-2">
          {errorMessage && (
            <div className="rounded-lg border border-destructive/20 bg-destructive/10 p-3 text-xs font-bold text-destructive">
              {errorMessage}
            </div>
          )}

          <p className="text-xs text-muted-foreground leading-relaxed">
            هل أنت متأكد من رغبتك في إلغاء هذه الفاتورة؟ سيتم تعطيل الفاتورة ولن يمكن استلام أي بضائع عليها بعد الآن.
          </p>

          <FormField label="سبب إلغاء الفاتورة *" required>
            <Input
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              placeholder="مثال: إلغاء الطلبية من المورد / خطأ في الأسعار"
              required
            />
          </FormField>

          <DialogFooter className="pt-2">
            <FormActions
              submitLabel="تأكيد إلغاء الفاتورة"
              isSubmitting={cancelMutation.isPending}
              onCancel={() => onOpenChange(false)}
            />
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
