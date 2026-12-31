import { useCallback, useEffect, useState } from 'react'
import { AlertTriangle, CheckCircle2, CircleMinus } from 'lucide-react'
import { Button, Card, CardContent, Combobox, DataTable, ExpiryBadge, Pagination, PackQuantityDisplay, BidiText } from '@/common/components'
import type { ColumnDef, SortState } from '@/common/types/grid.types'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi } from '../services/reports.api'
import { useReportStores, useStockAvailability, useStockGroups } from '../hooks/use-reports'
import type { StockAvailabilityRow, StockGroupedItem, StockGroupDimension } from '../types/reports.types'
import { ReportWorkspace, saveDownload, useReportSearch, useUrlReportFilters } from '../components/ReportWorkspace'
import { GroupedReportTable } from '../components/GroupedReportTable'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { fetchAllReportPages } from '../utils/fetch-all-report-pages'
import { formatExactQuantity, normalizeDecimalText } from '../utils/exact-quantity-display'

const number = (value: number) => new Intl.NumberFormat('ar-EG-u-nu-latn').format(value)
const nonSellableReason = (reason?: string | null) => ({
  Expired: 'منتهي الصلاحية', InactiveStore: 'المخزن غير نشط', LegacyEvidenceOnly: 'رصيد مرحلي غير معتمد للبيع', BatchIdentityUnverified: 'بيانات التشغيلة غير مكتملة',
  ExpiryMissing: 'تاريخ الصلاحية غير مثبت', BatchExpiryConflict: 'بيانات التشغيلة والصلاحية متعارضة',
  EstablishedZero: 'الرصيد مثبت بصفر', NotEstablished: 'الرصيد غير مُثبت', ReviewRequired: 'الرصيد يحتاج مراجعة',
} as Record<string, string>)[reason ?? ''] ?? 'غير جاهز للبيع'
function ExactQuantity({ row }: { row: StockAvailabilityRow }) {
  if (row.quantityText == null) return <span className="text-muted-foreground">الرصيد غير معتمد</span>
  if (row.exactNumerator && row.exactDenominator) {
    const exact = `${row.exactNumerator}/${row.exactDenominator}`
    const readable = formatExactQuantity(row.exactNumerator, row.exactDenominator)
    return <span title={`الكمية الدقيقة: ${exact}`} className="font-mono text-xs tabular-nums" dir="ltr"><BidiText>{readable ?? exact}</BidiText> <span dir="rtl" className="font-sans">{row.unitNameAr}</span></span>
  }
  return <PackQuantityDisplay quantity={row.quantityText} unitLabel={row.unitNameAr}/>
}

