import { formatFullDateTime } from '@/common/utils/date-formatter'
import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Badge, Button, Card, CardContent, Combobox, FormField, Input, PageHeader } from '@/common/components'
import { useCurrentUser } from '@/modules/identity'
import { cashFinancialApi } from '../services/cash-financial.api'

export function CashierShiftsPage() {
  const cache = useQueryClient()
  const user = useCurrentUser()
  const permissions = new Set(user.data?.permissions ?? [])
  const canOpen = permissions.has('cash.shift.open')
  const canClose = permissions.has('cash.shift.close')
  const canReview = permissions.has('cash.shift.review')
  const canHandover = canClose && canReview
  const [accountId, setAccountId] = useState('')
  const [openingCount, setOpeningCount] = useState('')
  const [closingCounts, setClosingCounts] = useState<Record<string, string>>({})
  const [reasons, setReasons] = useState<Record<string, string>>({})
  const [reviewNotes, setReviewNotes] = useState<Record<string, string>>({})
  const [message, setMessage] = useState('')
  const accounts = useQuery({ queryKey: ['cash-financial', 'shift-accounts'], queryFn: () => cashFinancialApi.accounts({ page: 1, pageSize: 100 }) })
  const shifts = useQuery({ queryKey: ['cash-financial', 'shifts'], queryFn: () => cashFinancialApi.shifts() })
  const invalidate = async () => { await cache.invalidateQueries({ queryKey: ['cash-financial', 'shifts'] }); await cache.invalidateQueries({ queryKey: ['cash-financial', 'accounts'] }) }
  const open = useMutation({ mutationFn: () => cashFinancialApi.openShift({ accountId, openingCountText: openingCount }), onSuccess: async () => { setOpeningCount(''); setMessage('اتفتحت الوردية على الرصيد المعدود.'); await invalidate() }, onError: (error) => setMessage(error instanceof Error ? error.message : 'تعذر فتح الوردية.') })
  const close = useMutation({ mutationFn: ({ id, countedClosingText, reason }: { id: string; countedClosingText: string; reason: string }) => cashFinancialApi.closeShift(id, { countedClosingText, reason }), onSuccess: async (shift) => { setMessage(shift.status === 'NeedsReview' ? `الوردية اتقفلت وبها فرق ${shift.varianceText} ج.م؛ راجع الفرق قبل التسوية.` : 'الوردية اتقفلت من غير فرق.'); await invalidate() }, onError: (error) => setMessage(error instanceof Error ? error.message : 'تعذر تقفيل الوردية.') })
  const handover = useMutation({ mutationFn: ({ id, newCashierUserId, countedClosingText, reason }: { id: string; newCashierUserId: string; countedClosingText: string; reason: string }) => cashFinancialApi.handoverShift(id, newCashierUserId, { countedClosingText, reason }), onSuccess: async () => { setMessage('اتسلمت الوردية واتفتحت للمستخدم المستلم بنفس العد الفعلي.'); await invalidate() }, onError: (error) => setMessage(error instanceof Error ? error.message : 'تعذر تسليم الوردية.') })
  const review = useMutation({ mutationFn: ({ id, note }: { id: string; note: string }) => cashFinancialApi.reviewShift(id, note), onSuccess: async () => { setMessage('اتسجلت مراجعة الفرق بدون تغيير رصيد الدرج.'); await invalidate() }, onError: (error) => setMessage(error instanceof Error ? error.message : 'تعذرت مراجعة الفرق.') })
  const drawerAccounts = (accounts.data?.items ?? []).filter((item) => item.type === 'CashDrawer' && item.isActive)

  return <div dir="rtl" className="space-y-4">
    <PageHeader title="ورديات الكاشير" subtitle="سجل بداية الوردية وقفلتها على العد الفعلي، مع مراجعة أي فرق من غير تعديل رصيد الدرج." />
    {message && <div role="status" className="rounded-lg border p-3 text-sm">{message}</div>}
    {canOpen && <Card><CardContent className="grid gap-3 p-4 md:grid-cols-[minmax(220px,1fr)_180px_auto] md:items-end">
      <FormField label="درج النقدية"><Combobox value={accountId} onChange={(value) => setAccountId(value ?? '')} options={drawerAccounts.map((item) => ({ value: item.id, label: item.name, description: item.requireCashierShift ? 'الوردية مطلوبة' : 'الوردية اختيارية' }))} /></FormField>
      <FormField label="النقدية المعدودة عند الفتح"><Input inputMode="decimal" value={openingCount} onChange={(event) => setOpeningCount(event.target.value)} /></FormField>
      <Button disabled={!accountId || !openingCount || open.isPending} onClick={() => open.mutate()}>فتح وردية</Button>
    </CardContent></Card>}
    <div className="grid gap-3">
      {(shifts.data ?? []).map((shift) => <Card key={shift.id}><CardContent className="grid gap-3 p-4">
        <div className="flex flex-wrap items-start justify-between gap-3">
          <div><div className="font-bold">{shift.accountName} <span className="font-normal text-muted-foreground">· {shift.cashierDisplayName}</span></div><div className="mt-1 text-xs text-muted-foreground">{shift.businessDate} · بدأت {formatFullDateTime(shift.openedAtUtc)}</div></div>
          <Badge variant={shift.status === 'Open' ? 'info' : shift.status === 'NeedsReview' ? 'destructive' : 'success'}>{shift.status === 'Open' ? 'مفتوحة' : shift.status === 'NeedsReview' ? 'تحتاج مراجعة فرق' : shift.status === 'Reviewed' ? 'اتراجعت' : 'مقفولة'}</Badge>
        </div>
        <div className="grid gap-2 text-sm sm:grid-cols-3"><div>بداية الوردية: <b dir="ltr">{shift.openingCountText} ج.م</b></div>{shift.expectedClosingText && <div>المتوقع حسب الحركات: <b dir="ltr">{shift.expectedClosingText} ج.م</b></div>}{shift.countedClosingText && <div>المعدود عند القفل: <b dir="ltr">{shift.countedClosingText} ج.م</b></div>}{shift.varianceText && <div className="font-bold">الفرق: <b dir="ltr">{shift.varianceText} ج.م</b></div>}</div>
        {shift.status === 'Open' && canClose && <div className="grid gap-2 sm:grid-cols-[160px_minmax(200px,1fr)_auto]"><Input aria-label="النقدية المعدودة عند التقفيل" placeholder="المعدود عند التقفيل" inputMode="decimal" value={closingCounts[shift.id] ?? ''} onChange={(event) => setClosingCounts((current) => ({ ...current, [shift.id]: event.target.value }))} /><Input aria-label="سبب أو ملاحظة التقفيل" placeholder="ملاحظة اختيارية" value={reasons[shift.id] ?? ''} onChange={(event) => setReasons((current) => ({ ...current, [shift.id]: event.target.value }))} /><Button disabled={!closingCounts[shift.id] || close.isPending} onClick={() => close.mutate({ id: shift.id, countedClosingText: closingCounts[shift.id]!, reason: reasons[shift.id] ?? '' })}>تقفيل الوردية</Button></div>}
        {shift.status === 'Open' && canHandover && <ShiftHandoverControls shift={shift} countedClosingText={closingCounts[shift.id] ?? ''} reason={reasons[shift.id] ?? ''} pending={handover.isPending} onHandover={(newCashierUserId) => handover.mutate({ id: shift.id, newCashierUserId, countedClosingText: closingCounts[shift.id]!, reason: reasons[shift.id] ?? '' })} />}
        {shift.status === 'NeedsReview' && canReview && <div className="grid gap-2 sm:grid-cols-[minmax(220px,1fr)_auto]"><Input aria-label="ملاحظة مراجعة الفرق" placeholder="اكتب نتيجة مراجعة الفرق" value={reviewNotes[shift.id] ?? ''} onChange={(event) => setReviewNotes((current) => ({ ...current, [shift.id]: event.target.value }))} /><Button disabled={!reviewNotes[shift.id]?.trim() || review.isPending} onClick={() => review.mutate({ id: shift.id, note: reviewNotes[shift.id]! })}>تسجيل المراجعة</Button></div>}
        {shift.closeReason && <p className="text-xs text-muted-foreground">ملاحظة التقفيل: {shift.closeReason}</p>}{shift.reviewNote && <p className="text-xs text-muted-foreground">مراجعة: {shift.reviewNote}</p>}
      </CardContent></Card>)}
      {shifts.isLoading && <Card><CardContent className="p-6 text-sm text-muted-foreground">جاري تحميل الورديات…</CardContent></Card>}
      {shifts.isError && <Card><CardContent className="p-6 text-sm text-destructive">تعذر تحميل سجل الورديات.</CardContent></Card>}
      {!shifts.isLoading && !shifts.isError && (shifts.data?.length ?? 0) === 0 && <Card><CardContent className="p-8 text-center text-sm text-muted-foreground">لسه مفيش ورديات مسجلة.</CardContent></Card>}
    </div>
  </div>
}

