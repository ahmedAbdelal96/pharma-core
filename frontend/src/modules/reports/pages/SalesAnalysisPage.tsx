import { useCallback, useEffect, useState } from 'react'
import { ArrowUpRight } from 'lucide-react'
import { Link, useSearchParams } from 'react-router-dom'
import { Button, Card, CardContent, Combobox, DataTable, MoneyDisplay, Pagination, BidiText } from '@/common/components'
import type { ColumnDef, SortState } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useReportStores, useSalesAnalysis, useSalesGroups } from '../hooks/use-reports'
import type { SalesAnalysisRow, SalesGroupDetail, SalesGroupedItem, SalesGroupDimension } from '../types/reports.types'
import { ReportWorkspace, saveDownload, useReportSearch } from '../components/ReportWorkspace'
import { GroupedReportTable } from '../components/GroupedReportTable'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { fetchAllReportPages } from '../utils/fetch-all-report-pages'
import { currencyAxisTicks } from '../utils/currency-axis-ticks'
import { formatDecimalDisplay } from '@/common/utils/decimal-parser'

const number = (value: number) => new Intl.NumberFormat('ar-EG-u-nu-latn').format(value)
const money = (value?: string | null) => value == null ? '—' : <MoneyDisplay value={value} currency="EGP" size="sm"/>

