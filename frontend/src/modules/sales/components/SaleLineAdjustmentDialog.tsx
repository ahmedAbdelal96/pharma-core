import { useEffect, useState } from 'react'
import { Button, Combobox, Dialog, DialogCancelButton, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, Input } from '@/common/components'

interface SaleLineAdjustmentDialogProps {
  readonly open: boolean
  readonly lineName: string
  readonly discountKind: 'Fixed' | 'Percentage' | ''
  readonly discountValueText: string
  readonly discountReason: string
  readonly priceOverrideText: string
  readonly priceOverrideReason: string
  readonly canEditDiscount: boolean
  readonly canOverridePrice: boolean
  readonly onOpenChange: (open: boolean) => void
  readonly onSave: (values: { discountKind?: 'Fixed' | 'Percentage'; discountValueText?: string; discountReason?: string; priceOverrideText?: string; priceOverrideReason?: string }) => void
}

export function SaleLineAdjustmentDialog(props: SaleLineAdjustmentDialogProps) {
  const [discountKind, setDiscountKind] = useState(props.discountKind)
  const [discountValue, setDiscountValue] = useState(props.discountValueText)
  const [discountReason, setDiscountReason] = useState(props.discountReason)
  const [overridePrice, setOverridePrice] = useState(props.priceOverrideText)
  const [overrideReason, setOverrideReason] = useState(props.priceOverrideReason)

  useEffect(() => {
    setDiscountKind(props.discountKind)
    setDiscountValue(props.discountValueText)
    setDiscountReason(props.discountReason)
    setOverridePrice(props.priceOverrideText)
    setOverrideReason(props.priceOverrideReason)
  }, [props.discountKind, props.discountValueText, props.discountReason, props.priceOverrideText, props.priceOverrideReason, props.open])

  return <Dialog open={props.open} onOpenChange={props.onOpenChange} size="md">
    <DialogHeader onClose={() => props.onOpenChange(false)}><DialogTitle>خصم أو سعر خاص</DialogTitle><DialogDescription>{props.lineName}</DialogDescription></DialogHeader>
    <DialogContent className="space-y-4">
      {props.canOverridePrice && <section className="space-y-2 rounded-lg border p-3">
        <h3 className="text-sm font-bold">تغيير سعر البيع</h3>
        <Input aria-label="سعر البيع الخاص" inputMode="decimal" value={overridePrice} onChange={(event) => setOverridePrice(event.target.value)} placeholder="اتركه فارغًا لاستخدام السعر المعتمد" />
        {overridePrice.trim() && <Input aria-label="سبب تغيير السعر" value={overrideReason} onChange={(event) => setOverrideReason(event.target.value)} placeholder="سبب تغيير السعر" />}
      </section>}
      {props.canEditDiscount && <section className="space-y-2 rounded-lg border p-3">
        <h3 className="text-sm font-bold">خصم الصنف</h3>
        <Combobox value={discountKind || null} onChange={(value) => { setDiscountKind((value as 'Fixed' | 'Percentage') ?? ''); setDiscountValue(''); setDiscountReason('') }} options={[{ value: 'Fixed', label: 'خصم مبلغ ثابت' }, { value: 'Percentage', label: 'خصم بالنسبة المئوية' }]} placeholder="بدون خصم" clearable />
        {discountKind && <>
          <Input aria-label="قيمة خصم الصنف" inputMode="decimal" value={discountValue} onChange={(event) => setDiscountValue(event.target.value)} placeholder={discountKind === 'Percentage' ? 'النسبة %' : 'قيمة الخصم بالجنيه'} />
          <Input aria-label="سبب خصم الصنف" value={discountReason} onChange={(event) => setDiscountReason(event.target.value)} placeholder="سبب الخصم" />
        </>}
      </section>}
      {!props.canOverridePrice && !props.canEditDiscount && <p className="text-sm text-muted-foreground">مافيش صلاحية لتغيير السعر أو إضافة خصم للصنف.</p>}
    </DialogContent>
    <DialogFooter>
      <DialogCancelButton onClick={() => props.onOpenChange(false)}>إلغاء</DialogCancelButton>
      <Button onClick={() => props.onSave({ discountKind: discountKind || undefined, discountValueText: discountKind ? discountValue.trim() : undefined, discountReason: discountKind ? discountReason.trim() : undefined, priceOverrideText: overridePrice.trim() || undefined, priceOverrideReason: overridePrice.trim() ? overrideReason.trim() : undefined })}>حفظ التعديل</Button>
    </DialogFooter>
  </Dialog>
}
