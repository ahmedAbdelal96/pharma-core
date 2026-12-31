import { useEffect, useState } from 'react'
import { Button, Card, CardContent, Combobox, DataTable, ExpiryBadge, Input, Pagination, PackQuantityDisplay, BidiText } from '@/common/components'
import type { ColumnDef, SortState } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { reportsApi } from '../services/reports.api'
import { useExpiryReport, useReportStores } from '../hooks/use-reports'
import type { ExpiryReportRow } from '../types/reports.types'
import { ReportWorkspace, saveDownload, useReportSearch, useUrlReportFilters } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { formatExactQuantity } from '../utils/exact-quantity-display'
import { R13Actions } from '../components/InventoryR13Shared'

const number = (value: number) => new Intl.NumberFormat('ar-EG-u-nu-latn').format(value)
const bucketLabels: Record<string, string> = { Expired: 'منتهية', NearExpiry: 'قربت تنتهي', UnknownExpiry: 'بدون تاريخ مثبت', Valid: 'سارية' }
const bucketClass: Record<string, string> = { Expired: 'font-medium text-destructive', NearExpiry: 'font-medium text-warning-foreground', UnknownExpiry: 'text-muted-foreground', Valid: 'text-success' }

function ExactQuantity({ row }: { row: ExpiryReportRow }) {
  if (row.quantityText == null) return <span className="text-muted-foreground">الرصيد غير معتمد</span>
  if (row.exactNumerator && row.exactDenominator && row.exactDenominator !== '1') {
    const exact = `${row.exactNumerator}/${row.exactDenominator}`
    return <span title={`الكمية الدقيقة: ${exact}`} className="font-mono text-xs tabular-nums" dir="ltr"><BidiText>{formatExactQuantity(row.exactNumerator, row.exactDenominator) ?? exact}</BidiText> <span dir="rtl" className="font-sans">{row.unitNameAr}</span></span>
  }
  return <PackQuantityDisplay quantity={row.quantityText} unitLabel={row.unitNameAr}/>
}

