import { useEffect, useMemo, useState } from 'react'
import { CalendarDays, Printer, Wallet } from 'lucide-react'
import { useQuery } from '@tanstack/react-query'
import { Badge, Button, Card, CardContent, Combobox, Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, ErrorState, FormField, Input, PageHeader } from '@/common/components'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { cashFinancialApi } from '@/modules/cash-financial'
import { useMonthlySalaries, usePaySalary, usePrepareMonthlySalaries } from '../hooks/use-employees'
import type { MonthlySalaryEmployee } from '../types/employees.types'

const money = (value: string) => `${value} ج.م`
const statusText = { Paid: 'مدفوع', Partial: 'مدفوع جزئيًا', Unpaid: 'لم يُدفع' } as const

export function MonthlySalariesPage() {
  const currentUser = useCurrentUser()
  const pharmacyTime = usePharmacyTime()
  const today = pharmacyTime.data?.businessDate ?? ''
  const [year, setYear] = useState(0)
  const [month, setMonth] = useState(0)
  const [selected, setSelected] = useState<MonthlySalaryEmployee | null>(null)
  const [amountText, setAmountText] = useState('')
  const [accountId, setAccountId] = useState<string | null>(null)
  const [paymentDate, setPaymentDate] = useState(today)
  useEffect(() => {
    if (pharmacyTime.data?.businessDate) {
      const businessDate = pharmacyTime.data.businessDate
      setYear(Number(businessDate.slice(0, 4)))
      setMonth(Number(businessDate.slice(5, 7)))
      setPaymentDate(businessDate)
    }
  }, [pharmacyTime.data?.businessDate])
  const canManage = currentUser.data?.permissions.includes('employees.salary.manage') ?? false
  const canPay = currentUser.data?.permissions.includes('employees.salary.pay') ?? false
  const summary = useMonthlySalaries(year, month)
  const prepare = usePrepareMonthlySalaries()
  const pay = usePaySalary()
  const accounts = useQuery({ queryKey: ['cash-financial', 'salary-accounts'], queryFn: () => cashFinancialApi.accounts({ page: 1, pageSize: 100 }) , enabled: canPay })
  const accountOptions = useMemo(() => (accounts.data?.items ?? []).filter((account) => account.isActive).map((account) => ({ value: account.id, label: account.name })), [accounts.data])

  const startPayment = (employee: MonthlySalaryEmployee) => {
    setSelected(employee)
    setAmountText(employee.remainingAmountText)
    setPaymentDate(today)
    setAccountId(accountOptions.find((option) => option.value === accounts.data?.items.find((account) => account.isDefault)?.id)?.value ?? accountOptions[0]?.value ?? null)
    try {
      const pending = sessionStorage.getItem(`pharmacore.salary.payment:${employee.obligationId}`)
      if (pending) {
        const parsed = JSON.parse(pending) as { amountText?: string; accountId?: string; paymentDate?: string }
        if (parsed.amountText) setAmountText(parsed.amountText)
        if (parsed.accountId) setAccountId(parsed.accountId)
        if (parsed.paymentDate) setPaymentDate(parsed.paymentDate)
      }
    } catch {
      // Ignore invalid local retry state; payment authorization and amounts are checked by the API.
    }
  }
  const submitPayment = () => {
    if (!selected || !accountId || !amountText.trim()) return
    const requestData = { obligationId: selected.obligationId, accountId, amountText: amountText.trim(), paymentDate }
    const storageKey = `pharmacore.salary.payment:${selected.obligationId}`
    let idempotencyKey: string = crypto.randomUUID()
    try {
      const previous = sessionStorage.getItem(storageKey)
      if (previous) {
        const parsed = JSON.parse(previous) as typeof requestData & { idempotencyKey: string }
        if (parsed.obligationId === requestData.obligationId && parsed.accountId === requestData.accountId && parsed.amountText === requestData.amountText && parsed.paymentDate === requestData.paymentDate) idempotencyKey = parsed.idempotencyKey
      }
      sessionStorage.setItem(storageKey, JSON.stringify({ ...requestData, idempotencyKey }))
    } catch {
      // The server remains authoritative; this storage only keeps a retry key across an interrupted request.
    }
    pay.mutate({ ...requestData, idempotencyKey }, { onSuccess: () => { sessionStorage.removeItem(storageKey); setSelected(null) } })
  }

  return (
    <div className="salary-print-document space-y-5 print:space-y-3">
      <PageHeader title="مرتبات الشهر" subtitle="استحقاق كل شهر محفوظ لوحده، والمدفوعات الفعلية مسجلة على حساب الخزنة كمصروف رواتب." primaryAction={{ label: 'طباعة', icon: <Printer className="size-4" />, onClick: () => window.print() }} />
      <div className="grid gap-3 sm:grid-cols-[1fr_1fr_auto] sm:items-end print:hidden">
        <FormField label="الشهر"><Combobox value={String(month)} onChange={(value) => setMonth(Number(value))} options={Array.from({ length: 12 }, (_, index) => ({ value: String(index + 1), label: new Intl.DateTimeFormat('ar-EG', { month: 'long' }).format(new Date(2020, index, 1)) }))} placeholder="اختر الشهر" /></FormField>
        <FormField label="السنة"><Input type="number" min={2000} max={9999} value={year} onChange={(event) => setYear(Number(event.target.value))} dir="ltr" /></FormField>
        {canManage && <Button onClick={() => prepare.mutate({ year, month })} disabled={prepare.isPending || year < 2000 || month < 1} className="gap-2"><CalendarDays className="size-4" />{prepare.isPending ? 'جاري تجهيز المستحقات...' : 'تجهيز مستحقات الشهر'}</Button>}
      </div>
      {summary.isError ? <ErrorState onRetry={() => void summary.refetch()} /> : summary.isLoading ? <Card><CardContent className="py-10 text-center text-sm text-slate-500">جاري تحميل مستحقات الشهر...</CardContent></Card> : <>
        <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
          <SummaryCard label="إجمالي المتفق عليه" value={money(summary.data?.agreedTotalText ?? '0')} />
          <SummaryCard label="المدفوع فعليًا" value={money(summary.data?.paidTotalText ?? '0')} />
          <SummaryCard label="المتبقي" value={money(summary.data?.remainingTotalText ?? '0')} />
        </div>
        {(summary.data?.unknownSalaryEmployees ?? 0) > 0 && <p className="rounded-lg border border-amber-200 bg-amber-50 px-4 py-3 text-sm text-amber-900">يوجد {summary.data?.unknownSalaryEmployees} موظفًا نشطًا بدون راتب شهري مسجل. لم يتم إنشاء استحقاق لهم.</p>}
        {summary.data?.employees.length ? <div className="grid gap-3">{summary.data.employees.map((employee) => <Card key={employee.obligationId} className="print:break-inside-avoid"><CardContent className="space-y-3 p-4">
          <div className="flex flex-wrap items-start justify-between gap-3"><div><h2 className="font-bold text-slate-900">{employee.employeeName}</h2>{employee.employeeCode && <p className="text-xs text-slate-500" dir="ltr">{employee.employeeCode}</p>}</div><Badge variant={employee.status === 'Paid' ? 'success' : employee.status === 'Partial' ? 'warning' : 'secondary'}>{statusText[employee.status]}</Badge></div>
          <div className="grid grid-cols-2 gap-3 text-sm sm:grid-cols-3"><SalaryValue label="الراتب المتفق عليه" value={employee.agreedAmountText} /><SalaryValue label="اتدفع" value={employee.paidAmountText} /><SalaryValue label="الباقي" value={employee.remainingAmountText} /></div>
          {employee.payments.length > 0 && <div className="border-t border-slate-100 pt-2"><p className="mb-1 text-xs font-semibold text-slate-600">سجل الدفعات</p><div className="space-y-1">{employee.payments.map((payment) => <div key={payment.id} className="flex flex-wrap justify-between gap-2 text-xs text-slate-600"><span>{payment.paymentDate} · {money(payment.amountText)}</span><span>{payment.status === 'Reversed' ? 'اتعكس بالقيد المالي' : 'مصروف رواتب مرحّل'}</span></div>)}</div></div>}
          {canPay && employee.remainingAmountText !== '0' && <div className="flex justify-end print:hidden"><Button size="sm" className="gap-2" onClick={() => startPayment(employee)}><Wallet className="size-4" />صرف راتب</Button></div>}
        </CardContent></Card>)}</div> : <Card><CardContent className="py-10 text-center text-sm text-slate-500">مفيش استحقاقات للشهر ده. راجع الرواتب المسجلة وجهّز مستحقات الشهر.</CardContent></Card>}
      </>}
      <Dialog open={Boolean(selected)} onOpenChange={(open) => { if (!open) setSelected(null) }}>
        <DialogHeader><DialogTitle>صرف راتب {selected?.employeeName}</DialogTitle><DialogDescription>هيتسجل المبلغ كمصروف من تصنيف الرواتب ويتخصم من المستحق المتبقي.</DialogDescription></DialogHeader>
        <DialogContent><div className="space-y-4">
          <p className="text-sm text-slate-600">المتبقي: <strong>{money(selected?.remainingAmountText ?? '0')}</strong></p>
          <FormField label="مبلغ الدفعة" required><Input value={amountText} onChange={(event) => setAmountText(event.target.value)} inputMode="decimal" dir="ltr" /></FormField>
          <FormField label="حساب الصرف" required><Combobox value={accountId} onChange={setAccountId} options={accountOptions} placeholder="اختر الخزنة أو الحساب" /></FormField>
          <FormField label="تاريخ الدفع" required><Input type="date" value={paymentDate} onChange={(event) => setPaymentDate(event.target.value)} dir="ltr" /></FormField>
          {accounts.isError && <p role="alert" className="text-sm text-destructive">تعذر تحميل الحسابات المالية. راجع صلاحية عرض أرصدة الحسابات.</p>}
          {pay.isError && <p role="alert" className="text-sm text-destructive">تعذر تسجيل الدفعة. راجع الرصيد المتبقي والوردية المفتوحة على درج النقدية.</p>}
        </div></DialogContent>
        <DialogFooter><Button variant="outline" onClick={() => setSelected(null)}>إلغاء</Button><Button disabled={pay.isPending || !accountId || !amountText.trim() || !paymentDate} onClick={submitPayment}>{pay.isPending ? 'جاري التسجيل...' : 'تأكيد الصرف'}</Button></DialogFooter>
      </Dialog>
    </div>
  )
}

function SummaryCard({ label, value }: { label: string; value: string }) { return <Card><CardContent className="p-4"><p className="text-xs font-semibold text-slate-500">{label}</p><p className="mt-1 text-lg font-bold text-slate-900">{value}</p></CardContent></Card> }
function SalaryValue({ label, value }: { label: string; value: string }) { return <div><p className="text-xs text-slate-500">{label}</p><p className="font-semibold text-slate-900">{money(value)}</p></div> }
