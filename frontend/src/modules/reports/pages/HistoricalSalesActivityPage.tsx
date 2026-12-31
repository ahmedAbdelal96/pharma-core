import { useCallback, useEffect, useState } from 'react'
import { ArrowUpRight, FileClock } from 'lucide-react'
import { Link } from 'react-router-dom'
import { Button, Card, CardContent, Combobox, DataTable, EmptyState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useHistoricalGroups, useHistoricalSales, useHistoricalSalesCoverage, useReportStores } from '../hooks/use-reports'
import type { HistoricalGroupedItem, HistoricalGroupDimension, HistoricalSalesRow } from '../types/reports.types'
import { ReportWorkspace, saveDownload, useReportSearch, useUrlReportFilters } from '../components/ReportWorkspace'
import { GroupedReportTable } from '../components/GroupedReportTable'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { fetchAllReportPages } from '../utils/fetch-all-report-pages'

const number = (value: number) => new Intl.NumberFormat('ar-EG-u-nu-latn').format(value)
const shift = (date: string, delta: number) => { const value = new Date(`${date}T00:00:00Z`); value.setUTCDate(value.getUTCDate() + delta); return value.toISOString().slice(0, 10) }
const localDate = (value?: string | null) => value ? new Intl.DateTimeFormat('ar-EG', { dateStyle: 'short', timeStyle: 'short', timeZone: 'Africa/Cairo' }).format(new Date(value)) : 'غير مسجل'
function sourceType(table: string) { return table === 'Sales_header' ? 'فاتورة بيع قديمة' : table === 'Back_sales_header' ? 'مرتجع بيع قديم' : 'مستند مصدر' }
function attribution(value: string) { if (value === 'WalkInCashSale') return 'بيع نقدي مباشر'; if (value === 'AnonymousSalesReturn') return 'مرتجع بدون عميل مسجل'; if (value === 'RegisteredCustomer') return 'عميل مربوط'; return 'نسبة العميل غير محسومة'; }