export function ExpiryReportPage() {
  const { filters, setFilters, search, setSearch } = useUrlReportFilters({ bucket: 'NearExpiry', horizonDays: 180, sortBy: 'expiry', sortDirection: 'asc' })
  const [exportError, setExportError] = useState('')
  const [printing, setPrinting] = useState(false)
  const [printRows, setPrintRows] = useState<ExpiryReportRow[] | null>(null)
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const deferredSearch = useReportSearch(search)
  const stores = useReportStores()
  const user = useCurrentUser()
  const permissions = user.data?.permissions ?? []
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const request = { ...filters, search: deferredSearch }
  const report = useExpiryReport(request)
  const data = report.data
  const summary = data?.summary

  const columns: ColumnDef<ExpiryReportRow>[] = [
    { id: 'product', header: 'الصنف', accessorKey: 'productNameAr', sortable: true, width: 'minmax(220px, 2fr)', className: 'max-w-[360px] whitespace-normal leading-5' },
    { id: 'store', header: 'المخزن', accessorKey: 'storeNameAr', width: '150px', className: 'whitespace-normal leading-5' },
    { id: 'quantity', header: 'الكمية', sortable: true, align: 'end', width: '160px', cell: ({ row }) => <ExactQuantity row={row}/> },
    { id: 'expiry', header: 'تاريخ الصلاحية', sortable: true, width: '140px', cell: ({ row }) => row.expiryDate ? <ExpiryBadge expiryDate={row.expiryDate}/> : <span className="text-muted-foreground">غير مثبت</span> },
    { id: 'daysRemaining', header: 'المتبقي', align: 'end', width: '110px', cell: ({ row }) => row.daysRemaining == null ? <span className="text-muted-foreground">غير معروف</span> : row.daysRemaining < 0 ? <span className="font-medium text-destructive">منتهي من {number(-row.daysRemaining)} يوم</span> : `${number(row.daysRemaining)} يوم` },
    { id: 'bucket', header: 'حالة الصلاحية', width: '135px', cell: ({ row }) => <span className={bucketClass[row.bucket]}>{bucketLabels[row.bucket] ?? row.bucket}</span> },
    { id: 'batch', header: 'رقم التشغيلة', width: '140px', cell: ({ row }) => row.batchReference ? <BidiText>{row.batchReference}</BidiText> : <span className="text-muted-foreground">غير مسجلة</span> },
    { id: 'sellable', header: 'حالة البيع', width: '130px', cell: ({ row }) => row.sellable ? <span className="font-medium text-success">قابل للبيع</span> : <span className="text-warning-foreground">غير قابل للبيع</span> },
    ...(data?.supplierIncluded ? [{ id: 'supplier', header: 'المورد (آخر استلام مرحّل)', width: '190px', className: 'whitespace-normal leading-5', cell: ({ row }: { row: ExpiryReportRow }) => row.supplierNameAr ? <span>{row.supplierNameAr}{row.supplierCount != null && row.supplierCount > 1 ? ` (و${number(row.supplierCount - 1)} مورد آخر)` : ''}</span> : <span className="text-muted-foreground">غير مثبت من استلام مرحّل</span> } as ColumnDef<ExpiryReportRow>] : []),
    { id: 'actions', header: 'إجراءات', width: '260px', cell: ({ row }) => <R13Actions actions={row.actions} /> },
    ...(data?.costIncluded ? [{ id: 'cost', header: 'قيمة التكلفة المعروفة', align: 'end', width: '170px', cell: ({ row }: { row: ExpiryReportRow }) => row.knownCostValueText == null ? <span className="text-muted-foreground">غير محسومة</span> : <span className="tabular-nums"><BidiText>{row.knownCostValueText}</BidiText> ج.م{row.costStatus === 'Partial' ? ' (جزئية)' : ''}</span> } as ColumnDef<ExpiryReportRow>] : []),
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: String(column.header) }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  const download = async (run: () => Promise<{ blob: Blob; filename: string }>, label: string) => {
    try { const file = await run(); saveDownload(file.blob, file.filename); setExportError('') }
    catch { setExportError(`تعذر ${label}. لو النتائج أكتر من 10,000 سجل، ضيّق البحث أو الفترة.`) }
  }
  const printFullResult = async () => {
    setPrinting(true); setExportError('')
    try {
      const first = await reportsApi.expiryReport({ ...request, page: 1, pageSize: 100 })
      if (first.summary.totalCount > 10_000) throw new Error('النتائج أكبر من حد الطباعة الآمن (10,000 سجل). ضيّق الفلاتر.')
      const rows = [...first.items]
      for (let page = 2; rows.length < first.summary.totalCount; page++)
        rows.push(...(await reportsApi.expiryReport({ ...request, page, pageSize: 100 })).items)
      setPrintRows(rows)
    } catch (error) { setExportError(error instanceof Error ? error.message : 'تعذر تجهيز كامل النتائج للطباعة.') }
    finally { setPrinting(false) }
  }
  useEffect(() => {
    if (!printRows) return
    const clearAfterPrint = () => setPrintRows(null)
    window.addEventListener('afterprint', clearAfterPrint, { once: true })
    window.print()
    return () => window.removeEventListener('afterprint', clearAfterPrint)
  }, [printRows])

  const setBucket = (bucket: string) => setFilters(value => ({ ...value, bucket, page: 1, ...(bucket === 'UnknownExpiry' ? { expiryFrom: undefined, expiryTo: undefined } : {}) }))
  const summaryCards = [
    { bucket: 'Expired', label: 'منتهية الصلاحية', value: summary?.expiredCount },
    { bucket: 'NearExpiry', label: `قربت تنتهي حتى ${data?.horizonEndDate ?? ''}`, value: summary?.nearExpiryCount },
    { bucket: 'UnknownExpiry', label: 'بدون تاريخ صلاحية مثبت', value: summary?.unknownExpiryCount },
    { bucket: 'Valid', label: 'سارية بعد الفترة', value: summary?.validCount },
  ]
  const filterSummary = [
    `الحالة: ${filters.bucket === 'All' ? 'كل الحالات' : bucketLabels[filters.bucket ?? ''] ?? filters.bucket}`,
    data && `تاريخ العمل: ${data.businessDate} (${data.timeZoneId})`,
    data && `نهاية فترة قرب الانتهاء: ${data.horizonEndDate}`,
    filters.expiryFrom && `الصلاحية من ${filters.expiryFrom}`,
    filters.expiryTo && `حتى ${filters.expiryTo}`,
    filters.storeId && 'مخزن محدد',
    deferredSearch && `بحث: ${deferredSearch}`,
    filters.includeZero && 'شامل المثبت بصفر',
  ].filter(Boolean).join(' · ')
  const generatedAt = new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'short', timeZone: data?.timeZoneId ?? 'Africa/Cairo' }).format(new Date())
  const sortState: SortState = { columnId: filters.sortBy ?? 'expiry', direction: filters.sortDirection ?? 'asc' }

  return <ReportWorkspace reportId="inventory.expiry" title="تقرير الصلاحية والتشغيلات"
    purpose="الأصناف المنتهية وقربت تنتهي بالكمية والوحدة والتشغيلة عشان تتصرف فيها قبل انتهائها؛ الكميات بوحدة كل رصيد ولا تُجمع وحدات مختلفة."
    filters={filters} onFiltersChange={setFilters} search={search} onSearchChange={setSearch}
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns} showPeriod={false}
    actions={canExport ? <ReportOutputMenu sensitive
      onCsv={() => void download(() => reportsApi.exportExpiry(request), 'تصدير CSV')}
      onExcel={() => void download(() => reportsApi.exportExpiryExcel(request), 'إنشاء ملف Excel')}
      onPdf={() => void download(() => reportsApi.exportExpiryPdf(request), 'إنشاء ملف PDF')}
      onPrint={() => void printFullResult()} disabled={printing}/> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <Combobox id="expiry-store" className="w-52" label="المخزن" value={filters.storeId ?? null}
        onChange={storeId => setFilters(value => ({ ...value, storeId: storeId ?? undefined, page: 1 }))}
        options={[{ value: '', label: 'كل المخازن' }, ...(stores.data ?? []).map(store => ({ value: store.id, label: `${store.nameAr}${store.isPrimary ? ' · الرئيسي' : ''}` }))]}
        placeholder="كل المخازن" searchPlaceholder="ابحث عن مخزن"/>
      <Combobox id="expiry-bucket" className="w-52" label="حالة الصلاحية" value={filters.bucket ?? 'NearExpiry'}
        onChange={bucket => setBucket(bucket ?? 'NearExpiry')}
        options={[{ value: 'All', label: 'كل الحالات' }, { value: 'Expired', label: 'منتهية' }, { value: 'NearExpiry', label: 'قربت تنتهي' }, { value: 'UnknownExpiry', label: 'بدون تاريخ مثبت' }, { value: 'Valid', label: 'سارية بعد الفترة' }]}
        placeholder="حالة الصلاحية" searchPlaceholder="ابحث عن حالة"/>
      <div className="flex items-center gap-1" role="group" aria-label="قرب الانتهاء خلال">
        <span className="px-1 text-xs text-muted-foreground">قربت تنتهي خلال</span>
        {[30, 60, 90, 180, 365].map(days => <Button key={days} size="sm" variant={filters.horizonDays === days && !filters.expiryTo ? 'default' : 'outline'} className="h-8 px-2 text-xs"
          aria-pressed={filters.horizonDays === days && !filters.expiryTo}
          onClick={() => setFilters(value => ({ ...value, horizonDays: days, expiryFrom: undefined, expiryTo: undefined, page: 1 }))}>{days === 180 ? '6 شهور' : days === 365 ? 'سنة' : `${days} يوم`}</Button>)}
      </div>
      <label className="grid gap-1 text-xs text-muted-foreground">الصلاحية من
        <Input type="date" className="h-9 w-40" value={filters.expiryFrom ?? ''} disabled={filters.bucket === 'UnknownExpiry'}
          onChange={event => setFilters(value => ({ ...value, expiryFrom: event.target.value || undefined, page: 1 }))}/></label>
      <label className="grid gap-1 text-xs text-muted-foreground">الصلاحية إلى
        <Input type="date" className="h-9 w-40" value={filters.expiryTo ?? ''} disabled={filters.bucket === 'UnknownExpiry'}
          onChange={event => setFilters(value => ({ ...value, expiryTo: event.target.value || undefined, page: 1 }))}/></label>
      <label className="flex h-9 items-center gap-2 text-xs">
        <input type="checkbox" checked={Boolean(filters.includeZero)}
          onChange={event => setFilters(value => ({ ...value, includeZero: event.target.checked || undefined, page: 1 }))}/>
        شامل الأرصدة المثبتة بصفر</label>
    </div>}
    printDocument={printRows ? <ReportPrintDocument title="تقرير الصلاحية والتشغيلات" filters={filterSummary} generatedAt={generatedAt}
      note="الكميات الدقيقة حسب وحدة كل رصيد؛ لا يتم جمع العبوات المختلفة. التكلفة غير المحسومة لا تظهر كصفر."
      columns={displayedColumns} rows={printRows}
      totals={<span>المطابق للفلاتر: {number(summary?.totalCount ?? 0)} · منتهية: {number(summary?.expiredCount ?? 0)} · قربت تنتهي: {number(summary?.nearExpiryCount ?? 0)} · بدون تاريخ مثبت: {number(summary?.unknownExpiryCount ?? 0)}{data?.costIncluded ? ` · قيمة التكلفة المعروفة: ${summary?.knownCostValueText ?? 'غير محسومة'} ج.م` : ''}</span>}/> : null}>
    {exportError && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{exportError}</p>}
    {report.isError && <div role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">
      تعذر تحميل تقرير الصلاحية. <Button size="sm" variant="ghost" className="h-7 px-2 text-xs" onClick={() => void report.refetch()}>حاول تاني</Button></div>}
    {printing && !printRows && <p role="status" className="text-xs text-muted-foreground">جاري تجهيز كامل النتائج للطباعة…</p>}
    {!canExport && <p className="text-xs text-muted-foreground">التصدير والطباعة غير متاحين لصلاحيات حسابك الحالية.</p>}

    <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
      {summaryCards.map(card => <button key={card.bucket} type="button" onClick={() => setBucket(card.bucket)} aria-pressed={filters.bucket === card.bucket} className="text-start">
        <Card className={filters.bucket === card.bucket ? 'border-primary' : undefined}><CardContent className="py-2.5 sm:py-3">
          <p className="text-xs text-muted-foreground">{card.label}</p>
          <p className="mt-1 text-lg font-bold tabular-nums">{card.value == null ? '—' : number(card.value)}</p>
        </CardContent></Card></button>)}
    </div>
    {data?.costIncluded && <p className="text-xs text-muted-foreground">
      قيمة التكلفة المعروفة للنتائج المطابقة: {summary?.knownCostValueText == null ? 'غير محسومة' : `${summary.knownCostValueText} ج.م`}
      {' '}· تكلفة معروفة {number(summary?.knownCostCount ?? 0)} · جزئية {number(summary?.partialCostCount ?? 0)} · غير محسومة {number(summary?.unknownCostCount ?? 0)} (غير المحسومة لا تُحسب صفرًا)
    </p>}

    <Card><CardContent className="space-y-3 p-0">
      <div className="flex items-center justify-between px-4 pt-4">
        <div><h2 className="text-sm font-bold">الأصناف حسب تاريخ الصلاحية</h2>
        <p className="mt-1 text-xs text-muted-foreground">الأقرب انتهاءً الأول. الأصناف اللي مش بتتعامل بتاريخ صلاحية لا تظهر هنا.</p></div>
        {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث…</span>}
      </div>
      <div className="hidden sm:block">
        <DataTable columns={displayedColumns} data={data?.items ?? []} isLoading={report.isLoading} error={null}
          sort={sortState} onSortChange={sort => setFilters(value => ({ ...value, sortBy: sort.columnId, sortDirection: sort.direction, page: 1 }))}
          getRowId={row => row.stockIdentityId}
          emptyTitle="مفيش أصناف مطابقة" emptyDescription="جرّب تغيير حالة الصلاحية أو الفترة أو البحث."/>
      </div>
      <div className="space-y-2 px-3 sm:hidden">
        {report.isLoading ? <p role="status" className="py-8 text-center text-sm text-muted-foreground">جاري تحميل تقرير الصلاحية…</p>
          : data?.items.length ? data.items.map(row => <article key={row.stockIdentityId} className="space-y-2 rounded-md border border-border p-3">
            <p className="text-sm font-semibold leading-5">{row.productNameAr}</p>
            <p className="text-xs text-muted-foreground">{row.storeNameAr} · {row.batchReference ? `تشغيلة ${row.batchReference}` : 'تشغيلة غير مسجلة'}{row.supplierNameAr ? ` · ${row.supplierNameAr}` : ''}</p>
            <div className="flex flex-wrap items-center justify-between gap-2"><span className="text-sm font-semibold"><ExactQuantity row={row}/></span>
              {row.expiryDate ? <ExpiryBadge expiryDate={row.expiryDate}/> : <span className="text-xs text-muted-foreground">صلاحية غير مثبتة</span>}</div>
            <p className="text-xs"><span className={bucketClass[row.bucket]}>{bucketLabels[row.bucket]}</span>
              {row.daysRemaining != null && <span className="text-muted-foreground"> · {row.daysRemaining < 0 ? `منتهي من ${number(-row.daysRemaining)} يوم` : `متبقي ${number(row.daysRemaining)} يوم`}</span>}
              <span className="text-muted-foreground"> · {row.sellable ? 'قابل للبيع' : 'غير قابل للبيع'}</span>
              {data.costIncluded && <span className="text-muted-foreground"> · التكلفة: {row.knownCostValueText == null ? 'غير محسومة' : `${row.knownCostValueText} ج.م`}</span>}</p>
          </article>)
          : <p className="py-8 text-center text-sm text-muted-foreground">مفيش أصناف مطابقة. جرّب تغيير حالة الصلاحية أو الفترة أو البحث.</p>}
      </div>
      <Pagination pageIndex={(data?.page ?? 1) - 1} pageSize={data?.pageSize ?? filters.pageSize ?? 25} totalCount={summary?.totalCount ?? 0}
        onPageChange={page => setFilters(value => ({ ...value, page: page + 1 }))}
        onPageSizeChange={pageSize => setFilters(value => ({ ...value, page: 1, pageSize }))}/>
    </CardContent></Card>
  </ReportWorkspace>
}