function ShiftHandoverControls({ shift, countedClosingText, reason, pending, onHandover }: { shift: { id: string; accountId: string; cashierUserId: string }; countedClosingText: string; reason: string; pending: boolean; onHandover: (userId: string) => void }) {
  const [userId, setUserId] = useState('')
  const cashiers = useQuery({ queryKey: ['cash-financial', 'shift-cashiers', shift.accountId], queryFn: () => cashFinancialApi.shiftCashiers(shift.accountId) })
  const options = (cashiers.data ?? []).filter((user) => user.userId !== shift.cashierUserId).map((user) => ({ value: user.userId, label: user.displayName }))
  return <div className="grid gap-2 sm:grid-cols-[minmax(220px,1fr)_auto]">
    <FormField label="تسليم الوردية لكاشير"><Combobox value={userId} onChange={(value) => setUserId(value ?? '')} options={options} placeholder={cashiers.isLoading ? 'جاري تحميل الكاشيرين…' : 'اختار الكاشير المستلم'} /></FormField>
    <Button className="self-end" variant="outline" disabled={!userId || !countedClosingText || pending || cashiers.isError} onClick={() => onHandover(userId)}>تسليم وفتح الوردية</Button>
    {cashiers.isError && <p role="alert" className="text-xs text-destructive sm:col-span-2">تعذر تحميل الكاشيرين المؤهلين للتسليم.</p>}
    {!cashiers.isLoading && !cashiers.isError && options.length === 0 && <p className="text-xs text-muted-foreground sm:col-span-2">مفيش كاشير تاني عنده صلاحية فتح وتقفيل الوردية على الدرج ده.</p>}
    {reason.trim() && <p className="text-xs text-muted-foreground sm:col-span-2">ملاحظة التقفيل هتتحفظ مع سجل الوردية.</p>}
  </div>
}
