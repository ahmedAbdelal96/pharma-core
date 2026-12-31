import { useState } from 'react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, MoneyDisplay, Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { usePharmacyTime } from '@/modules/platform'
import { useReportAccounts, useReportStores, usePaymentFees } from '../hooks/use-reports'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { ReportWorkspace, saveDownload, useUrlReportFilters } from '../components/ReportWorkspace'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import type { SalesPaymentFeeItem } from '../types/reports.types'

const shiftDate = (date: string, days: number) => { const value = new Date(`${date}T00:00:00Z`); value.setUTCDate(value.getUTCDate() + days); return value.toISOString().slice(0, 10) }
const methodLabels: Record<string, string> = { Cash: 'نقدي', InstaPay: 'إنستا باي', Wallet: 'محفظة', Visa: 'بطاقة', Credit: 'آجل' }

export function PaymentFeesPage() {
  const pharmacyTime = usePharmacyTime()
  const today = pharmacyTime.data?.businessDate ?? ''
  const { filters, setFilters } = useUrlReportFilters()
  const [exporting, setExporting] = useState(false)
  const [error, setError] = useState('')
  const [printRows, setPrintRows] = useState<SalesPaymentFeeItem[] | null>(null)
  const from = filters.from || (today ? shiftDate(today, -29) : '')
  const to = filters.to || today
  const request = { ...filters, from: from || undefined, to: to || undefined, page: filters.page ?? 1, pageSize: filters.pageSize ?? 25, search: filters.search?.trim() || undefined }
  const report = usePaymentFees(request, Boolean(from && to))
  const stores = useReportStores()
  const accounts = useReportAccounts(Boolean(from && to))
  const update = (changes: Partial<ReportFilters>) => setFilters(current => ({ ...current, ...changes, page: 1 }))
  const columns: ColumnDef<SalesPaymentFeeItem>[] = [
    { id: 'businessDate', header: 'التاريخ والوقت', cell: ({ row }) => new Intl.DateTimeFormat('ar-EG', { dateStyle: 'short', timeStyle: 'short', timeZone: pharmacyTime.data?.timeZoneId ?? 'Africa/Cairo' }).format(new Date(row.postedAtUtc)), width: '150px' },
    { id: 'invoice', header: 'الفاتورة', cell: ({ row }) => <bdi dir="ltr">{row.invoiceNumber}</bdi>, width: '95px' },
    { id: 'account', header: 'الحساب', accessorKey: 'accountName', className: 'min-w-32' },
    { id: 'method', header: 'طريقة الدفع', cell: ({ row }) => methodLabels[row.method] ?? row.method, width: '110px' },
    { id: 'amount', header: 'الدفعة', align: 'end', cell: ({ row }) => <MoneyDisplay value={row.amountText} currency="EGP" />, width: '125px' },
    { id: 'fee', header: 'إجمالي الرسوم', align: 'end', cell: ({ row }) => <MoneyDisplay value={row.feeAmountText} currency="EGP" />, width: '135px' },
    { id: 'customerFee', header: 'على العميل', align: 'end', cell: ({ row }) => <MoneyDisplay value={row.customerFeeAmountText} currency="EGP" />, width: '125px' },
    { id: 'pharmacyFee', header: 'على الصيدلية', align: 'end', cell: ({ row }) => <MoneyDisplay value={row.pharmacyFeeAmountText} currency="EGP" />, width: '130px' },
    { id: 'reason', header: 'سبب التجاوز', accessorKey: 'feeOverrideReason', className: 'min-w-36 whitespace-normal' },
    { id: 'actor', header: 'المستخدم', accessorKey: 'actorDisplayName', width: '125px' },
  ]
  const exportFile = async (excel: boolean) => {
    setExporting(true); setError('')
    try { const file = excel ? await reportsApi.exportPaymentFeesXlsx(request) : await reportsApi.exportPaymentFees(request); saveDownload(file.blob, file.filename) }
    catch { setError('تعذر تجهيز التصدير. راجع الفترة والصلاحيات وحاول تاني.') }
    finally { setExporting(false) }
  }
  const print = async () => {
    setExporting(true); setError('')
    try {
      if ((report.data?.totalCount ?? 0) > 10_000) throw new Error('النتائج أكبر من حد الطباعة 10,000 تخصيص دفع. ضيّق الفترة أو البحث.')
      const rows: SalesPaymentFeeItem[] = []
      for (let page = 1; rows.length < (report.data?.totalCount ?? 0); page++) rows.push(...(await reportsApi.paymentFees({ ...request, page, pageSize: 100 })).items)
      setPrintRows(rows); window.setTimeout(() => window.print(), 80)
    } catch (cause) { setError(cause instanceof Error ? cause.message : 'تعذر تجهيز التقرير للطباعة.') }
    finally { setExporting(false) }
  }
  return <ReportWorkspace reportId="financial.payment-fees" title="رسوم الدفع على المبيعات" purpose="رسوم كل تخصيص دفع كما اتحفظت وقت البيع، مع فصل اللي اتدفع من العميل عن مصروف الصيدلية. مش بنعيد حساب الرسوم من الإعدادات الحالية." filters={{ ...filters, from: from || undefined, to: to || undefined }} onFiltersChange={next => setFilters(current => ({ ...current, ...next, page: 1 }))} search={filters.search ?? ''} onSearchChange={search => update({ search })} showPeriod actions={<ReportOutputMenu sensitive onCsv={() => void exportFile(false)} onExcel={() => void exportFile(true)} onPdf={() => void (async () => { try { const file = await reportsApi.exportPaymentFeesPdf(request); saveDownload(file.blob, file.filename) } catch { setError('تعذر تجهيز PDF. راجع الفترة والصلاحيات وحاول تاني.') } })()} onPrint={() => void print()} disabled={exporting || !report.data} />}>
    {report.data && <section className="grid gap-2 sm:grid-cols-3" aria-label="إجمالي رسوم الدفع">{[['إجمالي الرسوم', report.data.feeAmountText], ['رسوم دفعها العميل', report.data.customerFeeAmountText], ['مصروف رسوم على الصيدلية', report.data.pharmacyFeeAmountText]].map(([label, value]) => <Card key={label}><CardContent className="p-3"><p className="text-xs text-muted-foreground">{label}</p><p className="mt-1 text-lg font-bold" dir="ltr"><MoneyDisplay value={value} currency="EGP" /></p></CardContent></Card>)}</section>}
    <div className="flex flex-wrap items-end gap-2"><Combobox id="payment-fees-store" label="المخزن" className="w-52" value={filters.storeId ?? null} onChange={storeId => update({ storeId: storeId ?? undefined, accountId: undefined })} options={[{ value: '', label: 'كل المخازن' }, ...(stores.data ?? []).map(store => ({ value: store.id, label: store.nameAr }))]} placeholder="كل المخازن" searchPlaceholder="ابحث عن مخزن"/><Combobox id="payment-fees-account" label="الحساب" className="w-52" value={filters.accountId ?? null} onChange={accountId => update({ accountId: accountId ?? undefined })} options={[{ value: '', label: 'كل الحسابات' }, ...(accounts.data ?? []).map(account => ({ value: account.accountId, label: account.name }))]} placeholder="كل الحسابات" searchPlaceholder="ابحث عن حساب"/></div>
    {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل رسوم الدفع" message="راجع الفترة والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()}/> : report.data?.items.length ? <><DataTable columns={columns} data={report.data.items}/><Pagination pageIndex={(filters.page ?? 1) - 1} pageSize={filters.pageSize ?? 25} totalCount={report.data.totalCount} onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })}/></> : <EmptyState title={report.isLoading ? 'جاري تحميل رسوم الدفع…' : 'مفيش تخصيصات عليها رسوم للفترة'} description="الرسوم بتظهر بالقيم المحفوظة مع كل عملية بيع."/>}
    {printRows && report.data && <ReportPrintDocument title="رسوم الدفع على المبيعات" period={<span dir="rtl">من <bdi dir="ltr">{from}</bdi> إلى <bdi dir="ltr">{to}</bdi></span>} filters={`${filters.storeId ? 'مخزن محدد' : 'كل المخازن'} · ${filters.accountId ? 'حساب محدد' : 'كل الحسابات'}`} generatedAt={new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'short', timeZone: pharmacyTime.data?.timeZoneId ?? 'Africa/Cairo' }).format(new Date())} note="قيم الرسوم من لقطات تخصيص الدفع المحفوظة وقت البيع. لا تشمل تقديرًا من إعدادات الرسوم الحالية." columns={columns} rows={printRows} totals={<span>{report.data.totalCount} تخصيص · رسوم إجمالية {report.data.feeAmountText} ج.م · على العميل {report.data.customerFeeAmountText} ج.م · على الصيدلية {report.data.pharmacyFeeAmountText} ج.م</span>}/>}
  </ReportWorkspace>
}
