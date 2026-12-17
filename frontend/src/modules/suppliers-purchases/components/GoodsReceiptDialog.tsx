import { useState, useEffect } from 'react'
import { useFinancialAccounts } from '@/modules/cash-financial/public'
import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter } from '@/common/components/ui/dialog'
import { Input } from '@/common/components/ui/input'
import { Button } from '@/common/components/ui/button'
import { FormField } from '@/common/components/forms/form-field'
import { FormActions } from '@/common/components/forms/form-actions'
import { useReceivePurchase, useEligibleStockIdentities, useCreatePurchaseStockIdentity } from '../hooks/usePurchases'
import type { PurchaseDocument, PurchaseLine } from '../types/purchases.types'
import { ApiError } from '@/common/api/api-error'
import { Package, Plus, AlertTriangle } from 'lucide-react'
import {
  isValidPositiveQuantity,
  isValidNonNegativeQuantity,
  compareExactQuantities,
} from '../utils/purchases-arithmetic'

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
  // Stable session idempotency key initialized on dialog open, preserved across retries
  const [sessionKey, setSessionKey] = useState(() => `rcpt-session-${Date.now()}-${Math.random().toString(36).substring(2, 9)}`)

  // Line receiving inputs: map of purchaseLineId -> { stockIdentityId, quantityText }
  const [selectedStockIdentities, setSelectedStockIdentities] = useState<Record<string, string>>({})
  const [receiveQuantities, setReceiveQuantities] = useState<Record<string, string>>({})
  const [receiveBonusQuantities, setReceiveBonusQuantities] = useState<Record<string, string>>({})
  const [errorMessage, setErrorMessage] = useState<string | null>(null)

  // Creation of missing stock identity state
  const [creatingForLineId, setCreatingForLineId] = useState<string | null>(null)
  const [newExpiry, setNewExpiry] = useState('')
  const [newBatch, setNewBatch] = useState('')

  const receiveMutation = useReceivePurchase()
  const createPurchaseStockIdentityMutation = useCreatePurchaseStockIdentity()
  const { data: eligibleIdentitiesData, refetch: refetchIdentities } = useEligibleStockIdentities(purchase.id)
  const { data: drawerAccountsPage } = useFinancialAccounts({ storeLocationId: purchase.storeLocationId, page: 1, pageSize: 100 })
  const drawerAccounts = (drawerAccountsPage?.items ?? []).filter((item) => item.type === 'CashDrawer' && item.isActive)
  const [paymentAmountText, setPaymentAmountText] = useState('')
  const [cashDrawerAccountId, setCashDrawerAccountId] = useState('')

  const linesToReceive = targetLine ? [targetLine] : purchase.lines

  useEffect(() => {
    if (open) {
      setErrorMessage(null)
      setPaymentAmountText('')
      setCashDrawerAccountId('')
      // Reset session key for new dialog session
      setSessionKey(`rcpt-session-${Date.now()}-${Math.random().toString(36).substring(2, 9)}`)

      const initialQty: Record<string, string> = {}
      const initialBonusQty: Record<string, string> = {}
      const initialIdentity: Record<string, string> = {}

      linesToReceive.forEach((line) => {
        const outstanding = line.outstandingQuantityText ?? line.quantityText
        initialQty[line.id] = outstanding
        initialBonusQty[line.id] = '0'

        const rawList = Array.isArray(eligibleIdentitiesData)
          ? eligibleIdentitiesData
          : (eligibleIdentitiesData as { items?: typeof eligibleIdentitiesData })?.items ?? []

        // Find strictly matching stock position for this product, store, unit, and matching expiry/batch
        const candidates = rawList.filter(
          (si) =>
            si.catalogProductId === line.catalogProductId &&
            si.storeLocationId === purchase.storeLocationId &&
            si.unitDefinitionId === line.unitDefinitionId
        )

        // Exact match with line batch and expiry
        const exactMatch = candidates.find((si) => {
          const matchExpiry = line.expiryDate ? si.expiryDate === line.expiryDate : true
          const matchBatch = line.batchReference ? si.batchReference === line.batchReference : true
          return matchExpiry && matchBatch
        })

        if (exactMatch) {
          initialIdentity[line.id] = exactMatch.id
        } else if (candidates.length === 1 && !line.expiryDate && !line.batchReference) {
          initialIdentity[line.id] = candidates[0].id
        }
      })

      setReceiveQuantities(initialQty)
      setReceiveBonusQuantities(initialBonusQty)
      setSelectedStockIdentities(initialIdentity)
    }
  }, [open, purchase, targetLine, eligibleIdentitiesData])

  const handleCreateStockIdentityForLine = async (line: PurchaseLine) => {
    setErrorMessage(null)
    try {
      const created = await createPurchaseStockIdentityMutation.mutateAsync({
        purchaseId: purchase.id,
        data: {
          purchaseLineId: line.id,
          batchReference: newBatch.trim() || null,
          expiryDate: newExpiry.trim() || null,
        },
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

    const payloadLines: Array<{
      purchaseLineId: string
      stockIdentityId: string
      unitDefinitionId: string
      quantityText: string
      bonusQuantityText: string
    }> = []

    for (const line of linesToReceive) {
      const rawQty = receiveQuantities[line.id]?.trim() ?? ''
      if (!rawQty || rawQty === '0') continue

      if (!isValidPositiveQuantity(rawQty)) {
        setErrorMessage(`الكمية المدخلة بالسطر رقم ${line.lineNumber} غير صحيحة.`)
        return
      }

      const outstanding = line.outstandingQuantityText ?? line.quantityText
      const cmp = compareExactQuantities(rawQty, outstanding)
      if (cmp === 1) {
        setErrorMessage(
          `كمية الاستلام (${rawQty}) بالسطر ${line.lineNumber} تتجاوز الكمية المتبقية للاستلام (${outstanding}).`
        )
        return
      }

      const identityId = selectedStockIdentities[line.id]
      if (!identityId) {
        setErrorMessage(`يرجى تحديد أو إنشاء موضع مخزون للصنف بالسطر ${line.lineNumber}.`)
        return
      }

      const bonusQty = receiveBonusQuantities[line.id]?.trim() ?? ''
      if (!isValidNonNegativeQuantity(bonusQty)) {
        setErrorMessage(`كمية البونص بالسطر ${line.lineNumber} لازم تكون صفر أو رقم موجب.`)
        return
      }

      payloadLines.push({
        purchaseLineId: line.id,
        stockIdentityId: identityId,
        unitDefinitionId: line.unitDefinitionId,
        quantityText: rawQty,
        bonusQuantityText: bonusQty,
      })
    }

    if (payloadLines.length === 0) {
      setErrorMessage('يجب إدخال كمية استلام موجبة لصنف واحد على الأقل.')
      return
    }

    try {
      await receiveMutation.mutateAsync({
        id: purchase.id,
        data: {
          idempotencyKey: `${sessionKey}-${purchase.id}`,
          lines: payloadLines,
          ...(paymentAmountText.trim() ? { paymentAmountText: paymentAmountText.trim(), cashDrawerAccountId } : {}),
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

          <div className="grid gap-3 rounded-lg border border-border p-3 sm:grid-cols-2">
            <FormField label="دفعة نقدية للمورد الآن (اختياري)">
              <Input value={paymentAmountText} onChange={(event) => setPaymentAmountText(event.target.value)} inputMode="decimal" placeholder="0.00" dir="ltr" />
            </FormField>
            <FormField label="درج النقدية">
              <select value={cashDrawerAccountId} onChange={(event) => setCashDrawerAccountId(event.target.value)} disabled={!paymentAmountText.trim()} className="h-10 w-full rounded-md border border-input bg-card px-3 text-sm" required={Boolean(paymentAmountText.trim())}>
                <option value="">اختر درج النقدية</option>
                {drawerAccounts.map((account) => <option key={account.id} value={account.id}>{account.name}</option>)}
              </select>
            </FormField>
            <p className="sm:col-span-2 text-xs text-muted-foreground">الدفعة لا تتجاوز إجمالي الفاتورة، وتُرحّل مع الاستلام النهائي في حركة مالية واحدة. اتركها فارغة لو الفاتورة آجل أو ستُسدد لاحقًا.</p>
          </div>

          <div className="space-y-3 max-h-[50vh] overflow-y-auto pe-1">
            {linesToReceive.map((line) => {
              const outstanding = line.outstandingQuantityText ?? line.quantityText
              const rawList = Array.isArray(eligibleIdentitiesData)
                ? eligibleIdentitiesData
                : (eligibleIdentitiesData as { items?: typeof eligibleIdentitiesData })?.items ?? []
              const matchingIdentities = rawList.filter(
                (si) =>
                  si.catalogProductId === line.catalogProductId &&
                  si.storeLocationId === purchase.storeLocationId &&
                  si.unitDefinitionId === line.unitDefinitionId
              )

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
                        صنف #{line.lineNumber}
                      </span>
                    </div>
                    <div className="text-xs">
                      <span className="text-muted-foreground">الكمية المطلوبة: </span>
                      <span className="font-mono font-bold text-foreground" dir="ltr">{line.quantityText}</span>
                      <span className="text-muted-foreground ms-2">المتبقي للاستلام: </span>
                      <span className="font-mono font-bold text-primary" dir="ltr">{outstanding}</span>
                    </div>
                  </div>

                  <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-3 items-end">
                    <FormField label="موضع المخزون (التشغيلة والصلاحية في المخزن)" required>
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
                          <option value="">-- اختر موضع المخزون والتشغيلة --</option>
                          {matchingIdentities.map((si) => (
                            <option key={si.id} value={si.id}>
                              {si.batchReference ? `تشغيلة: ${si.batchReference} ` : 'بدون تشغيلة '}
                              {si.expiryDate ? `(صلاحية: ${si.expiryDate})` : ''}
                              {si.quantity ? ` [رصيد: ${si.quantity}]` : ''}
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
                        type="text"
                        value={receiveQuantities[line.id] ?? ''}
                        onChange={(e) =>
                          setReceiveQuantities({
                            ...receiveQuantities,
                            [line.id]: e.target.value,
                          })
                        }
                        className="h-9 font-bold font-mono text-center"
                        dir="ltr"
                        required
                      />
                    </FormField>

                    <FormField label="البونص المستلم فعليًا">
                      <Input
                        type="text"
                        inputMode="decimal"
                        value={receiveBonusQuantities[line.id] ?? '0'}
                        onChange={(e) => setReceiveBonusQuantities({ ...receiveBonusQuantities, [line.id]: e.target.value })}
                        className="h-9 font-bold font-mono text-center"
                        dir="ltr"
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
                          disabled={createPurchaseStockIdentityMutation.isPending}
                          onClick={() => handleCreateStockIdentityForLine(line)}
                          className="h-7 text-xs font-bold"
                        >
                          {createPurchaseStockIdentityMutation.isPending ? 'جاري الإنشاء...' : 'تثبيت موضع المخزون'}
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
