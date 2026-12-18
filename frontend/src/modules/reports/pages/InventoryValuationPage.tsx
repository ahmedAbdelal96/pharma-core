import { useEffect, useMemo, useState } from 'react'
import { BidiText, Card, CardContent, Combobox, DataTable, Input, Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import type { ReportFilters } from '../services/reports.api'
import { reportsApi } from '../services/reports.api'
import { useInventoryValuation, useReportStores } from '../hooks/use-reports'
import type { InventoryValuationLayer } from '../types/reports.types'
import { ReportWorkspace, saveDownload } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { formatExactQuantity } from '../utils/exact-quantity-display'
import { inventoryValuationSummary } from '../utils/inventory-valuation-state'

const count = (value: number) => new Intl.NumberFormat('ar-EG-u-nu-latn').format(value)
const costStatusLabels: Record<string, string> = { Verified: 'تكلفة معروفة', VerifiedZero: 'صفر تكلفة مؤكد', Partial: 'تكلفة جزئية', Unknown: 'تكلفة غير محسومة', Unavailable: 'التكلفة غير متاحة' }
const nonSellableReason = (reason?: string | null) => ({
  Expired: 'منتهي الصلاحية', InactiveStore: 'المخزن غير نشط', LegacyEvidenceOnly: 'رصيد مرحلي غير معتمد للبيع',
  BatchIdentityUnverified: 'بيانات التشغيلة غير مكتملة', ExpiryMissing: 'تاريخ الصلاحية غير مثبت',
  BatchExpiryConflict: 'بيانات التشغيلة والصلاحية متعارضة', EstablishedZero: 'الرصيد مثبت بصفر',
  NotEstablished: 'الرصيد غير مُثبت', UnresolvedUnit: 'وحدة الصنف تحتاج مراجعة', UnresolvedStore: 'المخزن يحتاج مراجعة',
  BlockedPendingApproval: 'الرصيد محتاج اعتماد', Draft: 'المخزن غير نشط', Inactive: 'المخزن غير نشط', Unknown: 'سبب عدم الإتاحة غير معروف',
} as Record<string, string>)[reason ?? ''] ?? 'غير جاهز للبيع'

export function InventoryValuationPage() {
  const [filters, setFilters] = useState<ReportFilters>({ page: 1, pageSize: 25, sortBy: 'product', sortDirection: 'asc' })
  const [search, setSearch] = useState('')
  const [exporting, setExporting] = useState(false)
  const [exportError, setExportError] = useState('')
  const [printRows, setPrintRows] = useState<InventoryValuationLayer[] | null>(null)
  const stores = useReportStores()
  const isHistorical = Boolean(filters.asOfBusinessDate)
  const report = useInventoryValuation({ ...filters, search: search.trim() || undefined })
  const data = report.data
  const summary = inventoryValuationSummary(data)
  const valuationAvailable = summary?.available === true
  const columns: ColumnDef<InventoryValuationLayer>[] = useMemo(() => [
    { id: 'product', header: 'الصنف', accessorKey: 'productNameAr', className: 'min-w-44 whitespace-normal' },
    { id: 'store', header: 'المخزن', accessorKey: 'storeNameAr', width: '150px' },
    { id: 'quantity', header: 'الرصيد المتبقي', align: 'end', width: '150px', cell: ({ row }) => <span dir="ltr" className="font-mono text-xs tabular-nums">{formatExactQuantity(row.remainingQuantityNumerator, row.remainingQuantityDenominator) ?? `${row.remainingQuantityNumerator}/${row.remainingQuantityDenominator}`} <span dir="rtl" className="font-sans">{row.unitNameAr}</span></span> },
    { id: 'expiry', header: 'الصلاحية', width: '110px', cell: ({ row }) => row.expiryDate ?? 'غير محددة' },
    { id: 'costStatus', header: 'حالة التكلفة', accessorKey: 'costStatus', width: '120px', cell: ({ row }) => row.costStatus === 'VerifiedZero' ? 'صفر مؤكد' : row.costStatus === 'Verified' ? 'معروفة' : row.costStatus === 'Partial' ? 'جزئية' : 'غير معروفة' },
    { id: 'value', header: 'قيمة متبقية معروفة', align: 'end', width: '150px', cell: ({ row }) => row.remainingValueText == null ? 'غير محسومة' : <span dir="ltr" className="font-mono tabular-nums">{row.remainingValueText} ج.م</span> },
    { id: 'sellable', header: isHistorical ? 'أهلية البيع' : 'حالة البيع', width: '150px', cell: ({ row }) => row.sellable == null ? 'غير متاحة تاريخيًا' : row.sellable ? 'قابل للبيع' : `غير قابل للبيع · ${nonSellableReason(row.nonSellableReason)}` },
    { id: 'source', header: 'مرجع الطبقة', accessorKey: 'sourceDocumentId', className: 'max-w-48 truncate font-mono text-xs' },
  ], [isHistorical])
  const printColumns: ColumnDef<InventoryValuationLayer>[] = useMemo(() => {
    const printWidths: Record<string, string> = { product: '18%', store: '15%', quantity: '18%', expiry: '10%', costStatus: '12%', value: '15%', sellable: '12%' }
    return columns.filter(column => column.id !== 'source' && (!isHistorical || column.id !== 'sellable')).map(column => ({ ...column, width: printWidths[column.id] }))
  }, [columns, isHistorical])
  const update = (changes: Partial<ReportFilters>) => setFilters(current => ({ ...current, ...changes, page: 1 }))
  const csv = async () => {
    setExporting(true); setExportError('')
    try { const file = await reportsApi.exportInventoryValuation({ ...filters, search: search.trim() || undefined }); saveDownload(file.blob, file.filename) }
    catch { setExportError('تعذر تصدير CSV. ضيّق البحث أو اختر مخزنًا.') }
    finally { setExporting(false) }
  }
  const excel = async () => {
    setExporting(true); setExportError('')
    try { const file = await reportsApi.exportInventoryValuationXlsx({ ...filters, search: search.trim() || undefined }); saveDownload(file.blob, file.filename) }
    catch { setExportError('تعذر تصدير Excel. ضيّق البحث أو اختر مخزنًا.') }
    finally { setExporting(false) }
  }
  const print = async () => {
    setExporting(true); setExportError('')
    try {
      if ((data?.totalCount ?? 0) > 10_000) throw new Error('النتائج أكبر من حد الطباعة 10,000 طبقة. ضيّق البحث أو اختر مخزنًا.')
      const rows: InventoryValuationLayer[] = []
      const total = data?.totalCount ?? 0
      for (let page = 1; rows.length < total; page++) rows.push(...(await reportsApi.inventoryValuation({ ...filters, search: search.trim() || undefined, page, pageSize: 100 })).items)
      setPrintRows(rows)
      window.setTimeout(() => window.print(), 80)
    } catch (error) { setExportError(error instanceof Error ? error.message : 'تعذر تجهيز التقييم للطباعة.') }
    finally { setExporting(false) }
  }
  useEffect(() => { const clear = () => setPrintRows(null); window.addEventListener('afterprint', clear); return () => window.removeEventListener('afterprint', clear) }, [])
  return <ReportWorkspace reportId="inventory.valuation" title={filters.asOfBusinessDate ? 'تقييم المخزون بتاريخ سابق' : 'تقييم المخزون الحالي'} purpose="قيمة طبقات التكلفة المعروفة فقط. التكلفة المجهولة لا تظهر بصفر؛ التقييم بتاريخ سابق متاح من بدء حفظ لقطات التكلفة." showPeriod={false} filters={filters} onFiltersChange={value => setFilters(current => ({ ...current, ...value }))} search={search} onSearchChange={setSearch} actions={<ReportOutputMenu onCsv={() => void csv()} onExcel={() => void excel()} onPrint={() => void print()} disabled={exporting || !data?.totalCount}/>} toolbarFilters={<div className="flex min-w-0 flex-wrap items-end gap-2">
    <Combobox id="valuation-store" label="المخزن" className="w-56" value={filters.storeId ?? null} onChange={storeId => update({ storeId: storeId ?? undefined })} options={[{ value: '', label: 'كل المخازن' }, ...(stores.data ?? []).map(store => ({ value: store.id, label: store.nameAr }))]} placeholder="كل المخازن" searchPlaceholder="ابحث عن مخزن"/>
    <Combobox id="valuation-status" label="حالة التكلفة" className="w-48" value={filters.costStatus ?? null} onChange={costStatus => update({ costStatus: costStatus ?? undefined })} options={[{ value: '', label: 'كل الحالات' }, ...Object.entries(costStatusLabels).map(([value, label]) => ({ value, label }))]} placeholder="كل الحالات" searchPlaceholder="ابحث عن حالة"/>
    <label className="grid w-44 gap-1 text-xs font-medium" htmlFor="valuation-as-of">تقييم حتى تاريخ<Input id="valuation-as-of" type="date" value={filters.asOfBusinessDate ?? ''} onChange={event => update({ asOfBusinessDate: event.target.value || undefined })}/></label>
  </div>} printDocument={printRows ? <ReportPrintDocument title={filters.asOfBusinessDate ? 'تقييم المخزون بتاريخ سابق' : 'تقييم المخزون الحالي'} period={`حتى ${data?.asOfBusinessDate ?? ''}`} filters={`${filters.storeId ? 'مخزن محدد' : 'كل المخازن'} · ${filters.costStatus ? costStatusLabels[filters.costStatus] ?? 'حالة تكلفة أخرى' : 'كل حالات التكلفة'}${search.trim() ? ` · بحث ${search.trim()}` : ''}`} generatedAt={new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'Africa/Cairo' }).format(new Date())} note={data?.historicalValuationStatus} columns={printColumns} rows={printRows} totals={<span>{data?.isHistorical && !data.historicalValuationAvailable ? 'لا توجد لقطة تكلفة محفوظة لهذا التاريخ.' : <>قيمة معروفة {data?.knownValueText ?? '0'} ج.م · طبقات معروفة {count(data?.knownLayerCount ?? 0)} · غير معروفة أو جزئية {count(data?.unknownLayerCount ?? 0)}</>}</span>}/> : null}>
    {data && summary?.available && <section className="grid gap-2 sm:grid-cols-3" aria-label="ملخص التقييم الحالي"><Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">قيمة تكلفة متبقية معروفة</p><p className="mt-1 text-xl font-bold tabular-nums" dir="ltr">{summary.knownValueText} ج.م</p></CardContent></Card><Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">طبقات بتكلفة معروفة</p><p className="mt-1 text-xl font-bold tabular-nums">{count(summary.knownLayerCount)}</p></CardContent></Card><Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">طبقات جزئية أو غير محسومة</p><p className="mt-1 text-xl font-bold tabular-nums">{count(summary.unknownLayerCount)}</p></CardContent></Card></section>}
    <p className="text-xs text-warning-foreground">{data?.historicalValuationStatus ?? 'التقييم يعرض الطبقات المتبقية الحالية فقط؛ الرصيد القابل للبيع يُحسب من أهلية المخزون المعتمدة.'}</p>
    {exportError && <p role="alert" className="text-sm text-destructive">{exportError}</p>}
    <Card><CardContent className="space-y-3 p-3"><div><h2 className="font-semibold">طبقات التكلفة المتبقية</h2><p className="text-xs text-muted-foreground">كل صف يخص طبقة ووحدة محددة. القيمة المعروفة لا تشمل التكلفة المجهولة ولا تعني إجمالي قيمة كل المخزون.</p></div><div className="hidden sm:block"><DataTable columns={columns} data={data?.items ?? []} getRowId={row => row.costLayerId} isLoading={report.isLoading} error={report.error as Error | null} onRetry={() => void report.refetch()} emptyTitle={isHistorical && !valuationAvailable ? 'التقييم غير متاح لهذا التاريخ' : 'مفيش طبقات تكلفة مطابقة'} emptyDescription={isHistorical && !valuationAvailable ? data?.historicalValuationStatus : 'الطبقات الافتتاحية غير المعروفة تظهر هنا لحد مراجعة مستند تكلفة معتمد.'}/></div><div className="space-y-2 sm:hidden">{report.isLoading ? <p role="status" className="py-8 text-center text-sm text-muted-foreground">جاري تحميل الطبقات…</p> : data?.items.length ? data.items.map(row => <article key={row.costLayerId} className="space-y-2 rounded-md border p-3"><p className="font-semibold">{row.productNameAr}</p><p className="text-xs text-muted-foreground">{row.storeNameAr} · {row.unitNameAr} · {row.expiryDate ?? 'صلاحية غير محددة'}</p><p className="text-sm">الرصيد <bdi dir="ltr" className="font-mono">{formatExactQuantity(row.remainingQuantityNumerator, row.remainingQuantityDenominator) ?? `${row.remainingQuantityNumerator}/${row.remainingQuantityDenominator}`}</bdi></p><p className="text-sm">التكلفة {row.remainingValueText == null ? 'غير محسومة' : `${row.remainingValueText} ج.م`}</p>{!isHistorical && <p className="text-xs">{row.sellable ? 'قابل للبيع' : `غير قابل للبيع: ${nonSellableReason(row.nonSellableReason)}`}</p>}<p className="break-all border-t pt-2 text-xs text-muted-foreground">مرجع الطبقة: <BidiText>{row.sourceDocumentId}</BidiText></p></article>) : <p className="py-8 text-center text-sm text-muted-foreground">{isHistorical && !valuationAvailable ? data?.historicalValuationStatus : 'مفيش طبقات تكلفة مطابقة.'}</p>}</div><Pagination pageIndex={(data?.page ?? 1)-1} pageSize={data?.pageSize ?? filters.pageSize ?? 25} totalCount={valuationAvailable ? data?.totalCount ?? 0 : 0} onPageChange={page => setFilters(value => ({ ...value, page: page + 1 }))} onPageSizeChange={pageSize => setFilters(value => ({ ...value, page: 1, pageSize }))}/></CardContent></Card>
  </ReportWorkspace>
}
