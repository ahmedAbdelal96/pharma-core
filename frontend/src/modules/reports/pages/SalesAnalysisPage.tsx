import { useState } from 'react'
import { ArrowUpRight } from 'lucide-react'
import { Link } from 'react-router-dom'
import { Button, Card, CardContent, DataTable, MoneyDisplay, Pagination, BidiText } from '@/common/components'
import type { ColumnDef, SortState } from '@/common/types/grid.types'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useSalesAnalysis } from '../hooks/use-reports'
import type { SalesAnalysisRow } from '../types/reports.types'
import { ExportButton, ReportWorkspace, saveDownload, useReportSearch } from '../components/ReportWorkspace'

const number = (value: number) => new Intl.NumberFormat('ar-EG-u-nu-latn').format(value)

export function SalesAnalysisPage() {
  const [filters, setFilters] = useState<ReportFilters>({ page: 1, pageSize: 25, sortBy: 'postedAtUtc', sortDirection: 'desc' })
  const [search, setSearch] = useState('')
  const [exportError, setExportError] = useState('')
  const deferredSearch = useReportSearch(search)
  const request = { ...filters, search: deferredSearch }
  const report = useSalesAnalysis(request)
  const data = report.data
  const onFiltersChange = (value: ReportFilters) => setFilters({ ...filters, ...value })
  const columns: ColumnDef<SalesAnalysisRow>[] = [
    { id: 'number', header: 'رقم الفاتورة', accessorKey: 'documentNumber', sortable: true, width: '130px', cell: ({ row }) => <BidiText>{row.documentNumber}</BidiText> },
    { id: 'postedAtUtc', header: 'وقت الترحيل', sortable: true, width: '190px', cell: ({ row }) => row.postedAtUtc ? new Intl.DateTimeFormat('ar-EG', { dateStyle: 'short', timeStyle: 'short', timeZone: 'Africa/Cairo' }).format(new Date(row.postedAtUtc)) : 'غير متاح' },
    { id: 'store', header: 'المخزن', accessorKey: 'storeNameAr', width: '150px' },
    { id: 'customer', header: 'العميل', accessorKey: 'customerNameAr', sortable: true, width: '190px' },
    { id: 'lines', header: 'عدد السطور', accessorKey: 'lineCount', align: 'end', width: '110px', cell: ({ row }) => number(row.lineCount) },
    { id: 'total', header: 'إجمالي الفاتورة', sortable: true, align: 'end', width: '150px', cell: ({ row }) => <MoneyDisplay value={row.totalText} currency={row.currency} size="sm" /> },
    { id: 'open', header: 'التفاصيل', align: 'center', width: '90px', cell: ({ row }) => <Link aria-label={`فتح الفاتورة ${row.documentNumber}`} to={`/sales/invoices/${row.id}`} className="inline-flex items-center gap-1 text-xs font-semibold text-primary hover:underline">فتح <ArrowUpRight className="size-3.5"/></Link> },
  ]
  const sortState: SortState = { columnId: filters.sortBy ?? 'postedAtUtc', direction: filters.sortDirection ?? 'desc' }
  const exportReport = async () => { try { const file = await reportsApi.exportSalesAnalysis(request); saveDownload(file.blob, file.filename); setExportError('') } catch { setExportError('تعذر التصدير. لو النتائج أكتر من 10,000 فاتورة، ضيّق الفترة أو البحث.') } }
  return <ReportWorkspace title="تحليل المبيعات" purpose="الفواتير المرحلة فقط؛ الإجمالي قيمة الفاتورة التجارية وليس المقبوض النقدي أو صافي الإيراد." filters={filters} onFiltersChange={onFiltersChange} search={search} onSearchChange={setSearch} actions={<ExportButton onClick={() => void exportReport()} />}>
    {exportError && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{exportError}</p>}
    {report.isError ? <Card><CardContent><p className="mb-3 text-sm text-destructive">تعذر تحميل تحليل المبيعات.</p><Button variant="outline" onClick={() => void report.refetch()}>إعادة المحاولة</Button></CardContent></Card> : <>
      <section className="grid gap-3 sm:grid-cols-2"><Card><CardContent className="py-4"><p className="text-xs text-muted-foreground">إجمالي الفواتير المطابقة</p><p className="mt-1 text-xl font-bold tabular-nums">{data ? number(data.totalCount) : '—'}</p><p className="mt-1 text-[11px] text-muted-foreground">كل النتائج حسب الفلاتر، وليس الصفحة الحالية</p></CardContent></Card><Card><CardContent className="py-4"><p className="text-xs text-muted-foreground">إجمالي قيمة الفواتير المطابقة</p><p className="mt-1 text-xl font-bold">{data ? <MoneyDisplay value={data.totalValueText} currency="EGP" size="lg"/> : '—'}</p><p className="mt-1 text-[11px] text-muted-foreground">السجلات التشغيلية المرحلة في الفترة المحددة</p></CardContent></Card></section>
      <Card><CardContent className="space-y-3 p-0"><div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4"><div><h2 className="text-sm font-bold">فواتير البيع</h2><p className="mt-1 text-xs text-muted-foreground">إجمالي الصفحة: {data ? number(data.items.length) : '—'} فاتورة</p></div>{report.isFetching && <span className="text-xs text-muted-foreground" role="status">تحديث النتائج…</span>}</div><DataTable columns={columns} data={data?.items ?? []} isLoading={report.isLoading} error={null} sort={sortState} onSortChange={(sort) => setFilters(current => ({ ...current, sortBy: sort.columnId, sortDirection: sort.direction, page: 1 }))} getRowId={row => row.id} emptyTitle="مفيش فواتير بيع في الفترة دي" emptyDescription="الفواتير القديمة بتظهر في تقرير نشاط المبيعات القديمة بشكل منفصل."/><Pagination pageIndex={(data?.page ?? 1)-1} pageSize={data?.pageSize ?? filters.pageSize ?? 25} totalCount={data?.totalCount ?? 0} onPageChange={page => setFilters(current => ({ ...current, page: page+1 }))} onPageSizeChange={pageSize => setFilters(current => ({ ...current, page: 1, pageSize }))}/></CardContent></Card>
    </>}
  </ReportWorkspace>
}
