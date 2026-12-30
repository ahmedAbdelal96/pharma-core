import { useState } from 'react'
import { Badge, Button, Card, CardContent, CardHeader, CardTitle, FormField, Input } from '@/common/components'
import { compareExact } from '@/common/utils/exact-money'

export interface DiscountLimits {
  readonly maxSalesDiscountPercent: string | null
  readonly maxSalesDiscountAmount: string | null
}

interface Props {
  readonly initial: DiscountLimits
  readonly pending?: boolean
  readonly onSave: (limits: DiscountLimits) => void
}

const DECIMAL_PATTERN = /^\d+(?:\.\d{1,4})?$/

export function validateDiscountLimits(percent: string, amount: string): string | null {
  if (percent.trim() && !DECIMAL_PATTERN.test(percent.trim())) {
    return 'أقصى خصم بالنسبة لازم يكون رقم صح، أو سيب الخانة فاضية لو مش عايز حد بالنسبة.'
  }
  if (percent.trim() && compareExact(percent.trim(), '100') > 0) {
    return 'أقصى خصم بالنسبة ما ينفعش يعدي 100%.'
  }
  if (amount.trim() && !DECIMAL_PATTERN.test(amount.trim())) {
    return 'أقصى خصم بالجنيه لازم يكون رقم صح، أو سيب الخانة فاضية لو مش عايز حد بالمبلغ.'
  }
  return null
}

export function discountLimitsSummary(limits: DiscountLimits): string {
  const parts: string[] = []
  if (limits.maxSalesDiscountPercent) parts.push(`لحد ${limits.maxSalesDiscountPercent}%`)
  if (limits.maxSalesDiscountAmount) parts.push(`لحد ${limits.maxSalesDiscountAmount} ج.م`)
  return parts.length > 0 ? parts.join(' · ') : 'مفيش حد محدد'
}

/**
 * حدود خصم البيع في ملف المستخدم: حد بالنسبة وحد بالمبلغ،
 * وكل واحد اختياري وقابل للمسح لوحده.
 */
export function DiscountLimitsForm({ initial, pending = false, onSave }: Props) {
  const [percent, setPercent] = useState(initial.maxSalesDiscountPercent ?? '')
  const [amount, setAmount] = useState(initial.maxSalesDiscountAmount ?? '')
  const [error, setError] = useState<string | null>(null)

  const save = () => {
    const validation = validateDiscountLimits(percent, amount)
    if (validation) {
      setError(validation)
      return
    }
    setError(null)
    onSave({
      maxSalesDiscountPercent: percent.trim() || null,
      maxSalesDiscountAmount: amount.trim() || null,
    })
  }

  return (
    <Card className="border border-slate-200/80 bg-white shadow-xs">
      <CardHeader className="border-b border-slate-100 bg-slate-50/50 pb-3">
        <CardTitle className="flex flex-wrap items-center justify-between gap-2 text-base font-bold text-slate-900">
          حدود خصم البيع
          <Badge variant="secondary">{discountLimitsSummary(initial)}</Badge>
        </CardTitle>
      </CardHeader>
      <CardContent className="space-y-4 pt-5">
        <p className="text-xs leading-relaxed text-slate-600">
          حدد أقصى خصم يقدر المستخدم ده يعمله في فاتورة البيع. لو الخصم عدّى الحد، السيستم هيرفضه برسالة واضحة.
          سيب أي خانة فاضية لو مش عايز تحدد حد في النوع ده.
        </p>
        {error && (
          <p role="alert" className="rounded-lg border border-destructive/30 bg-destructive/10 p-3 text-xs font-bold text-destructive">
            {error}
          </p>
        )}
        <div className="grid gap-3 sm:grid-cols-2">
          <FormField label="أقصى خصم بالنسبة % (اختياري)" hint="مثال: 10 يعني ما يقدرش يخصم أكتر من 10%.">
            <div className="flex gap-2">
              <Input
                aria-label="أقصى خصم بالنسبة"
                value={percent}
                onChange={(event) => setPercent(event.target.value)}
                placeholder="مثال: 10"
                inputMode="decimal"
                dir="ltr"
              />
              {percent && (
                <Button type="button" variant="outline" onClick={() => setPercent('')}>
                  مسح
                </Button>
              )}
            </div>
          </FormField>
          <FormField label="أقصى خصم بالجنيه (اختياري)" hint="مثال: 50 يعني ما يقدرش يخصم أكتر من 50 جنيه في الفاتورة.">
            <div className="flex gap-2">
              <Input
                aria-label="أقصى خصم بالجنيه"
                value={amount}
                onChange={(event) => setAmount(event.target.value)}
                placeholder="مثال: 50"
                inputMode="decimal"
                dir="ltr"
              />
              {amount && (
                <Button type="button" variant="outline" onClick={() => setAmount('')}>
                  مسح
                </Button>
              )}
            </div>
          </FormField>
        </div>
        <Button type="button" disabled={pending} onClick={save} className="bg-emerald-600 hover:bg-emerald-700">
          {pending ? 'جاري الحفظ…' : 'حفظ حدود الخصم'}
        </Button>
      </CardContent>
    </Card>
  )
}
