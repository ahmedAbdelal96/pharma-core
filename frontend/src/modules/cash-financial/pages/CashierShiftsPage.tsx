import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Badge, Button, Card, CardContent, Combobox, FormField, Input, MoneyDisplay, PageHeader } from '@/common/components'
import { formatFullDateTime } from '@/common/utils/date-formatter'
import { useCurrentUser } from '@/modules/identity'
import { cashFinancialApi } from '../services/cash-financial.api'
import { financialAccountOptionDescription, isNonNegativeMoneyText, previousShiftClosedWithoutCount, shiftClosedWithoutCount } from '../utils/financial-labels'

export function CashierShiftsPage() {
  const cache = useQueryClient()
  const user = useCurrentUser()
  const permissions = new Set(user.data?.permissions ?? [])
  const canOpen = permissions.has('cash.shift.open')
  const canClose = permissions.has('cash.shift.close')
  const [accountId, setAccountId] = useState('')
  const [openingCount, setOpeningCount] = useState('')
  const [closingCounts, setClosingCounts] = useState<Record<string, string>>({})
  const [notes, setNotes] = useState<Record<string, string>>({})
  const [message, setMessage] = useState('')
  const [isError, setIsError] = useState(false)

  const accounts = useQuery({ queryKey: ['cash-financial', 'shift-accounts'], queryFn: () => cashFinancialApi.accounts({ page: 1, pageSize: 100 }) })
  const shifts = useQuery({ queryKey: ['cash-financial', 'shifts'], queryFn: () => cashFinancialApi.shifts() })
  const invalidate = async () => {
    await cache.invalidateQueries({ queryKey: ['cash-financial', 'shifts'] })
    await cache.invalidateQueries({ queryKey: ['cash-financial', 'accounts'] })
  }

  const open = useMutation({
    mutationFn: () => cashFinancialApi.openShift({ accountId, openingCountText: openingCount.trim() }),
    onSuccess: async () => {
      setOpeningCount('')
      setIsError(false)
      setMessage('اتفتحت الوردية واتسجلت فلوس الدرج اللي لقيتها.')
      await invalidate()
    },
    onError: (error) => {
      setIsError(true)
      setMessage(error instanceof Error ? error.message : 'تعذر فتح الوردية.')
    },
  })

  const close = useMutation({
    mutationFn: ({ id, countedClosingText, reason }: { id: string; countedClosingText: string | null; reason: string }) =>
      cashFinancialApi.closeShift(id, { countedClosingText, reason: reason.trim() || undefined }),
    onSuccess: async (_shift, variables) => {
      setIsError(false)
      setMessage(
        variables.countedClosingText
          ? 'اتقفلت الوردية واتسجلت فلوس الدرج اللي سيبتها.'
          : 'اتقفلت الوردية من غير ما تكتب سيبت كام في الدرج. ده هيظهر للمالك، والشغل مكمل عادي.',
      )
      await invalidate()
    },
    onError: (error) => {
      setIsError(true)
      setMessage(error instanceof Error ? error.message : 'تعذر تقفيل الوردية.')
    },
  })

  const drawerAccounts = (accounts.data?.items ?? []).filter((item) => item.type === 'CashDrawer' && item.isActive)
  const previousWithoutCount = previousShiftClosedWithoutCount(shifts.data ?? [], accountId)
  const openingIsValid = isNonNegativeMoneyText(openingCount)

  return (
    <div dir="rtl" className="space-y-4">
      <PageHeader
        title="وردية درج الشغل"
        subtitle="عند الفتح اكتب فلوس الدرج اللي لقيتها، وعند التقفيل اكتب اللي هتسيبه. الأرقام دي للمراجعة بس ومش بتغير رصيد الدرج."
      />
      {message && (
        <div role={isError ? 'alert' : 'status'} className={`rounded-lg border p-3 text-sm font-bold ${isError ? 'border-destructive/30 bg-destructive/10 text-destructive' : 'border-success/30 bg-success/10 text-success'}`}>
          {message}
        </div>
      )}

      {canOpen && (
        <Card>
          <CardContent className="space-y-3 p-4">
            <div className="grid gap-3 md:grid-cols-[minmax(220px,1fr)_200px_auto] md:items-end">
              <FormField label="درج الشغل">
                <Combobox
                  value={accountId || null}
                  onChange={(value) => setAccountId(value ?? '')}
                  options={drawerAccounts.map((item) => ({ value: item.id, label: item.name, description: financialAccountOptionDescription(item) }))}
                  placeholder="اختار الدرج"
                />
              </FormField>
              <FormField label="فلوس الدرج اللي لقيتها بالجنيه">
                <Input inputMode="decimal" dir="ltr" placeholder="مثال: 1000" value={openingCount} onChange={(event) => setOpeningCount(event.target.value)} />
              </FormField>
              <Button disabled={!accountId || !openingIsValid || open.isPending} onClick={() => open.mutate()}>
                {open.isPending ? 'جاري الفتح…' : 'فتح الوردية'}
              </Button>
            </div>
            {previousWithoutCount && (
              <p role="status" className="rounded-lg border border-warning/40 bg-warning/10 p-3 text-sm font-bold">
                الوردية اللي فاتت على الدرج ده ({previousWithoutCount.cashierDisplayName}) اتقفلت من غير ما يتكتب ساب كام في الدرج.
                اكتب اللي لقيته وافتح عادي — الشغل مش هيقف.
              </p>
            )}
          </CardContent>
        </Card>
      )}

      <div className="grid gap-3">
        {(shifts.data ?? []).map((shift) => {
          const closingValue = closingCounts[shift.id] ?? ''
          const closingIsValid = closingValue.trim() === '' || isNonNegativeMoneyText(closingValue)
          return (
            <Card key={shift.id}>
              <CardContent className="grid gap-3 p-4">
                <div className="flex flex-wrap items-start justify-between gap-3">
                  <div>
                    <div className="font-bold">
                      {shift.accountName} <span className="font-normal text-muted-foreground">· {shift.cashierDisplayName}</span>
                    </div>
                    <div className="mt-1 text-xs text-muted-foreground">
                      {shift.businessDate} · بدأت {formatFullDateTime(shift.openedAtUtc)}
                      {shift.closedAtUtc ? ` · اتقفلت ${formatFullDateTime(shift.closedAtUtc)}` : ''}
                    </div>
                  </div>
                  <div className="flex flex-wrap gap-1.5">
                    <Badge variant={shift.status === 'Open' ? 'info' : 'success'}>{shift.status === 'Open' ? 'مفتوحة' : 'مقفولة'}</Badge>
                    {shiftClosedWithoutCount(shift) && <Badge variant="destructive">اتقفلت من غير عدّ</Badge>}
                  </div>
                </div>

                <div className="grid gap-2 text-sm sm:grid-cols-2">
                  <div>
                    لقي في الدرج عند الفتح: <MoneyDisplay value={shift.openingCountText} currency="EGP" size="sm" />
                  </div>
                  {shift.status !== 'Open' && (
                    <div>
                      {shift.countedClosingText ? (
                        <>ساب في الدرج عند التقفيل: <MoneyDisplay value={shift.countedClosingText} currency="EGP" size="sm" /></>
                      ) : (
                        <span className="font-bold text-destructive">ما كتبش ساب كام في الدرج عند التقفيل</span>
                      )}
                    </div>
                  )}
                </div>

                {shift.status === 'Open' && canClose && (
                  <div className="space-y-2">
                    <div className="grid gap-2 sm:grid-cols-[200px_minmax(200px,1fr)_auto] sm:items-end">
                      <FormField label="فلوس الدرج اللي هتسيبها (اختياري)">
                        <Input
                          aria-label="فلوس الدرج اللي هتسيبها"
                          placeholder="مثال: 1000"
                          inputMode="decimal"
                          dir="ltr"
                          value={closingValue}
                          onChange={(event) => setClosingCounts((current) => ({ ...current, [shift.id]: event.target.value }))}
                        />
                      </FormField>
                      <FormField label="ملاحظة (اختياري)">
                        <Input
                          aria-label="ملاحظة التقفيل"
                          placeholder="أي ملاحظة للمالك"
                          value={notes[shift.id] ?? ''}
                          onChange={(event) => setNotes((current) => ({ ...current, [shift.id]: event.target.value }))}
                        />
                      </FormField>
                      <Button
                        disabled={!closingIsValid || close.isPending}
                        onClick={() =>
                          close.mutate({
                            id: shift.id,
                            countedClosingText: closingValue.trim() ? closingValue.trim() : null,
                            reason: notes[shift.id] ?? '',
                          })
                        }
                      >
                        تقفيل الوردية
                      </Button>
                    </div>
                    <p className="text-xs text-muted-foreground">
                      لو مش هتكتب المبلغ، قفّل عادي وهيظهر للمالك إن التقفيل كان من غير عدّ. التقفيل مش هيتمنع.
                    </p>
                    {!closingIsValid && <p role="alert" className="text-xs font-bold text-destructive">اكتب مبلغ صح أو سيب الخانة فاضية وقفّل من غير عدّ.</p>}
                  </div>
                )}
                {shift.closeReason && <p className="text-xs text-muted-foreground">ملاحظة التقفيل: {shift.closeReason}</p>}
              </CardContent>
            </Card>
          )
        })}
        {shifts.isLoading && (
          <Card><CardContent className="p-6 text-sm text-muted-foreground">جاري تحميل الورديات…</CardContent></Card>
        )}
        {shifts.isError && (
          <Card>
            <CardContent className="flex items-center justify-between gap-3 p-6 text-sm text-destructive">
              تعذر تحميل سجل الورديات.
              <Button type="button" size="sm" variant="outline" onClick={() => void shifts.refetch()}>إعادة المحاولة</Button>
            </CardContent>
          </Card>
        )}
        {!shifts.isLoading && !shifts.isError && (shifts.data?.length ?? 0) === 0 && (
          <Card><CardContent className="p-8 text-center text-sm text-muted-foreground">لسه مفيش ورديات متسجلة.</CardContent></Card>
        )}
      </div>
    </div>
  )
}
