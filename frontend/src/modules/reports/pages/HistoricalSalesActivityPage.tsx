import { useEffect, useState } from 'react'
import { ArrowUpRight, FileClock } from 'lucide-react'
import { Link } from 'react-router-dom'
import { Button, Card, CardContent, DataTable, EmptyState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useHistoricalSales, useHistoricalSalesCoverage } from '../hooks/use-reports'
import type { HistoricalSalesRow } from '../types/reports.types'
import { ExportButton, ReportWorkspace, saveDownload, useReportSearch } from '../components/ReportWorkspace'

const number = (value: number) => new Intl.NumberFormat('ar-EG-u-nu-latn').format(value)
const shift = (date: string, delta: number) => { const value = new Date(`${date}T00:00:00Z`); value.setUTCDate(value.getUTCDate() + delta); return value.toISOString().slice(0, 10) }
const localDate = (value?: string | null) => value ? new Intl.DateTimeFormat('ar-EG', { dateStyle: 'short', timeStyle: 'short', timeZone: 'Africa/Cairo' }).format(new Date(value)) : 'غير مسجل'
function sourceType(table: string) { return table === 'Sales_header' ? 'فاتورة بيع قديمة' : table === 'Back_sales_header' ? 'مرتجع بيع قديم' : 'مستند مصدر' }
function attribution(value: string) { if (value === 'WalkInCashSale') return 'بيع نقدي مباشر'; if (value === 'AnonymousSalesReturn') return 'مرتجع بدون عميل مسجل'; if (value === 'RegisteredCustomer') return 'عميل مربوط'; return 'نسبة العميل غير محسومة'; }