export function HistoricalSalesActivityPage() {
  const { filters, setFilters, search, setSearch } = useUrlReportFilters<ReportFilters & { insertedFrom?: string; insertedTo?: string }>({ sortBy: 'insertedAt', sortDirection: 'desc' })
  const [exportError, setExportError] = useState('')
  const [printError, setPrintError] = useState('')
  const [printing, setPrinting] = useState(false)
  const [printResult, setPrintResult] = useState<{ mode: 'rows' | 'groups'; rows: HistoricalSalesRow[] | HistoricalGroupedItem[] } | null>(null)
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const [groupDimension, setGroupDimension] = useState<HistoricalGroupDimension | 'None'>('None')
  const [actorRole, setActorRole] = useState<'Cashier' | 'InsertedBy'>('Cashier')
  const pharmacyTime = usePharmacyTime()
  const coverage = useHistoricalSalesCoverage()
  const stores = useReportStores()
  useEffect(() => {
    if (filters.insertedFrom || filters.insertedTo) return
    if (coverage.isLoading) return
    const latest = coverage.data?.lastInsertedDate ?? pharmacyTime.data?.businessDate
    if (!latest) return
    const first = coverage.data?.firstInsertedDate
    const from = first && first > shift(latest, -29) ? first : shift(latest, -29)
    setFilters(current => current.insertedFrom || current.insertedTo ? current : { ...current, insertedFrom: from, insertedTo: latest })
  }, [coverage.data?.firstInsertedDate, coverage.data?.lastInsertedDate, coverage.isLoading, pharmacyTime.data?.businessDate, filters.insertedFrom, filters.insertedTo])
  const deferredSearch = useReportSearch(search)
  const periodReady = Boolean(filters.insertedFrom && filters.insertedTo)
  const report = useHistoricalSales({ ...filters, search: deferredSearch }, periodReady)
  const groupedRequest = { sourceTable: filters.sourceTable, insertedFrom: filters.insertedFrom, insertedTo: filters.insertedTo, customerId: filters.customerId, storeId: filters.storeId, productId: filters.productId, search: deferredSearch, page: filters.page, pageSize: filters.pageSize }
  const grouped = useHistoricalGroups(groupedRequest, groupDimension, groupDimension === 'Actor' ? actorRole : undefined, periodReady && groupDimension !== 'None')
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
  const printColumns = displayedColumns.filter(column => column.id !== 'open').map(column => ({
    ...column,
    header: column.id === 'mapped' ? 'أصناف مرتبطة' : column.id === 'lines' ? 'السطور' : column.header,
    width: ({ type: '85px', source: '90px', insertedAt: '115px', customer: '110px', store: '135px', cashier: '125px', insertActor: '105px', lines: '60px', mapped: '90px' } as Record<string, string>)[column.id] ?? column.width,
  }))
  const groupColumns: ColumnDef<HistoricalGroupedItem>[] = [
    { id: 'label', header: 'المجموعة', accessorKey: 'label', className: 'font-semibold' },
    { id: 'headers', header: 'المستندات', accessorKey: 'headerCount', align: 'end', cell: ({ row }) => number(row.headerCount) },
    { id: 'lines', header: 'السطور', accessorKey: 'lineCount', align: 'end', cell: ({ row }) => number(row.lineCount) },
    { id: 'mapped', header: 'سطور مرتبطة بأصناف', accessorKey: 'mappedLineCount', align: 'end', cell: ({ row }) => number(row.mappedLineCount) },
  ]
  const detailColumns: ColumnDef<HistoricalSalesRow>[] = [
    { id: 'kind', header: 'المستند', width: '145px', cell: ({ row }) => sourceType(row.sourceTable) },
    { id: 'source', header: 'مرجع المصدر', width: '150px', cell: ({ row }) => <Link to={`/sales/history/${row.id}`} className="font-semibold text-primary hover:underline"><BidiText>{row.sourceDocumentNumber || row.sourceRecordId}</BidiText></Link> },
    { id: 'inserted', header: 'وقت إدخال المصدر', width: '150px', cell: ({ row }) => <span title="وقت إدخال المصدر وليس تاريخ البيع">{localDate(row.sourceInsertedAt)}</span> },
    { id: 'party', header: 'العميل والمخزن', cell: ({ row }) => `${row.customerNameAr ?? attribution(row.customerAttribution)} · ${row.storeNameAr ?? 'مخزن غير مربوط'}` },
    { id: 'lines', header: 'السطور المرتبطة', align: 'end', cell: ({ row }) => `${number(row.mappedProductLineCount)} / ${number(row.lineCount)}` },
    { id: 'actors', header: 'إسناد المصدر', cell: ({ row }) => <span className="text-xs">الكاشير <BidiText>{row.cashierSourceId ?? '—'}</BidiText> · المدخل <BidiText>{row.insertActorSourceId ?? '—'}</BidiText></span> },
  ]
  const loadGroupDetails = useCallback(async (group: HistoricalGroupedItem, page: number, pageSize: number, signal: AbortSignal) => {
    const result = await reportsApi.historicalGroupDetails({ ...groupedRequest, page, pageSize }, groupDimension, group.key, groupDimension === 'Actor' ? actorRole : undefined, signal)
    return { items: result.items, totalCount: result.totalCount }
  }, [groupDimension, actorRole, groupedRequest.sourceTable, groupedRequest.insertedFrom, groupedRequest.insertedTo, groupedRequest.customerId, groupedRequest.storeId, groupedRequest.productId, groupedRequest.search])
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
  const exportGroups = async (excel: boolean) => { try { const file = excel ? await reportsApi.exportHistoricalGroupsExcel(groupedRequest, groupDimension, groupDimension === 'Actor' ? actorRole : undefined) : await reportsApi.exportHistoricalGroups(groupedRequest, groupDimension, groupDimension === 'Actor' ? actorRole : undefined); saveDownload(file.blob, file.filename); setExportError('') } catch { setExportError('تعذر تصدير التجميع. حدّد فترة أوضح وجرب تاني.') } }
  const printFullResult = async () => {
    setPrinting(true); setPrintError('')
    try {
      const rows = groupDimension === 'None'
        ? await fetchAllReportPages((page, pageSize, signal) => reportsApi.historicalSales({ ...groupedRequest, page, pageSize }, signal))
        : await fetchAllReportPages((page, pageSize, signal) => reportsApi.historicalGroups({ ...groupedRequest, page, pageSize }, groupDimension, groupDimension === 'Actor' ? actorRole : undefined, signal))
      setPrintResult({ mode: groupDimension === 'None' ? 'rows' : 'groups', rows })
    } catch (error) { setPrintError(error instanceof Error ? error.message : 'تعذر تجهيز كامل النتائج للطباعة.') }
    finally { setPrinting(false) }
  }
  useEffect(() => {
    if (!printResult) return
    const clearAfterPrint = () => setPrintResult(null)
    window.addEventListener('afterprint', clearAfterPrint, { once: true })
    window.print()
    return () => window.removeEventListener('afterprint', clearAfterPrint)
  }, [printResult])
  const historyDimensionLabels: Record<HistoricalGroupDimension, string> = { SourceChronology: 'وقت الإدخال', Product: 'الصنف المرتبط', Customer: 'العميل المرتبط', Store: 'المخزن المرتبط', Actor: 'الموظف المرتبط' }
  const printFilterSummary = [filters.sourceTable && sourceType(filters.sourceTable), filters.storeId && 'مخزن محدد', filters.customerId && 'عميل محدد', deferredSearch && `بحث: ${deferredSearch}`, groupDimension === 'Actor' && `إسناد: ${actorRole === 'Cashier' ? 'الكاشير' : 'مدخل السجل'}`, `التجميع: ${groupDimension === 'None' ? 'تفصيلي' : historyDimensionLabels[groupDimension]}`].filter(Boolean).join(' · ')
  const printGeneratedAt = new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'short', timeZone: pharmacyTime.data?.timeZoneId ?? 'Africa/Cairo' }).format(new Date())
  return <ReportWorkspace reportId="sales.legacy-activity" title="نشاط المبيعات القديمة" purpose="مستندات محفوظة من المصدر القديم. وقت الإدخال لا يمثل تاريخ البيع، والقيم المالية القديمة لا تُعرض كإيراد." filters={reportFilters} onFiltersChange={onPeriodChange} search={search} onSearchChange={setSearch} columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns} toolbarFilters={<div className="flex min-w-0 flex-wrap items-end gap-2"><Combobox id="history-source-type" className="w-52" label="نوع المستند" value={filters.sourceTable ?? null} onChange={sourceTable => setFilters(value => ({ ...value, sourceTable: sourceTable ?? undefined, page: 1 }))} options={[{ value: '', label: 'فواتير ومرتجعات' }, { value: 'Sales_header', label: 'فواتير بيع قديمة' }, { value: 'Back_sales_header', label: 'مرتجعات بيع قديمة' }]} placeholder="فواتير ومرتجعات" searchPlaceholder="ابحث عن النوع"/><Combobox id="history-store" className="w-52" label="المخزن" value={filters.storeId ?? null} onChange={storeId => setFilters(value => ({ ...value, storeId: storeId ?? undefined, page: 1 }))} options={[{ value: '', label: 'كل المخازن' }, ...(stores.data ?? []).map(store => ({ value: store.id, label: store.nameAr }))]} placeholder="كل المخازن" searchPlaceholder="ابحث عن مخزن"/><Combobox id="history-customer" className="w-56" label="العميل" value={filters.customerId ?? null} onChange={customerId => setFilters(value => ({ ...value, customerId: customerId ?? undefined, page: 1 }))} asyncSearch={async term => (await reportsApi.customers(term, filters.customerId)).map(customer => ({ value: customer.id, label: customer.nameAr, description: customer.code }))} placeholder="كل العملاء المرتبطين" searchPlaceholder="ابحث باسم العميل أو الكود" emptyMessage="مفيش عملاء مطابقين"/><Combobox id="history-group" className="w-52" label="تجميع النتائج" value={groupDimension} onChange={value => { setGroupDimension((value as HistoricalGroupDimension | null) ?? 'None'); setFilters(current => ({ ...current, page: 1 })) }} options={[{ value: 'None', label: 'المستندات بالتفصيل' }, { value: 'SourceChronology', label: 'حسب وقت الإدخال' }, { value: 'Product', label: 'حسب الصنف المرتبط' }, { value: 'Customer', label: 'حسب العميل المرتبط' }, { value: 'Store', label: 'حسب المخزن المرتبط' }, { value: 'Actor', label: 'حسب الموظف المرتبط' }]} placeholder="تجميع النتائج" searchPlaceholder="ابحث عن تجميع"/>{groupDimension === 'Actor' && <Combobox id="history-actor-role" className="w-48" label="نوع الإسناد" value={actorRole} onChange={value => setActorRole((value as 'Cashier' | 'InsertedBy') ?? 'Cashier')} options={[{ value: 'Cashier', label: 'الكاشير القديم' }, { value: 'InsertedBy', label: 'مدخل السجل' }]} placeholder="اختار نوع الإسناد"/>}</div>} actions={<div className="flex flex-wrap items-center gap-2"><Button variant="outline" disabled={!coverage.data?.lastInsertedDate} onClick={goToLatestPeriod}>أحدث فترة بالمصدر</Button><ReportOutputMenu sensitive onCsv={() => void (groupDimension === 'None' ? onExport() : exportGroups(false))} onExcel={() => void (groupDimension === 'None' ? onExportExcel() : exportGroups(true))} onPdf={() => void (async () => { try { const file = groupDimension === 'None' ? await reportsApi.exportHistoricalSalesPdf({ ...filters, search: deferredSearch }) : await reportsApi.exportHistoricalGroupsPdf(groupedRequest, groupDimension, groupDimension === 'Actor' ? actorRole : undefined); saveDownload(file.blob, file.filename) } catch { setExportError('تعذر تجهيز PDF. حدّد فترة أضيق وجرب تاني.') } })()} onPrint={() => void printFullResult()} disabled={printing}/></div>} printDocument={printResult?.mode === 'rows' ? <ReportPrintDocument title="نشاط المبيعات القديمة" period={`${filters.insertedFrom ?? ''} — ${filters.insertedTo ?? ''}`} filters={printFilterSummary} generatedAt={printGeneratedAt} note="الفترة حسب وقت إدخال السجل في المصدر القديم؛ لا تمثل تاريخ البيع أو أرصدة مالية." columns={printColumns} rows={printResult.rows as HistoricalSalesRow[]} totals={<span>المستندات: {number(data?.totalCount ?? 0)} · السطور: {number(data?.totalLineCount ?? 0)} · المرتبطة بأصناف: {number(data?.mappedProductLineCount ?? 0)}</span>}/> : printResult?.mode === 'groups' ? <ReportPrintDocument title="نشاط المبيعات القديمة حسب المجموعة" period={`${filters.insertedFrom ?? ''} — ${filters.insertedTo ?? ''}`} filters={printFilterSummary} generatedAt={printGeneratedAt} note="بيانات تاريخية للرجوع والمراجعة فقط، ولا تمثل مبيعات تشغيلية أو حركة مالية." columns={groupColumns} rows={printResult.rows as HistoricalGroupedItem[]} totals={<span>المستندات: {number(grouped.data?.filteredHeaderCount ?? 0)} · السطور: {number(grouped.data?.filteredLineCount ?? 0)} · المرتبطة بأصناف: {number(grouped.data?.mappedLineCount ?? 0)}</span>}/> : null}>
    {exportError && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{exportError}</p>}
    {printError && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{printError}</p>}
    {printing && !printResult && <p role="status" className="text-xs text-muted-foreground">جاري تجهيز كامل النتائج للطباعة…</p>}

    <div className="flex items-start gap-2 rounded-md border border-warning/40 bg-warning-muted/30 px-3 py-2.5 text-xs leading-5 text-foreground"><FileClock className="mt-0.5 size-4 shrink-0 text-warning-foreground"/><p>الفترة هنا حسب وقت إدخال السجل في النظام القديم فقط. تاريخ البيع غير متاح في المصدر، والأرقام المحاسبية القديمة محفوظة للمراجعة ولا تدخل التقارير التشغيلية.</p></div>
    {report.isError ? <Card><CardContent><p className="mb-3 text-sm text-destructive">تعذر تحميل السجل التاريخي.</p><Button variant="outline" onClick={() => void report.refetch()}>إعادة المحاولة</Button></CardContent></Card> : <>
      <section className="grid gap-3 sm:grid-cols-3"><Card><CardContent className="py-3"><p className="text-xs text-muted-foreground">مستندات المصدر المطابقة</p><p className="mt-1 text-xl font-bold tabular-nums">{data ? number(data.totalCount) : '—'}</p></CardContent></Card><Card><CardContent className="py-3"><p className="text-xs text-muted-foreground">سطور المستندات</p><p className="mt-1 text-xl font-bold tabular-nums">{data ? number(data.totalLineCount) : '—'}</p></CardContent></Card><Card><CardContent className="py-3"><p className="text-xs text-muted-foreground">سطور مرتبطة بصنف مستورد</p><p className="mt-1 text-xl font-bold tabular-nums">{data ? `${number(data.mappedProductLineCount)} / ${number(data.totalLineCount)}` : '—'}</p><p className="text-[11px] text-muted-foreground">غير مربوط: {data ? number(data.unmappedProductLineCount) : '—'}</p></CardContent></Card></section>
      {groupDimension === 'None' ? <Card><CardContent className="space-y-3 p-0"><div className="flex items-center justify-between px-4 pt-4"><div><h2 className="text-sm font-bold">مستندات البيع والمرتجعات القديمة</h2><p className="mt-1 text-xs text-muted-foreground">مرجع المصدر والروابط المتحققة؛ لا يوجد ترحيل جديد للمخزون أو الحسابات.</p></div>{report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث…</span>}</div><div className="hidden sm:block"><DataTable columns={displayedColumns} data={data?.items ?? []} isLoading={report.isLoading || !periodReady} error={null} getRowId={row => row.id} emptyTitle="مفيش مستندات مطابقة" emptyDescription="قد لا تتوفر سجلات قديمة في نطاق الفترة المختار."/></div><div className="space-y-2 px-3 sm:hidden">{report.isLoading || !periodReady ? <p role="status" className="py-8 text-center text-sm text-muted-foreground">جاري تحميل المستندات…</p> : data?.items.length ? data.items.map(row => <article key={row.id} className="space-y-2 rounded-md border border-border p-3"><div className="flex items-start justify-between gap-3"><div className="min-w-0"><p className="text-xs text-muted-foreground">{sourceType(row.sourceTable)}</p><p className="mt-1 break-all text-sm font-semibold"><BidiText>{row.sourceDocumentNumber || row.sourceRecordId}</BidiText></p></div><Link aria-label={`فتح سجل المصدر ${row.sourceRecordId}`} to={`/sales/history/${row.id}`} className="shrink-0 text-xs font-semibold text-primary hover:underline">التفاصيل</Link></div><p className="text-xs text-muted-foreground">{localDate(row.sourceInsertedAt)} · {row.customerNameAr ?? attribution(row.customerAttribution)} · {row.storeNameAr ?? 'مخزن غير مربوط'}</p><p className="text-xs">{number(row.lineCount)} سطر · {number(row.mappedProductLineCount)} مربوط بصنف</p><p className="text-xs text-muted-foreground">الكاشير: <BidiText>{row.cashierSourceId ?? 'غير مسجل'}</BidiText> ({row.cashierEmployeeLinked ? 'مرتبط بموظف' : 'غير مربوط'})</p><p className="text-xs text-muted-foreground">مدخل السجل: <BidiText>{row.insertActorSourceId ?? 'غير مسجل'}</BidiText> ({row.insertActorEmployeeLinked ? 'مرتبط بموظف' : 'غير مربوط'})</p></article>) : <EmptyState icon={<FileClock className="size-7 text-muted-foreground"/>} title="مفيش مستندات مطابقة" description="قد لا تتوفر سجلات قديمة في نطاق الفترة المختار."/>}</div><Pagination pageIndex={(data?.page ?? 1)-1} pageSize={data?.pageSize ?? filters.pageSize ?? 25} totalCount={data?.totalCount ?? 0} onPageChange={page => setFilters(value => ({ ...value, page: page+1 }))} onPageSizeChange={pageSize => setFilters(value => ({ ...value, page: 1, pageSize }))}/></CardContent></Card> : <GroupedReportTable title="نشاط المصدر حسب التجميع" groups={grouped.data?.items ?? []} columns={groupColumns} groupPage={grouped.data?.page ?? filters.page ?? 1} groupPageSize={grouped.data?.pageSize ?? filters.pageSize ?? 25} totalGroups={grouped.data?.totalGroupCount ?? 0} onGroupPageChange={page => setFilters(value => ({ ...value, page }))} onGroupPageSizeChange={pageSize => setFilters(value => ({ ...value, page: 1, pageSize }))} scopeKey={`${JSON.stringify(groupedRequest)}:${groupDimension}:${actorRole}`} isLoading={grouped.isLoading || grouped.isFetching || !periodReady} error={grouped.error as Error | null} onRetry={() => void grouped.refetch()} detailColumns={detailColumns} loadDetails={loadGroupDetails} emptyTitle="مفيش مجموعات مطابقة" emptyDescription="غيّر الفترة أو فلاتر المصدر."/>}
    </>}
  </ReportWorkspace>
}
