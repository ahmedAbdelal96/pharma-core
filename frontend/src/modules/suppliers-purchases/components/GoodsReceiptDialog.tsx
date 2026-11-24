import { useState, useEffect } from 'react'
import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter } from '@/common/components/ui/dialog'
import { Input } from '@/common/components/ui/input'
import { Button } from '@/common/components/ui/button'
import { FormField } from '@/common/components/forms/form-field'
import { FormActions } from '@/common/components/forms/form-actions'
import { useReceivePurchase } from '../hooks/usePurchases'
import { useStockIdentities, useCreateStockIdentity } from '@/modules/inventory/hooks/use-inventory'
import type { PurchaseDocument, PurchaseLine } from '../types/purchases.types'
import { ApiError } from '@/common/api/api-error'
import { Package, Plus, AlertTriangle } from 'lucide-react'

interface GoodsReceiptDialogProps {
  readonly open: boolean
  readonly onOpenChange: (open: boolean) => void
  readonly purchase: PurchaseDocument
  readonly targetLine?: PurchaseLine | null
}

export function GoodsReceiptDialog({
  open,
  onOpenChange,
  purchase,
  targetLine,
}: GoodsReceiptDialogProps) {
  // Line receiving inputs: map of purchaseLineId -> { stockIdentityId, quantityText, unitDefinitionId }
  const [selectedStockIdentities, setSelectedStockIdentities] = useState<Record<string, string>>({})
  const [receiveQuantities, setReceiveQuantities] = useState<Record<string, string>>({})
  const [errorMessage, setErrorMessage] = useState<string | null>(null)

  // Creation of missing stock identity state
  const [creatingForLineId, setCreatingForLineId] = useState<string | null>(null)
  const [newExpiry, setNewExpiry] = useState('')
  const [newBatch, setNewBatch] = useState('')

  const receiveMutation = useReceivePurchase()
  const createStockPositionMutation = useCreateStockIdentity()
  const { data: stockIdentitiesData, refetch: refetchIdentities } = useStockIdentities({ page: 1, pageSize: 200 })

  const linesToReceive = targetLine ? [targetLine] : purchase.lines

  useEffect(() => {
    if (open) {
      setErrorMessage(null)
      const initialQty: Record<string, string> = {}
      const initialIdentity: Record<string, string> = {}

      linesToReceive.forEach((line) => {
        const outstanding = line.outstandingQuantityText ?? line.quantityText
        initialQty[line.id] = outstanding

        // Find existing matching stock identity in the destination store for this product and unit
        const matching = stockIdentitiesData?.items.find(
          (si) =>
            si.catalogProductId === line.catalogProductId &&
            si.storeLocationId === purchase.storeLocationId &&
            si.unitDefinitionId === line.unitDefinitionId &&
            si.provenance === 'MODERN'
        )
        if (matching) {
          initialIdentity[line.id] = matching.id
        }
      })

      setReceiveQuantities(initialQty)
      setSelectedStockIdentities(initialIdentity)
    }
  }, [open, purchase, targetLine, stockIdentitiesData])

  const handleCreateStockIdentityForLine = async (line: PurchaseLine) => {
    setErrorMessage(null)
    try {
      const created = await createStockPositionMutation.mutateAsync({
        catalogProductId: line.catalogProductId,
        storeLocationId: purchase.storeLocationId,
        unitDefinitionId: line.unitDefinitionId,
        batchIdentityStatus: newBatch.trim() ? 'Verified' : 'NotSupplied',
        batchReference: newBatch.trim() || undefined,
        expiryDate: newExpiry.trim() || undefined,
        provenance: 'MODERN',
      })
      await refetchIdentities()
      setSelectedStockIdentities((prev) => ({ ...prev, [line.id]: created.id }))
      setCreatingForLineId(null)
      setNewExpiry('')
      setNewBatch('')
    } catch (err) {
      if (err instanceof ApiError) {
        setErrorMessage(err.message)
      } else {
        setErrorMessage('تعذر إنشاء موضع المخزون في المخزن المستلم.')
      }
    }
  }

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setErrorMessage(null)

    const payloadLines = linesToReceive
      .filter((line) => {
        const qty = parseFloat(receiveQuantities[line.id] || '0')
        return qty > 0
      })
      .map((line) => {
        const identityId = selectedStockIdentities[line.id]
        if (!identityId) {
          throw new Error(`يرجى تحديد أو إنشاء موضع مخزون للصنف بالسطر ${line.lineNumber}.`)
        }
        return {
          purchaseLineId: line.id,
          stockIdentityId: identityId,
          unitDefinitionId: line.unitDefinitionId,
          quantityText: receiveQuantities[line.id].trim(),
        }
      })

    if (payloadLines.length === 0) {
      setErrorMessage('يجب إدخال كمية استلام موجبة لصنف واحد على الأقل.')
      return
    }

    try {
      await receiveMutation.mutateAsync({
        id: purchase.id,
        data: {
          idempotencyKey: `receipt-${purchase.id}-${Date.now()}`,
          lines: payloadLines,
        },
      })
      onOpenChange(false)
    } catch (err) {
      if (err instanceof ApiError) {
        setErrorMessage(err.message)
      } else if (err instanceof Error) {
        setErrorMessage(err.message)
      } else {
        setErrorMessage('حدث خطأ أثناء ترحيل محضر استلام البضاعة.')
      }
    }
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-3xl" dir="rtl">
        <DialogHeader>
          <DialogTitle className="flex items-center gap-2">
            <Package className="size-5 text-primary" />
            <span>استلام بضاعة وترحيل للمخزن (فاتورة #{purchase.invoiceNumber})</span>
          </DialogTitle>
        </DialogHeader>

        <form onSubmit={handleSubmit} className="space-y-4 pt-2">
          {errorMessage && (
            <div className="flex items-center gap-2 rounded-lg border border-destructive/20 bg-destructive/10 p-3 text-xs font-bold text-destructive">
              <AlertTriangle className="size-4 shrink-0" />
              <span>{errorMessage}</span>
            </div>
          )}

          <div className="rounded-lg border border-border bg-muted/40 p-3 text-xs text-muted-foreground flex justify-between items-center">
            <span>
              <strong>المخزن المستلم:</strong> سيتم ترحيل الكميات المستلمة فوراً للأرصدة الفعلية في هذا المخزن.
            </span>
            <span className="font-bold text-foreground font-mono">
              فاتورة: {purchase.invoiceNumber}
            </span>
          </div>

          <div className="space-y-3 max-h-[50vh] overflow-y-auto pe-1">
            {linesToReceive.map((line) => {
              const outstanding = line.outstandingQuantityText ?? line.quantityText
              const matchingIdentities = stockIdentitiesData?.items.filter(
                (si) =>
                  si.catalogProductId === line.catalogProductId &&
                  si.storeLocationId === purchase.storeLocationId &&
                  si.provenance === 'MODERN'
              ) ?? []

              const isCreatingForThis = creatingForLineId === line.id

              return (
                <div
                  key={line.id}
                  className="rounded-xl border border-border bg-white dark:bg-card p-3.5 space-y-3 shadow-2xs"
                >
                  <div className="flex items-center justify-between border-b border-border/60 pb-2">
                    <div className="flex items-center gap-2">
                      <span className="font-mono text-xs font-bold bg-muted px-2 py-0.5 rounded text-muted-foreground">
                        #{line.lineNumber}
                      </span>
                      <span className="text-xs font-black text-foreground">
                        صنف رقم: <span className="font-mono">{line.catalogProductId.slice(0, 8)}...</span>
                      </span>
                    </div>
                    <div className="text-xs">
                      <span className="text-muted-foreground">الكمية المطلوبة: </span>
                      <span className="font-mono font-bold text-foreground">{line.quantityText}</span>
                      <span className="text-muted-foreground ms-2">المتبقي للاستلام: </span>
                      <span className="font-mono font-bold text-primary">{outstanding}</span>
                    </div>
                  </div>

                  <div className="grid grid-cols-1 sm:grid-cols-2 gap-3 items-end">
                    <FormField label="موضع المخزون في المخزن المستلم" required>
                      <div className="flex gap-2">
                        <select
                          value={selectedStockIdentities[line.id] ?? ''}
                          onChange={(e) =>
                            setSelectedStockIdentities({
                              ...selectedStockIdentities,
                              [line.id]: e.target.value,
                            })
                          }
                          className="flex h-9 w-full rounded-md border border-input bg-transparent px-2.5 py-1 text-xs font-semibold shadow-xs"
                          required
                        >
                          <option value="">-- اختر موضع المخزون --</option>
                          {matchingIdentities.map((si) => (
                            <option key={si.id} value={si.id}>
                              {si.batchReference ? `تشغيلة: ${si.batchReference} ` : 'بدون تشغيلة '}
                              {si.expiryDate ? `(صلاحية: ${si.expiryDate})` : ''}
                            </option>
                          ))}
                        </select>

                        <Button
                          type="button"
                          variant="outline"
                          size="sm"
                          onClick={() => setCreatingForLineId(isCreatingForThis ? null : line.id)}
                          className="shrink-0 text-xs px-2.5 h-9"
                          title="إنشاء موضع مخزون جديد لهذه التشغيلة"
                        >
                          <Plus className="size-3.5" />
                          <span>جديد</span>
                        </Button>
                      </div>
                    </FormField>

                    <FormField label="الكمية المستلمة الآن في هذا المحضر" required>
                      <Input
                        type="number"
                        step="any"
                        min="0"
                        max={parseFloat(outstanding) || undefined}
                        value={receiveQuantities[line.id] ?? ''}
                        onChange={(e) =>
                          setReceiveQuantities({
                            ...receiveQuantities,
                            [line.id]: e.target.value,
                          })
                        }
                        className="h-9 font-bold font-mono text-center"
                        required
                      />
                    </FormField>
                  </div>

                  {/* Inline Stock Identity Creation Panel */}
                  {isCreatingForThis && (
                    <div className="rounded-lg border border-primary/20 bg-primary-muted/20 p-3 space-y-2.5 mt-2 animate-in fade-in duration-150">
                      <span className="text-[11px] font-extrabold text-primary block">
                        إنشاء موضع مخزون جديد فوري للصنف في هذا المخزن:
                      </span>
                      <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
                        <div>
                          <label className="text-[10px] font-bold text-muted-foreground block mb-1">
                            تاريخ الصلاحية
                          </label>
                          <Input
                            type="date"
                            value={newExpiry}
                            onChange={(e) => setNewExpiry(e.target.value)}
                            className="h-8 text-xs bg-white dark:bg-card"
                          />
                        </div>
                        <div>
                          <label className="text-[10px] font-bold text-muted-foreground block mb-1">
                            رقم التشغيلة (Batch No)
                          </label>
                          <Input
                            value={newBatch}
                            onChange={(e) => setNewBatch(e.target.value)}
                            placeholder="مثال: BN-2026-X"
                            className="h-8 text-xs bg-white dark:bg-card font-mono"
                            dir="ltr"
                          />
                        </div>
                      </div>
                      <div className="flex justify-end gap-2 pt-1">
                        <Button
                          type="button"
                          variant="ghost"
                          size="sm"
                          onClick={() => setCreatingForLineId(null)}
                          className="h-7 text-xs"
                        >
                          إلغاء
                        </Button>
                        <Button
                          type="button"
                          size="sm"
                          disabled={createStockPositionMutation.isPending}
                          onClick={() => handleCreateStockIdentityForLine(line)}
                          className="h-7 text-xs font-bold"
                        >
                          {createStockPositionMutation.isPending ? 'جاري الإنشاء...' : 'تثبيت موضع المخزون'}
                        </Button>
                      </div>
                    </div>
                  )}
                </div>
              )
            })}
          </div>

          <DialogFooter className="pt-2">
            <FormActions
              submitLabel="تأكيد وترحيل محضر الاستلام للمخزون"
              isSubmitting={receiveMutation.isPending}
              onCancel={() => onOpenChange(false)}
            />
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  )
}