export function HistoricalSalesActivityPage() {
  const [filters, setFilters] = useState<ReportFilters & { insertedFrom?: string; insertedTo?: string }>({ page: 1, pageSize: 25, sortBy: 'insertedAt', sortDirection: 'desc' })
  const [exportError, setExportError] = useState('')
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const pharmacyTime = usePharmacyTime()
  const coverage = useHistoricalSalesCoverage()
  useEffect(() => {
    if (filters.insertedFrom || filters.insertedTo) return
    if (coverage.isLoading) return
    const latest = coverage.data?.lastInsertedDate ?? pharmacyTime.data?.businessDate
    if (!latest) return
    const first = coverage.data?.firstInsertedDate
    const from = first && first > shift(latest, -29) ? first : shift(latest, -29)
    setFilters(current => current.insertedFrom || current.insertedTo ? current : { ...current, insertedFrom: from, insertedTo: latest })
  }, [coverage.data?.firstInsertedDate, coverage.data?.lastInsertedDate, coverage.isLoading, pharmacyTime.data?.businessDate, filters.insertedFrom, filters.insertedTo])
  const [search, setSearch] = useState('')
  const deferredSearch = useReportSearch(search)
  const periodReady = Boolean(filters.insertedFrom && filters.insertedTo)
  const report = useHistoricalSales({ ...filters, search: deferredSearch }, periodReady)
  const data = report.data
  const columns: ColumnDef<HistoricalSalesRow>[] = [
    { id: 'type', header: 'المستند', width: '155px', cell: ({ row }) => <span className="font-medium">{sourceType(row.sourceTable)}</span> },
    { id: 'source', header: 'مرجع المصدر', accessorKey: 'sourceRecordId', sortable: true, width: '155px', cell: ({ row }) => <BidiText className="font-mono">{row.sourceDocumentNumber || row.sourceRecordId}</BidiText> },
    { id: 'insertedAt', header: 'وقت إدخال المصدر', sortable: true, width: '190px', cell: ({ row }) => <span title="هذا وقت الإدخال في النظام القديم وليس تاريخ البيع">{localDate(row.sourceInsertedAt)}</span> },
    { id: 'customer', header: 'العميل', width: '190px', cell: ({ row }) => row.customerNameAr ?? attribution(row.customerAttribution) },
    { id: 'store', header: 'المخزن', cell: ({ row }) => row.storeNameAr ?? 'غير مربوط' },
    { id: 'cashier', header: 'الكاشير بالمصدر', width: '160px', cell: ({ row }) => <span className="text-xs"><BidiText>{row.cashierSourceId ?? 'غير مسجل'}</BidiText><span className="ms-1 text-muted-foreground">{row.cashierEmployeeLinked ? 'مرتبط بموظف' : 'غير مربوط'}</span></span> },
    { id: 'insertActor', header: 'مدخل السجل', width: '150px', cell: ({ row }) => <span className="text-xs"><BidiText>{row.insertActorSourceId ?? 'غير مسجل'}</BidiText><span className="ms-1 text-muted-foreground">{row.insertActorEmployeeLinked ? 'مرتبط بموظف' : 'غير مربوط'}</span></span> },
    { id: 'lines', header: 'سطور المستند', align: 'end', width: '115px', cell: ({ row }) => number(row.lineCount) },
    { id: 'mapped', header: 'سطور مرتبطة بأصناف', align: 'end', width: '160px', cell: ({ row }) => `${number(row.mappedProductLineCount)} / ${number(row.lineCount)}` },
    { id: 'open', header: 'التفاصيل', align: 'center', width: '90px', cell: ({ row }) => <Link aria-label={`فتح سجل المصدر ${row.sourceRecordId}`} to={`/sales/history/${row.id}`} className="inline-flex items-center gap-1 text-xs font-semibold text-primary hover:underline">عرض <ArrowUpRight className="size-3.5"/></Link> },
  ]
  const columnOptions = [{ id: 'type', label: 'المستند' }, { id: 'source', label: 'مرجع المصدر' }, { id: 'insertedAt', label: 'وقت إدخال المصدر' }, { id: 'customer', label: 'العميل' }, { id: 'store', label: 'المخزن' }, { id: 'cashier', label: 'الكاشير بالمصدر' }, { id: 'insertActor', label: 'مدخل السجل' }, { id: 'lines', label: 'سطور المستند' }, { id: 'mapped', label: 'سطور مرتبطة بأصناف' }]
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => column.id === 'open' || selectedColumns.includes(column.id))
  const reportFilters = { ...filters, from: filters.insertedFrom, to: filters.insertedTo }
  const onPeriodChange = (value: ReportFilters) => setFilters(current => ({ ...current, insertedFrom: value.from, insertedTo: value.to, page: 1 }))
  const goToLatestPeriod = () => {
    const latest = coverage.data?.lastInsertedDate
    if (!latest) return
    const first = coverage.data.firstInsertedDate
    setFilters(current => ({ ...current, insertedFrom: first && first > shift(latest, -29) ? first : shift(latest, -29), insertedTo: latest, page: 1 }))
  }
  const onExport = async () => { try { const file = await reportsApi.exportHistoricalSales({ ...filters, search: deferredSearch }); saveDownload(file.blob, file.filename); setExportError('') } catch { setExportError('عدد المستندات أكبر من حد التصدير أو تعذر إنشاء الملف. حدّد فترة أضيق وجرب تاني.') } }
  const onExportExcel = async () => { try { const file = await reportsApi.exportHistoricalSalesExcel({ ...filters, search: deferredSearch }); saveDownload(file.blob, file.filename); setExportError('') } catch { setExportError('تعذر إنشاء ملف Excel. حدّد فترة أضيق وجرب تاني.') } }
  return <ReportWorkspace reportId="sales.legacy-activity" title="نشاط المبيعات القديمة" purpose="مستندات محفوظة من المصدر القديم. وقت الإدخال لا يمثل تاريخ البيع، والقيم المالية القديمة لا تُعرض كإيراد." filters={reportFilters} onFiltersChange={onPeriodChange} search={search} onSearchChange={setSearch} columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns} actions={<div className="flex gap-2"><Button variant="outline" disabled={!coverage.data?.lastInsertedDate} onClick={goToLatestPeriod}>أحدث فترة بالمصدر</Button><ExportButton onClick={() => void onExportExcel()} label="Excel"/><ExportButton onClick={() => void onExport()} label="تصدير الدليل CSV"/></div>}>
    {exportError && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{exportError}</p>}
    <div className="flex items-start gap-2 rounded-md border border-warning/40 bg-warning-muted/30 px-3 py-2.5 text-xs leading-5 text-foreground"><FileClock className="mt-0.5 size-4 shrink-0 text-warning-foreground"/><p>الفترة هنا حسب وقت إدخال السجل في النظام القديم فقط. تاريخ البيع غير متاح في المصدر، والأرقام المحاسبية القديمة محفوظة للمراجعة ولا تدخل التقارير التشغيلية.</p></div>
    {report.isError ? <Card><CardContent><p className="mb-3 text-sm text-destructive">تعذر تحميل السجل التاريخي.</p><Button variant="outline" onClick={() => void report.refetch()}>إعادة المحاولة</Button></CardContent></Card> : <>
      <section className="grid gap-3 sm:grid-cols-3"><Card><CardContent className="py-3"><p className="text-xs text-muted-foreground">مستندات المصدر المطابقة</p><p className="mt-1 text-xl font-bold tabular-nums">{data ? number(data.totalCount) : '—'}</p></CardContent></Card><Card><CardContent className="py-3"><p className="text-xs text-muted-foreground">سطور المستندات</p><p className="mt-1 text-xl font-bold tabular-nums">{data ? number(data.totalLineCount) : '—'}</p></CardContent></Card><Card><CardContent className="py-3"><p className="text-xs text-muted-foreground">سطور مرتبطة بصنف مستورد</p><p className="mt-1 text-xl font-bold tabular-nums">{data ? `${number(data.mappedProductLineCount)} / ${number(data.totalLineCount)}` : '—'}</p><p className="text-[11px] text-muted-foreground">غير مربوط: {data ? number(data.unmappedProductLineCount) : '—'}</p></CardContent></Card></section>
      <Card><CardContent className="space-y-3 p-0"><div className="flex items-center justify-between px-4 pt-4"><div><h2 className="text-sm font-bold">مستندات البيع والمرتجعات القديمة</h2><p className="mt-1 text-xs text-muted-foreground">مرجع المصدر والروابط المتحققة؛ لا يوجد ترحيل جديد للمخزون أو الحسابات.</p></div>{report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث…</span>}</div><div className="hidden sm:block"><DataTable columns={displayedColumns} data={data?.items ?? []} isLoading={report.isLoading || !periodReady} error={null} getRowId={row => row.id} emptyTitle="مفيش مستندات مطابقة" emptyDescription="قد لا تتوفر سجلات قديمة في نطاق الفترة المختار."/></div><div className="space-y-2 px-3 sm:hidden">{report.isLoading || !periodReady ? <p role="status" className="py-8 text-center text-sm text-muted-foreground">جاري تحميل المستندات…</p> : data?.items.length ? data.items.map(row => <article key={row.id} className="space-y-2 rounded-md border border-border p-3"><div className="flex items-start justify-between gap-3"><div className="min-w-0"><p className="text-xs text-muted-foreground">{sourceType(row.sourceTable)}</p><p className="mt-1 break-all text-sm font-semibold"><BidiText>{row.sourceDocumentNumber || row.sourceRecordId}</BidiText></p></div><Link aria-label={`فتح سجل المصدر ${row.sourceRecordId}`} to={`/sales/history/${row.id}`} className="shrink-0 text-xs font-semibold text-primary hover:underline">التفاصيل</Link></div><p className="text-xs text-muted-foreground">{localDate(row.sourceInsertedAt)} · {row.customerNameAr ?? attribution(row.customerAttribution)} · {row.storeNameAr ?? 'مخزن غير مربوط'}</p><p className="text-xs">{number(row.lineCount)} سطر · {number(row.mappedProductLineCount)} مربوط بصنف</p><p className="text-xs text-muted-foreground">الكاشير: <BidiText>{row.cashierSourceId ?? 'غير مسجل'}</BidiText> ({row.cashierEmployeeLinked ? 'مرتبط بموظف' : 'غير مربوط'})</p><p className="text-xs text-muted-foreground">مدخل السجل: <BidiText>{row.insertActorSourceId ?? 'غير مسجل'}</BidiText> ({row.insertActorEmployeeLinked ? 'مرتبط بموظف' : 'غير مربوط'})</p></article>) : <EmptyState icon={<FileClock className="size-7 text-muted-foreground"/>} title="مفيش مستندات مطابقة" description="قد لا تتوفر سجلات قديمة في نطاق الفترة المختار."/>}</div><Pagination pageIndex={(data?.page ?? 1)-1} pageSize={data?.pageSize ?? filters.pageSize ?? 25} totalCount={data?.totalCount ?? 0} onPageChange={page => setFilters(value => ({ ...value, page: page+1 }))} onPageSizeChange={pageSize => setFilters(value => ({ ...value, page: 1, pageSize }))}/></CardContent></Card>
    </>}
  </ReportWorkspace>
}