export function SalesAnalysisPage() {
  const [searchParams, setSearchParams] = useSearchParams()
  const routeCustomerId = searchParams.get('customerId') ?? undefined
  const [filters, setFilters] = useState<ReportFilters>(() => ({
    page: Math.max(1, Number(searchParams.get('page')) || 1),
    pageSize: [10, 25, 50, 100].includes(Number(searchParams.get('pageSize'))) ? Number(searchParams.get('pageSize')) : 25,
    sortBy: searchParams.get('sortBy') || 'postedAtUtc',
    sortDirection: searchParams.get('sortDirection') === 'asc' ? 'asc' : 'desc',
    from: searchParams.get('from') || undefined,
    to: searchParams.get('to') || undefined,
    storeId: searchParams.get('storeId') || undefined,
    customerId: searchParams.get('customerId') || undefined,
  }))
  const [search, setSearch] = useState(() => searchParams.get('search') ?? '')
  const [exportError, setExportError] = useState('')
  const [printError, setPrintError] = useState('')
  const [printing, setPrinting] = useState(false)
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const [groupDimension, setGroupDimension] = useState<SalesGroupDimension | 'None'>(() => (searchParams.get('groupBy') as SalesGroupDimension | null) ?? 'None')
  const [printResult, setPrintResult] = useState<{ mode: 'rows' | 'groups'; rows: SalesAnalysisRow[] | SalesGroupedItem[] } | null>(null)
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const businessDate = pharmacyTime.data?.businessDate ?? ''
  const request: ReportFilters = {
    ...filters,
    from: filters.from ?? (businessDate ? shiftDate(businessDate, -29) : undefined),
    to: filters.to ?? (businessDate || undefined),
    search: deferredSearch,
  }
  const report = useSalesAnalysis(request, groupDimension === 'None' && Boolean(request.from && request.to))
  const stores = useReportStores()
  const currentUser = useCurrentUser()
  const permissions = currentUser.data?.permissions ?? []
  const canViewCustomers = permissions.includes('customers.view')
  const canViewEmployees = permissions.includes('employees.list.view')
  const canViewPayments = permissions.includes('reports.financial.view') && permissions.includes('cash.summary.view')
  const canExport = permissions.includes('reports.export.standard')
  useEffect(() => {
    if (routeCustomerId && filters.customerId !== routeCustomerId) setFilters(current => ({ ...current, customerId: routeCustomerId, page: 1 }))
  }, [filters.customerId, routeCustomerId])
  useEffect(() => {
    const next = new URLSearchParams()
    if (filters.from) next.set('from', filters.from)
    if (filters.to) next.set('to', filters.to)
    if (filters.storeId) next.set('storeId', filters.storeId)
    if (filters.customerId) next.set('customerId', filters.customerId)
    if (search.trim()) next.set('search', search.trim())
    if (filters.sortBy && filters.sortBy !== 'postedAtUtc') next.set('sortBy', filters.sortBy)
    if (filters.sortDirection && filters.sortDirection !== 'desc') next.set('sortDirection', filters.sortDirection)
    if ((filters.page ?? 1) > 1) next.set('page', String(filters.page))
    if ((filters.pageSize ?? 25) !== 25) next.set('pageSize', String(filters.pageSize))
    if (groupDimension !== 'None') next.set('groupBy', groupDimension)
    if (next.toString() !== searchParams.toString()) setSearchParams(next, { replace: true })
  }, [filters, search, groupDimension])
  const groupedRequest: ReportFilters = {
    ...request,
    from: filters.from ?? (businessDate ? shiftDate(businessDate, -29) : undefined),
    to: filters.to ?? businessDate,
    page: filters.page ?? 1,
    pageSize: filters.pageSize ?? 25,
  }
  const grouped = useSalesGroups(groupedRequest, groupDimension, groupDimension !== 'None' && Boolean(groupedRequest.from && groupedRequest.to))
  const data = report.data
  const setFilter = (key: keyof ReportFilters, value: string | undefined) => setFilters(current => ({ ...current, [key]: value, page: 1 }))

  const columns: ColumnDef<SalesAnalysisRow>[] = [
    { id: 'number', header: 'رقم الفاتورة', accessorKey: 'documentNumber', sortable: true, width: '120px', cell: ({ row }) => <BidiText>{row.documentNumber}</BidiText> },
    { id: 'postedAtUtc', header: 'وقت الترحيل', sortable: true, width: '170px', cell: ({ row }) => row.postedAtUtc ? new Intl.DateTimeFormat('ar-EG', { dateStyle: 'short', timeStyle: 'short', timeZone: pharmacyTime.data?.timeZoneId ?? 'Africa/Cairo' }).format(new Date(row.postedAtUtc)) : 'غير متاح' },
    { id: 'store', header: 'المخزن', accessorKey: 'storeNameAr', width: '130px' },
    ...(canViewCustomers ? [{ id: 'customer', header: 'العميل', accessorKey: 'customerNameAr' as const, width: '170px' }] : []),
    { id: 'lines', header: 'سطور البيع', accessorKey: 'lineCount', align: 'end', width: '95px', cell: ({ row }) => number(row.lineCount) },
    { id: 'total', header: 'إجمالي الفاتورة شامل الخدمات', sortable: true, align: 'end', width: '145px', cell: ({ row }) => <MoneyDisplay value={row.totalText} currency={row.currency} size="sm"/> },
    { id: 'open', header: 'التفاصيل', align: 'center', width: '82px', cell: ({ row }) => <Link aria-label={`فتح الفاتورة ${row.documentNumber}`} to={`/sales/invoices/${row.id}`} className="inline-flex items-center gap-1 text-xs font-semibold text-primary hover:underline">فتح <ArrowUpRight className="size-3.5"/></Link> },
  ]
  const columnOptions = [{ id: 'number', label: 'رقم الفاتورة' }, { id: 'postedAtUtc', label: 'وقت الترحيل' }, { id: 'store', label: 'المخزن' }, ...(canViewCustomers ? [{ id: 'customer', label: 'العميل' }] : []), { id: 'lines', label: 'سطور البيع' }, { id: 'total', label: 'إجمالي الفاتورة شامل الخدمات' }]
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => column.id === 'open' || selectedColumns.includes(column.id))
  const sortState: SortState = { columnId: filters.sortBy ?? 'postedAtUtc', direction: filters.sortDirection ?? 'desc' }

  const groupColumns: ColumnDef<SalesGroupedItem>[] = [
    { id: 'label', header: 'المجموعة', accessorKey: 'label', className: 'font-semibold' },
    ...(groupDimension === 'Product' ? [
      { id: 'lines', header: 'سطور البيع', accessorKey: 'saleLineCount' as const, align: 'end' as const, cell: ({ row }: { row: SalesGroupedItem }) => number(row.saleLineCount) },
      { id: 'value', header: 'إجمالي السطور', align: 'end' as const, cell: ({ row }: { row: SalesGroupedItem }) => money(row.lineValueText) },
    ] : groupDimension === 'PaymentMethod' ? [
      { id: 'allocations', header: 'عمليات الدفع', accessorKey: 'paymentAllocationCount' as const, align: 'end' as const, cell: ({ row }: { row: SalesGroupedItem }) => number(row.paymentAllocationCount) },
      { id: 'value', header: 'إجمالي التوزيعات', align: 'end' as const, cell: ({ row }: { row: SalesGroupedItem }) => money(row.paymentValueText) },
    ] : [
      { id: 'invoices', header: 'الفواتير', accessorKey: 'invoiceCount' as const, align: 'end' as const, cell: ({ row }: { row: SalesGroupedItem }) => number(row.invoiceCount) },
      { id: 'value', header: 'قيمة الفواتير', align: 'end' as const, cell: ({ row }: { row: SalesGroupedItem }) => money(row.invoiceValueText) },
    ]),
  ]
  const detailColumns: ColumnDef<SalesGroupDetail>[] = [
    { id: 'invoice', header: 'الفاتورة', width: '120px', cell: ({ row }) => row.invoiceNumber ? <Link to={`/sales/invoices/${row.saleId}`} className="font-semibold text-primary hover:underline"><BidiText>{row.invoiceNumber}</BidiText></Link> : '—' },
    { id: 'date', header: 'وقت الترحيل', width: '155px', cell: ({ row }) => row.postedAtUtc ? new Intl.DateTimeFormat('ar-EG', { dateStyle: 'short', timeStyle: 'short', timeZone: pharmacyTime.data?.timeZoneId ?? 'Africa/Cairo' }).format(new Date(row.postedAtUtc)) : '—' },
    { id: 'entity', header: 'الصنف أو البيان', cell: ({ row }) => row.productNameAr ?? row.customerNameAr ?? row.storeNameAr ?? row.employeeName ?? row.paymentMethod ?? '—' },
    { id: 'quantity', header: 'الكمية والوحدة', align: 'end', cell: ({ row }) => row.quantityText ? <span dir="ltr" className="font-mono tabular-nums"><BidiText>{formatDecimalDisplay(row.quantityText)}</BidiText> <span dir="rtl" className="font-sans">{row.unitNameArSnapshot}</span></span> : '—' },
    { id: 'value', header: 'القيمة حسب المجموعة', align: 'end', cell: ({ row }) => money(row.grain === 'Invoice' ? row.invoiceValueText : row.lineValueText ?? row.paymentValueText) },
  ]
  const loadGroupDetails = useCallback(async (group: SalesGroupedItem, page: number, pageSize: number, signal: AbortSignal) => {
    const result = await reportsApi.salesGroupDetails({ ...groupedRequest, page, pageSize }, groupDimension, group.key, signal)
    return { items: result.items, totalCount: result.totalCount }
  }, [groupDimension, groupedRequest.from, groupedRequest.to, groupedRequest.storeId, groupedRequest.customerId, groupedRequest.search])

  const exportCsv = async () => {
    try {
      const file = groupDimension === 'None' ? await reportsApi.exportSalesAnalysis(request) : await reportsApi.exportSalesGroups(groupedRequest, groupDimension)
      saveDownload(file.blob, file.filename); setExportError('')
    } catch { setExportError('تعذر التصدير. ضيّق الفترة أو البحث وجرب تاني.') }
  }
  const exportExcel = async () => {
    try {
      const file = groupDimension === 'None' ? await reportsApi.exportSalesAnalysisExcel(request) : await reportsApi.exportSalesGroupsExcel(groupedRequest, groupDimension)
      saveDownload(file.blob, file.filename); setExportError('')
    } catch { setExportError('تعذر إنشاء ملف Excel. ضيّق الفترة أو البحث وجرب تاني.') }
  }
  const exportPdf = async () => {
    try {
      const file = groupDimension === 'None' ? await reportsApi.exportSalesAnalysisPdf(request) : await reportsApi.exportSalesGroupsPdf(groupedRequest, groupDimension)
      saveDownload(file.blob, file.filename); setExportError('')
    } catch { setExportError('تعذر إنشاء ملف PDF. ضيّق الفترة أو البحث وجرب تاني.') }
  }
  const printFullResult = async () => {
    setPrinting(true); setPrintError('')
    try {
      if (groupDimension === 'None') {
        const rows = await fetchAllReportPages((page, pageSize, signal) => reportsApi.salesAnalysis({ ...request, page, pageSize }, signal))
        setPrintResult({ mode: 'rows', rows })
      } else {
        if (!groupedRequest.from || !groupedRequest.to) throw new Error('تاريخ الصيدلية غير جاهز. استنى لحظة وجرب تاني.')
        const rows = await fetchAllReportPages((page, pageSize, signal) => reportsApi.salesGroups({ ...groupedRequest, page, pageSize }, groupDimension, signal))
        setPrintResult({ mode: 'groups', rows })
      }
    } catch (error) { setPrintError(error instanceof Error ? error.message : 'تعذر تجهيز التقرير للطباعة.') }
    finally { setPrinting(false) }
  }
  useEffect(() => {
    if (!printResult) return
    const frame = window.requestAnimationFrame(() => window.print())
    const afterPrint = () => { setPrintResult(null); setPrinting(false) }
    window.addEventListener('afterprint', afterPrint)
    return () => { window.cancelAnimationFrame(frame); window.removeEventListener('afterprint', afterPrint) }
  }, [printResult])

  const metricCount = groupDimension === 'Product' ? grouped.data?.filteredLineCount : groupDimension === 'PaymentMethod' ? grouped.data?.filteredPaymentAllocationCount : groupDimension === 'None' ? data?.totalCount : grouped.data?.filteredInvoiceCount
  const metricValue = groupDimension === 'Product' ? grouped.data?.filteredLineValueText : groupDimension === 'PaymentMethod' ? grouped.data?.filteredPaymentValueText : groupDimension === 'None' ? data?.totalValueText : grouped.data?.filteredInvoiceValueText
  const metricLabel = groupDimension === 'Product' ? 'سطور البيع المطابقة' : groupDimension === 'PaymentMethod' ? 'توزيعات الدفع المطابقة' : 'الفواتير المطابقة'
  const metricValueLabel = groupDimension === 'Product' ? 'قيمة سطور البيع' : groupDimension === 'PaymentMethod' ? 'قيمة توزيعات الدفع' : 'القيمة التجارية للفواتير'
  const dimensionLabels: Record<SalesGroupDimension, string> = { BusinessDate: 'يوم العمل', Customer: 'العميل', Store: 'المخزن', Product: 'الصنف', Employee: 'الموظف', PaymentMethod: 'طريقة الدفع' }
  const printFilterSummary = [groupedRequest.from && `من ${groupedRequest.from}`, groupedRequest.to && `إلى ${groupedRequest.to}`, filters.storeId && 'مخزن محدد', filters.customerId && 'عميل محدد', deferredSearch && `بحث: ${deferredSearch}`, `التجميع: ${groupDimension === 'None' ? 'تفصيلي' : dimensionLabels[groupDimension]}`].filter(Boolean).join(' · ')

  return <ReportWorkspace reportId="sales.analysis" title="تحليل المبيعات" purpose="الفواتير المرحلة فقط؛ إجمالي الفاتورة شامل الخدمات الإضافية، ولا يمثل المقبوض النقدي أو صافي الإيراد بعد المرتجعات." filters={filters} onFiltersChange={value => setFilters(current => ({ ...current, ...value }))} search={search} onSearchChange={setSearch} columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns} actions={canExport ? <ReportOutputMenu onCsv={() => void exportCsv()} onExcel={() => void exportExcel()} onPdf={() => void exportPdf()} onPrint={() => void printFullResult()} disabled={printing}/> : undefined} toolbarFilters={<div className="flex flex-wrap items-end gap-2">
        <Combobox id="sales-analysis-store" className="w-48" label="المخزن" value={filters.storeId ?? null} onChange={value => setFilter('storeId', value ?? undefined)} options={[{ value: '', label: 'كل المخازن' }, ...(stores.data ?? []).map(store => ({ value: store.id, label: `${store.nameAr}${store.isPrimary ? ' · الرئيسي' : ''}` }))]} placeholder="كل المخازن" searchPlaceholder="ابحث عن مخزن"/>
        {canViewCustomers && <Combobox id="sales-analysis-customer" className="w-52" label="العميل" value={filters.customerId ?? null} onChange={value => setFilter('customerId', value ?? undefined)} asyncSearch={async term => (await reportsApi.customers(term, filters.customerId)).map(customer => ({ value: customer.id, label: customer.nameAr, description: customer.code }))} placeholder="كل العملاء" searchPlaceholder="ابحث بالاسم أو الكود" emptyMessage="مفيش عملاء مطابقين"/>}
        <Combobox id="sales-analysis-group" className="w-48" label="تجميع النتائج" value={groupDimension} onChange={value => { setGroupDimension((value as SalesGroupDimension | null) ?? 'None'); setFilters(current => ({ ...current, page: 1 })) }} options={[{ value: 'None', label: 'الفواتير بالتفصيل' }, { value: 'BusinessDate', label: 'حسب يوم العمل' }, ...(canViewCustomers ? [{ value: 'Customer', label: 'حسب العميل' }] : []), { value: 'Store', label: 'حسب المخزن' }, { value: 'Product', label: 'حسب الصنف' }, ...(canViewEmployees ? [{ value: 'Employee', label: 'حسب الموظف' }] : []), ...(canViewPayments ? [{ value: 'PaymentMethod', label: 'حسب طريقة الدفع' }] : [])]} placeholder="تجميع النتائج" searchPlaceholder="ابحث عن تجميع"/>
        <div className="grid gap-1 text-xs font-medium text-muted-foreground"><span>اتجاه التقرير</span><div role="group" aria-label="تجميع المبيعات" className="flex gap-1">{([['day','يومي'],['week','أسبوعي'],['month','شهري']] as const).map(([value,label]) => <Button key={value} type="button" size="sm" variant={(filters.groupBy ?? 'day') === value ? 'secondary' : 'ghost'} aria-pressed={(filters.groupBy ?? 'day') === value} onClick={() => setFilters(current => ({ ...current, groupBy: value, page: 1 }))}>{label}</Button>)}</div></div>
      </div>} printDocument={printResult?.mode === 'rows' ? <ReportPrintDocument title="تحليل المبيعات" period={`${groupedRequest.from ?? ''} — ${groupedRequest.to ?? ''}`} filters={printFilterSummary} generatedAt={new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'short', timeZone: pharmacyTime.data?.timeZoneId ?? 'Africa/Cairo' }).format(new Date())} note="القيمة المعروضة إجمالي الفاتورة شامل الخدمات الإضافية، وليست المقبوض النقدي." columns={displayedColumns.filter(column => column.id !== 'open')} rows={printResult.rows as SalesAnalysisRow[]} totals={<span>إجمالي النتائج: {number(data?.totalCount ?? 0)} فاتورة · {money(data?.totalValueText)}</span>}/> : printResult?.mode === 'groups' ? <ReportPrintDocument title="تحليل المبيعات حسب المجموعة" period={`${groupedRequest.from ?? ''} — ${groupedRequest.to ?? ''}`} filters={printFilterSummary} generatedAt={new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'short', timeZone: pharmacyTime.data?.timeZoneId ?? 'Africa/Cairo' }).format(new Date())} note="كل قيمة تظهر عند مستوى التجميع المناسب: فاتورة أو سطر بيع أو توزيع دفع." columns={groupColumns} rows={printResult.rows as SalesGroupedItem[]} totals={<span>إجمالي الفواتير {number(grouped.data?.filteredInvoiceCount ?? 0)} · إجمالي السطور {number(grouped.data?.filteredLineCount ?? 0)} · إجمالي توزيعات الدفع {number(grouped.data?.filteredPaymentAllocationCount ?? 0)}</span>}/> : null}>
    {exportError && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{exportError}</p>}
    {printError && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{printError}</p>}
    {printing && !printResult && <p role="status" className="text-xs text-muted-foreground">جاري تجهيز كامل النتائج للطباعة…</p>}
    {report.isError && groupDimension === 'None' ? <Card><CardContent><p className="mb-3 text-sm text-destructive">تعذر تحميل تحليل المبيعات.</p><Button variant="outline" onClick={() => void report.refetch()}>إعادة المحاولة</Button></CardContent></Card> : <>

      <section className="grid gap-2 sm:grid-cols-3"><Card><CardContent className="py-3"><p className="text-xs text-muted-foreground">{metricLabel}</p><p className="mt-1 text-xl font-bold tabular-nums">{metricCount == null ? '—' : number(metricCount)}</p><p className="mt-1 text-[11px] text-muted-foreground">كامل النتائج المطابقة، مش الصفحة الحالية</p></CardContent></Card><Card><CardContent className="py-3"><p className="text-xs text-muted-foreground">{metricValueLabel}</p><p className="mt-1 text-xl font-bold">{money(metricValue)}</p><p className="mt-1 text-[11px] text-muted-foreground">قيمة تجارية وليست رصيدًا ماليًا</p></CardContent></Card><Card><CardContent className="py-3"><p className="text-xs font-semibold">مقارنة بالفترة السابقة</p>{groupDimension === 'None' ? <div className="mt-2 grid grid-cols-2 gap-2 text-xs"><span>عدد الفواتير: <b>{data?.countChangePercentText == null ? '—' : `${data.countChangePercentText}%`}</b></span><span>قيمة الفواتير: <b>{data?.valueChangePercentText == null ? '—' : `${data.valueChangePercentText}%`}</b></span></div> : <div className="mt-2 grid grid-cols-2 gap-2 text-xs"><span>العدد: <b>{(groupDimension === 'Product' ? grouped.data?.lineCountChangePercentText : groupDimension === 'PaymentMethod' ? grouped.data?.paymentCountChangePercentText : grouped.data?.invoiceCountChangePercentText) ?? '—'}{(groupDimension === 'Product' ? grouped.data?.lineCountChangePercentText : groupDimension === 'PaymentMethod' ? grouped.data?.paymentCountChangePercentText : grouped.data?.invoiceCountChangePercentText) == null ? '' : '%'}</b></span><span>القيمة: <b>{(groupDimension === 'Product' ? grouped.data?.lineValueChangePercentText : groupDimension === 'PaymentMethod' ? grouped.data?.paymentValueChangePercentText : grouped.data?.invoiceValueChangePercentText) ?? '—'}{(groupDimension === 'Product' ? grouped.data?.lineValueChangePercentText : groupDimension === 'PaymentMethod' ? grouped.data?.paymentValueChangePercentText : grouped.data?.invoiceValueChangePercentText) == null ? '' : '%'}</b></span></div>}</CardContent></Card></section>
      <Card className="print:hidden"><CardContent className="space-y-3 p-4"><div><h2 className="text-sm font-bold">اتجاه قيمة الفواتير</h2><p className="mt-1 text-xs text-muted-foreground">من نفس الفترة والمخزن والبحث.</p></div>{data?.dailyTotals.length ? <div role="img" aria-label="رسم بياني لقيمة المبيعات حسب الفترة بالجنيه" className="flex gap-2 overflow-x-auto"><div aria-hidden="true" className="flex h-40 w-16 shrink-0 flex-col justify-between pb-5 text-[10px] tabular-nums text-muted-foreground">{currencyAxisTicks(data.peakValueText).map((tick, index) => <span key={index} className="text-end whitespace-nowrap">{tick} ج.م</span>)}</div><div className="flex min-w-0 flex-1 items-end gap-1 border-b border-border bg-[linear-gradient(to_top,transparent_24.5%,var(--border)_25%,transparent_25.5%,transparent_49.5%,var(--border)_50%,transparent_50.5%,transparent_74.5%,var(--border)_75%,transparent_75.5%)] pt-2">{data.dailyTotals.map(point => <div key={point.day} title={`${point.day}: ${point.valueText} ج.م · ${number(point.invoiceCount)} فاتورة`} aria-label={`${new Intl.DateTimeFormat('ar-EG',{day:'numeric',month:'long',timeZone:'UTC'}).format(new Date(`${point.day}T00:00:00Z`))}: ${point.valueText} جنيه، ${number(point.invoiceCount)} فاتورة`} className="flex min-w-8 flex-1 flex-col items-center gap-1"><div className="flex h-32 w-full items-end"><div className="mx-auto w-full max-w-10 rounded-t-sm bg-primary/80" style={{ height: `${point.heightPercent}%`, minHeight: point.heightPercent > 0 ? 4 : 0 }} /></div><span className="whitespace-nowrap text-[10px] text-muted-foreground">{new Intl.DateTimeFormat('ar-EG',{day:'numeric',month:'short',timeZone:'UTC'}).format(new Date(`${point.day}T00:00:00Z`))}</span></div>)}</div></div> : <p className="rounded-md bg-muted/50 px-3 py-5 text-center text-xs text-muted-foreground">مفيش فواتير مرحلة في الفلاتر الحالية.</p>}</CardContent></Card>
      {groupDimension === 'None' ? <Card><CardContent className="space-y-3 p-0"><div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4"><div><h2 className="text-sm font-bold">فواتير البيع</h2><p className="mt-1 text-xs text-muted-foreground">قيمة الصفحة تختلف عن إجمالي الفترة في الملخص.</p></div>{report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}</div><div className="hidden sm:block"><DataTable columns={displayedColumns} data={data?.items ?? []} isLoading={report.isLoading} error={null} sort={sortState} onSortChange={sort => setFilters(current => ({ ...current, sortBy: sort.columnId, sortDirection: sort.direction, page: 1 }))} getRowId={row => row.id} emptyTitle="مفيش فواتير بيع في الفترة دي" emptyDescription="الفواتير القديمة بتظهر في نشاط المبيعات القديمة بشكل منفصل."/></div><div className="space-y-2 px-3 pb-2 sm:hidden" aria-label="فواتير البيع"><p className="sr-only">تظهر هنا الفواتير المطابقة للفلاتر.</p>{report.isLoading ? <p role="status" className="py-6 text-center text-sm text-muted-foreground">جاري تحميل الفواتير…</p> : data?.items.length ? data.items.map(row => <article key={row.id} className="rounded-md border border-border bg-background p-3"><div className="flex items-start justify-between gap-2"><div className="min-w-0"><p className="text-xs text-muted-foreground">فاتورة بيع</p><p className="mt-0.5 font-mono text-sm font-semibold tabular-nums"><BidiText>{row.documentNumber}</BidiText></p></div><MoneyDisplay value={row.totalText} currency={row.currency} size="sm"/></div><div className="mt-2 grid grid-cols-2 gap-x-3 gap-y-1.5 text-xs"><span className="text-muted-foreground">وقت الترحيل</span><span className="text-end">{row.postedAtUtc ? new Intl.DateTimeFormat('ar-EG',{dateStyle:'short',timeStyle:'short',timeZone:pharmacyTime.data?.timeZoneId ?? 'Africa/Cairo'}).format(new Date(row.postedAtUtc)) : 'غير مسجل'}</span><span className="text-muted-foreground">المخزن</span><span className="text-end leading-4">{row.storeNameAr}</span>{canViewCustomers && <><span className="text-muted-foreground">العميل</span><span className="text-end leading-4">{row.customerNameAr}</span></>}<span className="text-muted-foreground">سطور البيع</span><span className="text-end tabular-nums">{number(row.lineCount)}</span></div><Link aria-label={`فتح الفاتورة ${row.documentNumber}`} to={`/sales/invoices/${row.id}`} className="mt-3 inline-flex min-h-9 w-full items-center justify-center gap-1 rounded-md border border-primary/30 text-sm font-semibold text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring">تفاصيل الفاتورة <ArrowUpRight className="size-4"/></Link></article>) : <p className="py-6 text-center text-sm text-muted-foreground">مفيش فواتير بيع في الفترة دي.</p>}</div><Pagination pageIndex={(data?.page ?? 1)-1} pageSize={data?.pageSize ?? filters.pageSize ?? 25} totalCount={data?.totalCount ?? 0} onPageChange={page => setFilters(current => ({ ...current, page: page+1 }))} onPageSizeChange={pageSize => setFilters(current => ({ ...current, page: 1, pageSize }))}/></CardContent></Card> : <GroupedReportTable title="تحليل المبيعات المجمّع" groups={grouped.data?.items ?? []} columns={groupColumns} groupPage={grouped.data?.page ?? filters.page ?? 1} groupPageSize={grouped.data?.pageSize ?? filters.pageSize ?? 25} totalGroups={grouped.data?.totalGroupCount ?? 0} onGroupPageChange={page => setFilters(current => ({ ...current, page }))} onGroupPageSizeChange={pageSize => setFilters(current => ({ ...current, page: 1, pageSize }))} scopeKey={`${JSON.stringify(groupedRequest)}:${groupDimension}`} isLoading={grouped.isLoading || grouped.isFetching} error={grouped.error as Error | null} onRetry={() => void grouped.refetch()} detailColumns={detailColumns} loadDetails={loadGroupDetails} emptyTitle="مفيش مجموعات مطابقة" emptyDescription="غيّر الفلاتر أو اختار تجميع تاني."/>}
    </>}
  </ReportWorkspace>
}

function shiftDate(date: string, delta: number) { const value = new Date(`${date}T00:00:00Z`); value.setUTCDate(value.getUTCDate() + delta); return value.toISOString().slice(0, 10) }