export function StockAvailabilityPage() {
  const { filters, setFilters, search, setSearch } = useUrlReportFilters({ sortBy: 'product', sortDirection: 'asc' })
  const [exportError, setExportError] = useState('')
  const [printError, setPrintError] = useState('')
  const [printing, setPrinting] = useState(false)
  const [printResult, setPrintResult] = useState<{ mode: 'rows' | 'groups'; rows: StockAvailabilityRow[] | StockGroupedItem[] } | null>(null)
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const [groupDimension, setGroupDimension] = useState<StockGroupDimension | 'None'>('None')
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const stores = useReportStores()
  const request = { ...filters, search: deferredSearch }
  const report = useStockAvailability(request)
  const grouped = useStockGroups(request, groupDimension, groupDimension !== 'None')
  const data = report.data
  const columns: ColumnDef<StockAvailabilityRow>[] = [
    { id: 'product', header: 'الصنف', accessorKey: 'productNameAr', sortable: true, width: 'minmax(220px, 2fr)', className: 'max-w-[360px] whitespace-normal leading-5' },
    { id: 'store', header: 'المخزن', accessorKey: 'storeNameAr', width: '190px', className: 'whitespace-normal leading-5' },
    { id: 'quantity', header: 'الرصيد الفعلي', sortable: true, align: 'end', width: '180px', cell: ({ row }) => <ExactQuantity row={row}/> },
    { id: 'sellable', header: 'حالة البيع', width: '165px', cell: ({ row }) => row.sellable ? <span className="font-medium text-success">قابل للبيع</span> : <span className="text-warning-foreground" title={nonSellableReason(row.nonSellableReason)}>غير قابل للبيع · {nonSellableReason(row.nonSellableReason)}</span> },
    { id: 'expiry', header: 'الصلاحية', sortable: true, width: '135px', cell: ({ row }) => row.expiryDate ? <ExpiryBadge expiryDate={row.expiryDate}/> : <span className="text-muted-foreground">غير محددة</span> },
    { id: 'batchStatus', header: 'بيانات التشغيلة', width: '130px', cell: ({ row }) => row.batchStatus === 'Verified' ? 'محددة' : row.batchStatus === 'ExpiryOnly' ? 'الصلاحية فقط' : 'غير محددة' },
    { id: 'stockStatus', header: 'تأسيس الرصيد', width: '135px', cell: ({ row }) => <span className="inline-flex items-center gap-1.5 text-xs">{row.stockStatus === 'Available' ? <CheckCircle2 className="size-3.5 text-muted-foreground"/> : row.stockStatus === 'EstablishedZero' ? <CircleMinus className="size-3.5 text-muted-foreground"/> : <AlertTriangle className="size-3.5 text-warning-foreground"/>}{row.stockStatus === 'Available' ? 'رصيد فعلي' : row.stockStatus === 'EstablishedZero' ? 'مثبت بصفر' : 'غير مُثبت'}</span> },
  ]
  const columnOptions = [{ id: 'product', label: 'الصنف' }, { id: 'store', label: 'المخزن' }, { id: 'quantity', label: 'الرصيد الفعلي' }, { id: 'sellable', label: 'حالة البيع' }, { id: 'expiry', label: 'الصلاحية' }, { id: 'batch', label: 'بيانات التشغيلة' }, { id: 'status', label: 'تأسيس الرصيد' }]
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id === 'batchStatus' ? 'batch' : column.id === 'stockStatus' ? 'status' : column.id))
  const printColumns = displayedColumns.map(column => ({
    ...column,
    width: ({ product: '240px', store: '135px', quantity: '115px', sellable: '155px', expiry: '95px', batchStatus: '105px', stockStatus: '110px' } as Record<string, string>)[column.id] ?? column.width,
  }))
  const groupColumns: ColumnDef<StockGroupedItem>[] = [
    { id: 'label', header: 'المجموعة', accessorKey: 'label', className: 'font-semibold' },
    { id: 'positions', header: 'سجلات المخزون', accessorKey: 'positionCount', align: 'end', cell: ({ row }) => number(row.positionCount) },
    { id: 'available', header: 'أرصدة فعلية', accessorKey: 'availablePositionCount', align: 'end', cell: ({ row }) => number(row.availablePositionCount) },
    { id: 'sellable', header: 'أرصدة قابلة للبيع', accessorKey: 'sellablePositionCount', align: 'end', cell: ({ row }) => number(row.sellablePositionCount) },
    { id: 'zero', header: 'مثبت بصفر', accessorKey: 'establishedZeroCount', align: 'end', cell: ({ row }) => number(row.establishedZeroCount) },
    { id: 'unknown', header: 'غير محسوم', accessorKey: 'unestablishedCount', align: 'end', cell: ({ row }) => number(row.unestablishedCount) },
    { id: 'quantity', header: 'إجمالي الرصيد الفعلي', align: 'end', cell: ({ row }) => row.hasMixedUnits ? <span className="text-warning-foreground">وحدات مختلفة</span> : row.physicalQuantityText == null ? <span className="text-muted-foreground">غير مكتمل</span> : <span className="font-mono tabular-nums" dir="ltr"><BidiText>{normalizeDecimalText(row.physicalQuantityText)}</BidiText> <span className="font-sans" dir="rtl">{row.unitNameAr}</span></span> },
    { id: 'sellableQuantity', header: 'كمية قابلة للبيع', align: 'end', cell: ({ row }) => row.hasMixedUnits ? <span className="text-warning-foreground">وحدات مختلفة</span> : row.sellableQuantityText == null ? <span className="text-muted-foreground">غير مكتمل</span> : <span className="font-mono tabular-nums" dir="ltr"><BidiText>{normalizeDecimalText(row.sellableQuantityText)}</BidiText> <span className="font-sans" dir="rtl">{row.unitNameAr}</span></span> },
  ]
  const detailColumns: ColumnDef<StockAvailabilityRow>[] = [
    { id: 'product', header: 'الصنف', accessorKey: 'productNameAr', className: 'max-w-64 whitespace-normal' },
    { id: 'store', header: 'المخزن', accessorKey: 'storeNameAr' },
    { id: 'unit', header: 'الوحدة', accessorKey: 'unitNameAr' },
    { id: 'quantity', header: 'الرصيد', align: 'end', cell: ({ row }) => <ExactQuantity row={row}/> },
    { id: 'expiry', header: 'الصلاحية', cell: ({ row }) => row.expiryDate ? <ExpiryBadge expiryDate={row.expiryDate}/> : 'غير محددة' },
    { id: 'status', header: 'تأسيس الرصيد', cell: ({ row }) => row.stockStatus === 'Available' ? 'رصيد فعلي مثبت' : row.stockStatus === 'EstablishedZero' ? 'مثبت بصفر' : row.stockStatus === 'NotEstablished' ? 'غير مُثبت' : 'يحتاج مراجعة' },
    { id: 'sellable', header: 'حالة البيع', cell: ({ row }) => row.sellable ? 'قابل للبيع' : `غير قابل للبيع · ${nonSellableReason(row.nonSellableReason)}` },
  ]
  const loadGroupDetails = useCallback(async (group: StockGroupedItem, page: number, pageSize: number, signal: AbortSignal) => {
    const result = await reportsApi.stockGroupDetails({ ...request, page, pageSize }, groupDimension, group.key, signal)
    return { items: result.items, totalCount: result.totalCount }
  }, [groupDimension, request.search, request.storeId, request.status, request.expiringAfter, request.expiringBefore])
  const sortState: SortState = { columnId: filters.sortBy ?? 'product', direction: filters.sortDirection ?? 'asc' }
  const onExport = async () => { try { const file = await reportsApi.exportStock(request); saveDownload(file.blob, file.filename); setExportError('') } catch { setExportError('تعذر التصدير. لو النتائج أكتر من 10,000 سجل، ضيّق البحث أو الفلاتر.') } }
  const onExportExcel = async () => { try { const file = await reportsApi.exportStockExcel(request); saveDownload(file.blob, file.filename); setExportError('') } catch { setExportError('تعذر إنشاء ملف Excel. لو النتائج أكتر من 10,000 سجل، ضيّق البحث أو الفلاتر.') } }
  const exportGroups = async (excel: boolean) => { try { const file = excel ? await reportsApi.exportStockGroupsExcel(request, groupDimension) : await reportsApi.exportStockGroups(request, groupDimension); saveDownload(file.blob, file.filename); setExportError('') } catch { setExportError('تعذر تصدير التجميع. ضيّق البحث أو الفلاتر وجرب تاني.') } }
  const printFullResult = async () => {
    setPrinting(true); setPrintError('')
    try {
      const rows = groupDimension === 'None'
        ? await fetchAllReportPages((page, pageSize, signal) => reportsApi.stockAvailability({ ...request, page, pageSize }, signal))
        : await fetchAllReportPages((page, pageSize, signal) => reportsApi.stockGroups({ ...request, page, pageSize }, groupDimension, signal))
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
  const expiryFilterLabels: Record<string, string> = { Available: 'رصيد فعلي موجود', EstablishedZero: 'مثبت بصفر', NotEstablished: 'غير مُثبت' }
  const stockDimensionLabels: Record<StockGroupDimension, string> = { Product: 'الصنف', Store: 'المخزن', Unit: 'الوحدة', ExpiryStatus: 'حالة الصلاحية' }
  const printFilterSummary = [filters.storeId && 'مخزن محدد', filters.status && `حالة الرصيد: ${expiryFilterLabels[filters.status] ?? 'حالة محددة'}`, filters.expiringAfter && `الصلاحية من ${filters.expiringAfter}`, filters.expiringBefore && `حتى ${filters.expiringBefore}`, deferredSearch && `بحث: ${deferredSearch}`, `التجميع: ${groupDimension === 'None' ? 'تفصيلي' : stockDimensionLabels[groupDimension]}`].filter(Boolean).join(' · ')
  const printGeneratedAt = new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'short', timeZone: pharmacyTime.data?.timeZoneId ?? 'Africa/Cairo' }).format(new Date())
  const expiryPreset = (days: number) => {
    if (!pharmacyTime.data?.businessDate) return
    const today = new Date(`${pharmacyTime.data.businessDate}T00:00:00Z`)
    today.setUTCDate(today.getUTCDate() + days)
    setFilters(value => ({ ...value, expiringAfter: pharmacyTime.data.businessDate, expiringBefore: today.toISOString().slice(0,10), page: 1 }))
  }
  return <ReportWorkspace reportId="inventory.availability" title="الأرصدة والصلاحية" purpose="كل رصيد معروض بوحدته وهوية المخزون المسجلة؛ لا نجمع وحدات مختلفة في رقم واحد." filters={filters} onFiltersChange={setFilters} search={search} onSearchChange={setSearch} columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns} showPeriod={false} actions={<ReportOutputMenu onCsv={() => void (groupDimension === 'None' ? onExport() : exportGroups(false))} onExcel={() => void (groupDimension === 'None' ? onExportExcel() : exportGroups(true))} onPdf={() => void (async () => { try { const file = groupDimension === 'None' ? await reportsApi.exportStockPdf(request) : await reportsApi.exportStockGroupsPdf(request, groupDimension); saveDownload(file.blob, file.filename) } catch { setExportError('تعذر تجهيز PDF. لو النتائج أكتر من 10,000 سجل، ضيّق البحث أو الفلاتر.') } })()} onPrint={() => void printFullResult()} disabled={printing}/>} toolbarFilters={<div className="flex flex-wrap items-end gap-2"><Combobox id="stock-store" className="w-52" label="المخزن" value={filters.storeId ?? null} onChange={storeId => setFilters(value => ({ ...value, storeId: storeId ?? undefined, page: 1 }))} options={[{ value: '', label: 'كل المخازن' }, ...(stores.data ?? []).map(store => ({ value: store.id, label: `${store.nameAr}${store.isPrimary ? ' · الرئيسي' : ''}` }))]} placeholder="كل المخازن" searchPlaceholder="ابحث عن مخزن"/><Combobox id="stock-status" className="w-48" label="حالة الرصيد" value={filters.status ?? null} onChange={status => setFilters(value => ({ ...value, status: status ?? undefined, page: 1 }))} options={[{ value: '', label: 'كل الحالات' }, { value: 'Available', label: 'رصيد فعلي موجود' }, { value: 'EstablishedZero', label: 'مثبت بصفر' }, { value: 'NotEstablished', label: 'غير مُثبت' }]} placeholder="كل الحالات" searchPlaceholder="ابحث عن حالة"/><Combobox id="stock-group" className="w-48" label="تجميع النتائج" value={groupDimension} onChange={value => { setGroupDimension((value as StockGroupDimension | null) ?? 'None'); setFilters(current => ({ ...current, page: 1 })) }} options={[{ value: 'None', label: 'الأرصدة بالتفصيل' }, { value: 'Product', label: 'حسب الصنف' }, { value: 'Store', label: 'حسب المخزن' }, { value: 'Unit', label: 'حسب الوحدة' }, { value: 'ExpiryStatus', label: 'حسب حالة الصلاحية' }]} placeholder="تجميع النتائج" searchPlaceholder="ابحث عن تجميع"/><div className="flex items-center gap-1" role="group" aria-label="الصلاحية خلال"><span className="px-1 text-xs text-muted-foreground">الصلاحية خلال</span>{[30,60,90,180].map(days => <Button key={days} size="sm" variant="outline" className="h-8 px-2 text-xs" aria-pressed={Boolean(filters.expiringBefore)} onClick={() => expiryPreset(days)}>{days} يوم</Button>)}{filters.expiringBefore && <Button size="sm" variant="ghost" className="h-8 px-2 text-xs" onClick={() => setFilters(value => ({ ...value, expiringAfter: undefined, expiringBefore: undefined, page: 1 }))}>مسح</Button>}</div></div>} printDocument={printResult?.mode === 'rows' ? <ReportPrintDocument title="الأرصدة والصلاحية" filters={printFilterSummary} generatedAt={printGeneratedAt} note="الكميات الدقيقة حسب وحدة كل رصيد؛ لا يتم جمع العبوات المختلفة." columns={printColumns} rows={printResult.rows as StockAvailabilityRow[]} totals={<span>الأرصدة المطابقة: {number(data?.totalCount ?? 0)} · المتاحة: {number(data?.availableCount ?? 0)} · المثبتة بصفر: {number(data?.establishedZeroCount ?? 0)}</span>}/> : printResult?.mode === 'groups' ? <ReportPrintDocument title="الأرصدة حسب المجموعة" filters={printFilterSummary} generatedAt={printGeneratedAt} note="إجماليات الكميات لا تُجمع عند اختلاف الوحدات." columns={groupColumns} rows={printResult.rows as StockGroupedItem[]} totals={<span>السجلات: {number(grouped.data?.filteredPositionCount ?? 0)} · المتاح: {number(grouped.data?.availablePositionCount ?? 0)} · القابل للبيع: {number(grouped.data?.sellablePositionCount ?? 0)} · المثبت بصفر: {number(grouped.data?.establishedZeroCount ?? 0)}</span>}/> : null}>
    {exportError && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{exportError}</p>}
    {printError && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{printError}</p>}
    {printing && !printResult && <p role="status" className="text-xs text-muted-foreground">جاري تجهيز كامل النتائج للطباعة…</p>}

    <div className="grid grid-cols-2 gap-2 sm:grid-cols-4"><Card><CardContent className="py-2.5 sm:py-3"><p className="text-xs text-muted-foreground">سجلات المخزون</p><p className="mt-1 text-lg font-bold tabular-nums">{data ? number(data.totalCount) : '—'}</p></CardContent></Card><Card><CardContent className="py-2.5 sm:py-3"><p className="text-xs text-muted-foreground">أرصدة فعلية</p><p className="mt-1 text-lg font-bold tabular-nums">{data ? number(data.availableCount) : '—'}</p></CardContent></Card><Card><CardContent className="py-2.5 sm:py-3"><p className="text-xs text-muted-foreground">قابلة للبيع</p><p className="mt-1 text-lg font-bold tabular-nums">{data ? number(data.sellableCount) : '—'}</p></CardContent></Card><Card><CardContent className="py-2.5 sm:py-3"><p className="text-xs text-muted-foreground">مثبتة بصفر</p><p className="mt-1 text-lg font-bold tabular-nums">{data ? number(data.establishedZeroCount) : '—'}</p></CardContent></Card></div>
    {groupDimension === 'None' ? <Card><CardContent className="space-y-3 p-0"><div className="flex items-center justify-between px-4 pt-4"><div><h2 className="text-sm font-bold">حالة كل صنف في المخزن</h2><p className="mt-1 text-xs text-muted-foreground">المجموع على مستوى التقرير هو عدد سجلات المخزون فقط؛ الكميات تظل منفصلة حسب الوحدة.</p></div>{report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث…</span>}</div><div className="hidden sm:block"><DataTable columns={displayedColumns} data={data?.items ?? []} isLoading={report.isLoading} error={null} sort={sortState} onSortChange={sort => setFilters(value => ({ ...value, sortBy: sort.columnId, sortDirection: sort.direction, page: 1 }))} getRowId={row => `${row.productId}:${row.storeId}:${row.unitId}:${row.expiryDate ?? 'none'}`} emptyTitle="مفيش أرصدة مطابقة" emptyDescription="جرّب تعديل البحث أو فلاتر المخزن والصلاحية."/></div><div className="space-y-2 px-3 sm:hidden">{report.isLoading ? <p role="status" className="py-8 text-center text-sm text-muted-foreground">جاري تحميل الأرصدة…</p> : data?.items.length ? data.items.map(row => <article key={`${row.productId}:${row.storeId}:${row.unitId}:${row.expiryDate ?? 'none'}`} className="space-y-2 rounded-md border border-border p-3"><p className="text-sm font-semibold leading-5">{row.productNameAr}</p><p className="text-xs text-muted-foreground">{row.storeNameAr} · {row.unitNameAr}</p><div className="flex flex-wrap items-center justify-between gap-2"><span className="text-sm font-semibold"><ExactQuantity row={row}/></span>{row.expiryDate ? <ExpiryBadge expiryDate={row.expiryDate}/> : <span className="text-xs text-muted-foreground">صلاحية غير محددة</span>}</div><p className="text-xs text-muted-foreground">حالة الرصيد: {row.stockStatus === 'Available' ? 'رصيد فعلي مثبت' : row.stockStatus === 'EstablishedZero' ? 'مثبت بصفر' : 'غير مُثبت'} · {row.sellable ? 'قابل للبيع' : `غير قابل للبيع: ${nonSellableReason(row.nonSellableReason)}`} · {row.batchStatus === 'Verified' ? 'بيانات التشغيلة محددة' : row.batchStatus === 'ExpiryOnly' ? 'الصلاحية فقط' : 'بيانات التشغيلة غير محددة'}</p></article>) : <p className="py-8 text-center text-sm text-muted-foreground">مفيش أرصدة مطابقة. جرّب تعديل البحث أو الفلاتر.</p>}</div><Pagination pageIndex={(data?.page ?? 1)-1} pageSize={data?.pageSize ?? filters.pageSize ?? 25} totalCount={data?.totalCount ?? 0} onPageChange={page => setFilters(value => ({ ...value, page: page+1 }))} onPageSizeChange={pageSize => setFilters(value => ({ ...value, page: 1, pageSize }))}/></CardContent></Card> : <GroupedReportTable title="الأرصدة حسب التجميع" groups={grouped.data?.items ?? []} columns={groupColumns} groupPage={grouped.data?.page ?? filters.page ?? 1} groupPageSize={grouped.data?.pageSize ?? filters.pageSize ?? 25} totalGroups={grouped.data?.totalGroupCount ?? 0} onGroupPageChange={page => setFilters(value => ({ ...value, page }))} onGroupPageSizeChange={pageSize => setFilters(value => ({ ...value, page: 1, pageSize }))} scopeKey={`${JSON.stringify(request)}:${groupDimension}`} isLoading={grouped.isLoading || grouped.isFetching} error={grouped.error as Error | null} onRetry={() => void grouped.refetch()} detailColumns={detailColumns} loadDetails={loadGroupDetails} emptyTitle="مفيش مجموعات مطابقة" emptyDescription="غيّر الفلاتر أو اختار تجميع تاني."/>}
  </ReportWorkspace>
}
