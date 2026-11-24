import { useState, useEffect } from 'react'
import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter } from '@/common/components/ui/dialog'
import { Input } from '@/common/components/ui/input'
import { FormField } from '@/common/components/forms/form-field'
import { FormActions } from '@/common/components/forms/form-actions'
import { useReturnPurchase, usePurchaseReceipts } from '../hooks/usePurchases'
import type { PurchaseDocument, PurchaseLine } from '../types/purchases.types'
import { ApiError } from '@/common/api/api-error'
import { RotateCcw, AlertTriangle } from 'lucide-react'

interface PurchaseReturnDialogProps {
  readonly open: boolean
  readonly onOpenChange: (open: boolean) => void
  readonly purchase: PurchaseDocument
  readonly targetLine?: PurchaseLine | null
}

export function PurchaseReturnDialog({
  open,
  onOpenChange,
  purchase,
  targetLine,
}: PurchaseReturnDialogProps) {
  const [returnQuantity, setReturnQuantity] = useState('')
  const [reason, setReason] = useState('')
  const [selectedReceiptLineId, setSelectedReceiptLineId] = useState('')
  const [errorMessage, setErrorMessage] = useState<string | null>(null)

  const returnMutation = useReturnPurchase()
  const { data: receiptsData } = usePurchaseReceipts(purchase.id, 1)

  // Find all posted receipt lines for this purchase (or target line)
  const availableReceiptLines =
    receiptsData?.items
      .filter((r) => r.status === 'Posted')
      .flatMap((r) =>
        r.lines.map((rl) => ({
          ...rl,
          receiptCreatedAt: r.createdAtUtc,
        }))
      )
      .filter((rl) => !targetLine || rl.purchaseLineId === targetLine.id) ?? []

  useEffect(() => {
    if (open) {
      setErrorMessage(null)
      setReturnQuantity('')
      setReason('')
      if (availableReceiptLines.length > 0) {
        setSelectedReceiptLineId(availableReceiptLines[0].id)
      }
    }
  }, [open, purchase, targetLine, receiptsData])

  const selectedReceiptLine = availableReceiptLines.find((l) => l.id === selectedReceiptLineId)
  const relatedPurchaseLine = purchase.lines.find(
    (l) => l.id === selectedReceiptLine?.purchaseLineId
  )
  const maxReturnable = relatedPurchaseLine?.returnableQuantityText ?? selectedReceiptLine?.quantityText ?? '0'

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setErrorMessage(null)

    if (!selectedReceiptLine || !relatedPurchaseLine) {
      setErrorMessage('يرجى اختيار سطر الاستلام الأصلي المراد إرجاعه.')
      return
    }

    const qtyNum = parseFloat(returnQuantity)
    if (isNaN(qtyNum) || qtyNum <= 0) {
      setErrorMessage('كمية المرتجع يجب أن تكون رقماً موجباً.')
      return
    }

    const maxNum = parseFloat(maxReturnable)
    if (qtyNum > maxNum) {
      setErrorMessage(`كمية المرتجع (${qtyNum}) تتجاوز الكمية المتاحة للإرجاع (${maxNum}).`)
      return
    }

    if (!reason.trim()) {
      setErrorMessage('سبب مرتجع المشتريات مطلوب للتدقيق.')
      return
    }

    try {
      await returnMutation.mutateAsync({
        id: purchase.id,
        data: {
          idempotencyKey: `return-${purchase.id}-${Date.now()}`,
          reason: reason.trim(),
          lines: [
            {
              originalPurchaseLineId: relatedPurchaseLine.id,
              originalReceiptLineId: selectedReceiptLine.id,
              stockIdentityId: selectedReceiptLine.stockIdentityId,
              unitDefinitionId: selectedReceiptLine.unitDefinitionId,
              quantityText: returnQuantity.trim(),
              originalInventoryMovementId: selectedReceiptLine.inventoryMovementId ?? undefined,
            },
          ],
        },
      })
      onOpenChange(false)
    } catch (err) {
      if (err instanceof ApiError) {
        setErrorMessage(err.message)
      } else {
        setErrorMessage('حدث خطأ أثناء تسجيل مرتجع المشتريات.')
      }
    }
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-md" dir="rtl">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <RotateCcw className="size-5 text-rose-600" />
            <span>تسجيل مرتجع مشتريات لشركة التوزيع</span>
          </DialogTitle>
        </DialogHeader>

        <form onSubmit={handleSubmit} className="space-y-4 pt-2">
          {errorMessage && (
            <div className="flex items-center gap-2 rounded-lg border border-destructive/20 bg-destructive/10 p-3 text-xs font-bold text-destructive">
              <AlertTriangle className="size-4 shrink-0" />
              <span>{errorMessage}</span>
            </div>
          )}

          {availableReceiptLines.length === 0 ? (
            <div className="p-4 text-center text-xs text-muted-foreground bg-muted/30 rounded-xl">
              لا توجد محاضر استلام مرحلة لهذا الصنف حتى الآن؛ لا يمكن إنشاء مرتجع لبضاعة لم يتم استلامها بعد.
            </div>
          ) : (
            <>
              <FormField label="سطر محضر الاستلام المعتمد *" required>
                <select
                  value={selectedReceiptLineId}
                  onChange={(e) => setSelectedReceiptLineId(e.target.value)}
                  className="flex h-9 w-full rounded-md border border-input bg-transparent px-2.5 py-1 text-xs font-semibold shadow-xs"
                  required
                >
                  {availableReceiptLines.map((rl) => (
                    <option key={rl.id} value={rl.id}>
                      كمية مستلمة: {rl.quantityText} ({new Date(rl.receiptCreatedAt).toLocaleDateString('ar-EG')})
                    </option>
                  ))}
                </select>
              </FormField>

              <div className="rounded-lg bg-rose-50/60 dark:bg-card border border-rose-200/50 p-2.5 text-xs flex justify-between items-center">
                <span className="text-muted-foreground">أقصى كمية مسموح بإرجاعها:</span>
                <span className="font-mono font-bold text-rose-700 dark:text-rose-400">{maxReturnable}</span>
              </div>

              <FormField label="الكمية المراد إرجاعها للمورد *" required>
                <Input
                  type="number"
                  step="any"
                  min="0.01"
                  max={parseFloat(maxReturnable) || undefined}
                  value={returnQuantity}
                  onChange={(e) => setReturnQuantity(e.target.value)}
                  placeholder="مثال: 1 أو 2"
                  className="h-9 font-bold font-mono text-center"
                  required
                />
              </FormField>

              <FormField label="سبب الإرجاع للمورد *" required>
                <Input
                  value={reason}
                  onChange={(e) => setReason(e.target.value)}
                  placeholder="مثال: تالف أثناء النقل / خطأ في التشغيلة / قرب انتهاء الصلاحية"
                  required
                />
              </FormField>

              <DialogFooter className="pt-2">
                <FormActions
                  submitLabel="تأكيد إرجاع البضاعة للمورد"
                  isSubmitting={returnMutation.isPending}
                  onCancel={() => onOpenChange(false)}
                />
              </DialogFooter>
            </>
          )}
        </form>
      </DialogContent>
    </Dialog>
  )
}
