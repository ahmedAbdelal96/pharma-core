import { useEffect, useMemo, useState } from 'react'
import { Button, Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, MoneyDisplay, Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { usePharmacyTime } from '@/modules/platform'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { ReportWorkspace, saveDownload } from '../components/ReportWorkspace'
import { useCashierShiftReport, useReportAccounts, useReportStores } from '../hooks/use-reports'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import type { CashierShiftReportItem } from '../types/reports.types'

const statusLabels: Record<CashierShiftReportItem['status'], string> = { Open: 'مفتوحة', Closed: 'مقفولة', NeedsReview: 'تحتاج مراجعة', Reviewed: 'تمت المراجعة' }
const count = (value: number) => new Intl.NumberFormat('ar-EG-u-nu-latn').format(value)
const dateOffset = (date: string, days: number) => { const value = new Date(`${date}T00:00:00Z`); value.setUTCDate(value.getUTCDate() + days); return value.toISOString().slice(0, 10) }

export function CashierShiftReportPage() {
  const time = usePharmacyTime()
  const today = time.data?.businessDate ?? ''
  const [filters, setFilters] = useState<ReportFilters>({ page: 1, pageSize: 25 })
  const [columnsShown, setColumnsShown] = useState(['date', 'account', 'cashier', 'status', 'opening', 'expected', 'counted', 'variance', 'reason'])
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [printRows, setPrintRows] = useState<CashierShiftReportItem[] | null>(null)
  const from = filters.from || (today ? dateOffset(today, -29) : '')
  const to = filters.to || today
  const request: ReportFilters = { ...filters, from: from || undefined, to: to || undefined, page: filters.page ?? 1, pageSize: filters.pageSize ?? 25, search: filters.search?.trim() || undefined }
  const report = useCashierShiftReport(request, Boolean(from && to))
  const stores = useReportStores()
  const accounts = useReportAccounts(Boolean(from && to))
  const update = (changes: Partial<ReportFilters>) => setFilters(current => ({ ...current, ...changes, page: 1 }))
  const labels = { date: 'التاريخ', account: 'الدرج', cashier: 'الكاشير', status: 'حالة الوردية', opening: 'عد الافتتاح', expected: 'المتوقع عند التقفيل', counted: 'العد الفعلي', variance: 'الفرق', reason: 'السبب والمراجعة' }
  const columns = useMemo<ColumnDef<CashierShiftReportItem>[]>(() => {
    const all: ColumnDef<CashierShiftReportItem>[] = [
      { id: 'date', header: labels.date, accessorKey: 'businessDate', width: '115px' },
      { id: 'account', header: labels.account, accessorKey: 'accountName', className: 'min-w-40' },
      { id: 'cashier', header: labels.cashier, accessorKey: 'cashierDisplayName', className: 'min-w-32' },
      { id: 'status', header: labels.status, cell: ({ row }) => statusLabels[row.status], width: '120px' },
      { id: 'opening', header: labels.opening, align: 'end', cell: ({ row }) => <MoneyDisplay value={row.openingCountText} currency="EGP" size="sm" /> },
      { id: 'expected', header: labels.expected, align: 'end', cell: ({ row }) => row.expectedClosingText ? <MoneyDisplay value={row.expectedClosingText} currency="EGP" size="sm" /> : '—' },
      { id: 'counted', header: labels.counted, align: 'end', cell: ({ row }) => row.countedClosingText ? <MoneyDisplay value={row.countedClosingText} currency="EGP" size="sm" /> : '—' },
      { id: 'variance', header: labels.variance, align: 'end', cell: ({ row }) => row.varianceText ? <MoneyDisplay value={row.varianceText} currency="EGP" size="sm" /> : '—' },
      { id: 'reason', header: labels.reason, cell: ({ row }) => <span className="max-w-52 text-xs">{row.closeReason || row.reviewNote || '—'}</span> },
    ]
    return all.filter(column => columnsShown.includes(column.id))
  }, [columnsShown])
  const exportFile = async (excel: boolean) => {
    setBusy(true); setError('')
    try { const file = excel ? await reportsApi.exportCashierShiftsXlsx(request) : await reportsApi.exportCashierShifts(request); saveDownload(file.blob, file.filename) }
    catch { setError('تعذر تجهيز التصدير. راجع الفترة والصلاحيات ثم حاول تاني.') }
    finally { setBusy(false) }
  }
  const print = async () => {
    setBusy(true); setError('')
    try {
      if ((report.data?.totalCount ?? 0) > 10_000) throw new Error('النتائج أكبر من حد الطباعة. ضيّق الفترة أو الفلاتر.')
      const rows: CashierShiftReportItem[] = []
      for (let page = 1; rows.length < (report.data?.totalCount ?? 0); page++) rows.push(...(await reportsApi.cashierShifts({ ...request, page, pageSize: 100 })).items)
      setPrintRows(rows); window.setTimeout(() => window.print(), 80)
    } catch (cause) { setError(cause instanceof Error ? cause.message : 'تعذر تجهيز التقرير للطباعة.') }
    finally { setBusy(false) }
  }
  useEffect(() => { const clear = () => setPrintRows(null); window.addEventListener('afterprint', clear); return () => window.removeEventListener('afterprint', clear) }, [])
  const result = report.data
  const printColumns: ColumnDef<CashierShiftReportItem>[] = [
    { id: 'date', header: 'التاريخ', accessorKey: 'businessDate' }, { id: 'account', header: 'الدرج', accessorKey: 'accountName' },
    { id: 'cashier', header: 'الكاشير', accessorKey: 'cashierDisplayName' }, { id: 'status', header: 'الحالة', cell: ({ row }) => statusLabels[row.status] },
    { id: 'opening', header: 'عد الافتتاح', accessorKey: 'openingCountText', align: 'end' }, { id: 'expected', header: 'المتوقع', accessorKey: 'expectedClosingText', align: 'end' },
    { id: 'counted', header: 'الفعلي', accessorKey: 'countedClosingText', align: 'end' }, { id: 'variance', header: 'الفرق', accessorKey: 'varianceText', align: 'end' },
  ]
  return <ReportWorkspace reportId="financial.cashier-shifts" title="ورديات الكاشير وفروق الدرج" purpose="راجع العد الفعلي مقابل المتوقع عند التقفيل. الفروق للمراجعة ولا تغيّر رصيد الدرج وحدها." filters={{ ...filters, from: from || undefined, to: to || undefined }} onFiltersChange={next => setFilters(current => ({ ...current, ...next, page: 1 }))} search={filters.search ?? ''} onSearchChange={search => update({ search })} showPeriod actions={<ReportOutputMenu onCsv={() => void exportFile(false)} onExcel={() => void exportFile(true)} onPrint={() => void print()} disabled={busy || !result} />} columnOptions={Object.entries(labels).map(([id, label]) => ({ id, label }))} visibleColumns={columnsShown} onVisibleColumnsChange={setColumnsShown}
    toolbarFilters={<div className="flex min-w-0 flex-wrap items-end gap-2">
      <Combobox id="shift-report-status" label="حالة الوردية" className="w-44" value={filters.status ?? null} onChange={status => update({ status: status ?? undefined })} options={[{ value: '', label: 'كل الحالات' }, { value: 'Open', label: 'مفتوحة' }, { value: 'Closed', label: 'مقفولة' }, { value: 'NeedsReview', label: 'تحتاج مراجعة' }, { value: 'Reviewed', label: 'تمت المراجعة' }]} placeholder="كل الحالات" />
      <Combobox id="shift-report-store" label="المخزن" className="w-52" value={filters.storeId ?? null} onChange={storeId => update({ storeId: storeId ?? undefined, accountId: undefined })} options={[{ value: '', label: 'كل المخازن' }, ...(stores.data ?? []).map(store => ({ value: store.id, label: store.nameAr }))]} placeholder="كل المخازن" searchPlaceholder="ابحث عن مخزن" />
      <Combobox id="shift-report-account" label="الدرج" className="w-52" value={filters.accountId ?? null} onChange={accountId => update({ accountId: accountId ?? undefined })} options={[{ value: '', label: 'كل الأدراج' }, ...(accounts.data ?? []).map(account => ({ value: account.accountId, label: account.name }))]} placeholder="كل الأدراج" searchPlaceholder="ابحث عن درج" />
      <Button type="button" variant={filters.discrepanciesOnly ? 'default' : 'outline'} onClick={() => update({ discrepanciesOnly: !filters.discrepanciesOnly })}>فروق الدرج بس</Button>
    </div>}
    printDocument={printRows && result ? <ReportPrintDocument title="ورديات الكاشير وفروق الدرج" period={<span dir="rtl">من <bdi dir="ltr">{from}</bdi> إلى <bdi dir="ltr">{to}</bdi></span>} filters={filters.discrepanciesOnly ? 'فروق الدرج فقط' : 'كل الورديات المطابقة للفلاتر'} generatedAt={new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'short', timeZone: time.data?.timeZoneId ?? 'Africa/Cairo' }).format(new Date())} note="العد والفروق سجل مراجعة؛ لا تغيّر الأرصدة المالية تلقائيًا." columns={printColumns} rows={printRows} totals={<span>{count(result.totalCount)} وردية · المتوقع {result.expectedClosingTotalText} · الفعلي {result.countedClosingTotalText} · عجز {result.shortageTotalText} · زيادة {result.surplusTotalText}</span>} /> : null}>
    {result && <section className="grid gap-2 sm:grid-cols-2 xl:grid-cols-5" aria-label="ملخص ورديات الكاشير">
      {[["الورديات", count(result.shiftCount)], ["تحتاج مراجعة", count(result.needsReviewCount)], ["إجمالي المتوقع", result.expectedClosingTotalText], ["إجمالي الفعلي", result.countedClosingTotalText], ["العجز / الزيادة", `${result.shortageTotalText} / ${result.surplusTotalText}`]].map(([label, value], index) => <Card key={label}><CardContent className="p-3"><p className="text-xs text-muted-foreground">{label}</p><p className="mt-1 text-lg font-bold tabular-nums" dir={index > 1 ? 'ltr' : 'rtl'}>{index === 2 || index === 3 ? <MoneyDisplay value={String(value)} currency="EGP" size="sm" /> : value}</p></CardContent></Card>)}
    </section>}
    {error && <p role="alert" className="text-sm font-semibold text-destructive">{error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل تقرير الورديات" message="راجع الفترة والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} /> : result?.items.length ? <>
      <div className="hidden sm:block"><DataTable columns={columns} data={result.items} /></div>
      <div className="grid gap-2 sm:hidden" aria-label="نتائج ورديات الكاشير">
        {result.items.map(row => <Card key={row.shiftId}><CardContent className="space-y-2 p-3 text-sm">
          <div className="flex justify-between gap-2"><span className="font-semibold">{row.cashierDisplayName}</span><span className="rounded-full bg-muted px-2 py-1 text-xs">{statusLabels[row.status]}</span></div>
          <p className="text-xs text-muted-foreground">{row.businessDate} · {row.accountName}</p>
          <div className="grid grid-cols-2 gap-2"><span>عد الافتتاح <bdi dir="ltr">{row.openingCountText}</bdi></span><span>المتوقع <bdi dir="ltr">{row.expectedClosingText ?? '—'}</bdi></span><span>الفعلي <bdi dir="ltr">{row.countedClosingText ?? '—'}</bdi></span><span>الفرق <bdi dir="ltr">{row.varianceText ?? '—'}</bdi></span></div>
          {(row.closeReason || row.reviewNote) && <p className="border-t pt-2 text-xs">{row.closeReason || row.reviewNote}</p>}
        </CardContent></Card>)}
      </div>
      <Pagination pageIndex={(filters.page ?? 1) - 1} pageSize={filters.pageSize ?? 25} totalCount={result.totalCount} onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
    </> : <EmptyState title={report.isLoading ? 'جاري تحميل الورديات…' : 'مفيش ورديات مطابقة للفترة'} description="العد عند التقفيل سجل مراجعة فقط؛ لا ينشئ حركة مالية." />}
  </ReportWorkspace>
}
