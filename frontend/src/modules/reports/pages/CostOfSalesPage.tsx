import { useEffect, useMemo, useState } from 'react'
import { Button, Card, CardContent, Combobox } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { usePharmacyTime } from '@/modules/platform'
import { ReportWorkspace, saveDownload, useUrlReportFilters } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { GroupedReportTable } from '../components/GroupedReportTable'
import { useCostOfSalesGroups, useReportCosting, useReportStores } from '../hooks/use-reports'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import type { CostOfSalesGroup, CostOfSalesLine } from '../types/reports.types'
import { formatDecimalDisplay } from '@/common/utils/decimal-parser'

const count = (value: number) => new Intl.NumberFormat('ar-EG-u-nu-latn').format(value)
const shiftDate = (value: string, days: number) => {
  const date = new Date(`${value}T00:00:00Z`)
  date.setUTCDate(date.getUTCDate() + days)
  return date.toISOString().slice(0, 10)
}
export function CostOfSalesPage() {
  const pharmacyTime = usePharmacyTime()
  const today = pharmacyTime.data?.businessDate ?? ''
  const { filters, setFilters } = useUrlReportFilters()
  const [exporting, setExporting] = useState(false)
  const [error, setError] = useState('')
  const [printGroups, setPrintGroups] = useState<CostOfSalesGroup[] | null>(null)
  const [dimension, setDimension] = useState<'Invoice' | 'Product'>(filters.dimension === 'Product' ? 'Product' : 'Invoice')
  const stores = useReportStores()
  const to = filters.to || today
  const from = filters.from || (today ? shiftDate(today, -29) : '')
  const report = useReportCosting(from, to, Boolean(from && to), filters.storeId)
  const groupedRequest: ReportFilters = { ...filters, from: from || undefined, to: to || undefined, search: filters.search?.trim() || undefined }
  const grouped = useCostOfSalesGroups(groupedRequest, dimension, Boolean(from && to))
  const summary = report.data
  const groupColumns: ColumnDef<CostOfSalesGroup>[] = useMemo(() => [
    { id: 'label', header: dimension === 'Invoice' ? 'الفاتورة' : 'الصنف', accessorKey: 'label', className: 'min-w-40 whitespace-normal' },
    { id: 'invoices', header: 'الفواتير', accessorKey: 'invoiceCount', align: 'end', width: '82px' },
    { id: 'lines', header: 'السطور', accessorKey: 'saleLineCount', align: 'end', width: '82px' },
    { id: 'sales', header: 'قيمة البيع', align: 'end', width: '120px', cell: ({ row }) => formatDecimalDisplay(row.commercialLineValueText) },
    { id: 'discount', header: 'الخصم المسجل', align: 'end', width: '120px', cell: ({ row }) => formatDecimalDisplay(row.recordedDiscountText) },
    { id: 'overrides', header: 'تجاوزات السعر', accessorKey: 'priceOverrideCount', align: 'end', width: '110px' },
    { id: 'overrideDelta', header: 'فرق السعر الأصلي', align: 'end', width: '135px', cell: ({ row }) => formatDecimalDisplay(row.priceOverrideDeltaText) },
    { id: 'cogs', header: 'تكلفة البيع المعروفة', align: 'end', width: '140px', cell: ({ row }) => formatDecimalDisplay(row.knownCogsText) },
    { id: 'returns', header: 'عكس تكلفة المرتجع', align: 'end', width: '140px', cell: ({ row }) => formatDecimalDisplay(row.returnedCogsText) },
    { id: 'net', header: 'صافي التكلفة المعروف', align: 'end', width: '140px', cell: ({ row }) => formatDecimalDisplay(row.knownNetCogsText) },
    { id: 'unresolved', header: 'تكلفة تحتاج مراجعة', align: 'end', width: '125px', cell: ({ row }) => row.partialLineCount + row.unknownLineCount + row.unresolvedReturnCostCount },
  ], [dimension])
  const detailColumns: ColumnDef<CostOfSalesLine>[] = useMemo(() => [
    { id: 'invoice', header: 'الفاتورة', accessorKey: 'invoiceNumber', width: '100px' },
    { id: 'date', header: 'وقت البيع', accessorKey: 'postedAtUtc', width: '150px', cell: ({ row }) => new Intl.DateTimeFormat('ar-EG', { dateStyle: 'short', timeStyle: 'short', timeZone: 'Africa/Cairo' }).format(new Date(row.postedAtUtc)) },
    { id: 'product', header: 'الصنف', accessorKey: 'productNameAr', className: 'min-w-36 whitespace-normal' },
    { id: 'quantity', header: 'الكمية', align: 'end', width: '110px', cell: ({ row }) => `${formatDecimalDisplay(row.quantityText)} ${row.unitNameAr}` },
    { id: 'sales', header: 'قيمة السطر', align: 'end', width: '110px', cell: ({ row }) => formatDecimalDisplay(row.commercialLineValueText) },
    { id: 'discount', header: 'الخصم المسجل', align: 'end', width: '110px', cell: ({ row }) => formatDecimalDisplay(row.recordedDiscountText) },
    { id: 'override', header: 'تجاوز السعر', width: '160px', cell: ({ row }) => row.isPriceOverride ? row.priceOverrideReason || 'نعم · بدون سبب محفوظ' : 'لا' },
    { id: 'overrideDelta', header: 'فرق السعر الأصلي', align: 'end', width: '130px', cell: ({ row }) => formatDecimalDisplay(row.priceOverrideDeltaText) },
    { id: 'cogs', header: 'التكلفة المعروفة', align: 'end', width: '120px', cell: ({ row }) => row.knownCogsText ?? 'غير محسومة' },
    { id: 'returned', header: 'عكس المرتجع', align: 'end', width: '110px', cell: ({ row }) => formatDecimalDisplay(row.returnedCogsText) },
    { id: 'status', header: 'حالة التكلفة', accessorKey: 'costStatus', width: '110px' },
  ], [])
  const update = (changes: Partial<ReportFilters>) => setFilters(current => ({ ...current, ...changes, page: 1 }))
  const updateDimension = (value: 'Invoice' | 'Product') => { setDimension(value); update({ dimension: value }) }
  const exportFile = async (excel: boolean) => {
    setExporting(true); setError('')
    try {
      const file = excel
        ? await reportsApi.exportCostOfSalesGroupsXlsx(groupedRequest, dimension)
        : await reportsApi.exportCostOfSalesGroups(groupedRequest, dimension)
      saveDownload(file.blob, file.filename)
    } catch { setError('تعذر تجهيز التصدير. راجع الفترة والصلاحيات ثم حاول تاني.') }
    finally { setExporting(false) }
  }
  const print = async () => {
    setExporting(true); setError('')
    try {
      if ((grouped.data?.totalGroupCount ?? 0) > 10_000) throw new Error('النتائج أكبر من حد الطباعة 10,000 مجموعة. ضيّق البحث أو اختر مخزنًا.')
      const items: CostOfSalesGroup[] = []
      for (let page = 1; items.length < (grouped.data?.totalGroupCount ?? 0); page++) items.push(...(await reportsApi.costOfSalesGroups({ ...groupedRequest, page, pageSize: 100 }, dimension)).items)
      setPrintGroups(items); window.setTimeout(() => window.print(), 80)
    } catch (cause) { setError(cause instanceof Error ? cause.message : 'تعذر تجهيز التقرير للطباعة.') }
    finally { setExporting(false) }
  }
  useEffect(() => { const clear = () => setPrintGroups(null); window.addEventListener('afterprint', clear); return () => window.removeEventListener('afterprint', clear) }, [])
  const updateFilters = (value: ReportFilters) => {
    setFilters(current => ({ ...current, ...value, page: 1 }))
    setDimension(value.dimension === 'Product' ? 'Product' : value.dimension === 'Invoice' ? 'Invoice' : 'Invoice')
  }
  const loadGroupDetails = async (group: CostOfSalesGroup, page: number, pageSize: number, signal: AbortSignal) => {
    const result = await reportsApi.costOfSalesGroupDetails({ ...groupedRequest, page, pageSize }, dimension, group.key, signal)
    return { items: result.items, totalCount: result.totalCount }
  }

  return <ReportWorkspace reportId="sales.cogs" title="تكلفة البضاعة المباعة" purpose="تكلفة البيع المعروفة وعكس تكلفة المرتجعات. عند نقص التكلفة يظهر الجزء المعروف فقط." filters={{ ...filters, from: from || undefined, to: to || undefined }} onFiltersChange={updateFilters} search={filters.search ?? ''} onSearchChange={search => update({ search })} showPeriod actions={<ReportOutputMenu sensitive onCsv={() => void exportFile(false)} onExcel={() => void exportFile(true)} onPdf={() => void (async () => { try { const file = await reportsApi.exportCostOfSalesGroupsPdf(groupedRequest, dimension); saveDownload(file.blob, file.filename) } catch { setError('تعذر تجهيز PDF. راجع الفترة والصلاحيات ثم حاول تاني.') } })()} onPrint={print} disabled={exporting || !summary}/>}
    toolbarFilters={<div className="flex min-w-0 flex-wrap items-end gap-2"><Combobox id="cogs-store" label="المخزن" className="w-56" value={filters.storeId ?? null} onChange={storeId => update({ storeId: storeId ?? undefined })} options={[{ value: '', label: 'كل المخازن' }, ...(stores.data ?? []).map(store => ({ value: store.id, label: store.nameAr }))]} placeholder="كل المخازن" searchPlaceholder="ابحث عن مخزن"/><Combobox id="cogs-grouping" label="التجميع" className="w-44" value={dimension} onChange={value => updateDimension(value === 'Product' ? 'Product' : 'Invoice')} options={[{ value: 'Invoice', label: 'حسب الفاتورة' }, { value: 'Product', label: 'حسب الصنف' }]} placeholder="حسب الفاتورة"/></div>}
    printDocument={printGroups && summary ? <ReportPrintDocument title="تكلفة البضاعة المباعة" period={<span dir="rtl">من <bdi dir="ltr">{summary.from}</bdi> إلى <bdi dir="ltr">{summary.to}</bdi></span>} filters={`${filters.storeId ? 'مخزن محدد' : 'كل المخازن'} · ${dimension === 'Invoice' ? 'حسب الفاتورة' : 'حسب الصنف'}`} generatedAt={new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'Africa/Cairo' }).format(new Date())} note="عكس تكلفة المرتجعات مربوط بسطر البيع الأصلي. صافي التكلفة المعروف لا يشمل الجزء المجهول أو الجزئي." columns={groupColumns} rows={printGroups} totals={<span>{summary.saleCostCoverageComplete ? 'صافي تكلفة مؤكدة' : 'جزء معروف من صافي التكلفة'} · {summary.netCogsText} ج.م · {count(summary.saleLineCount)} سطر بيع</span>}/> : null}>
    {summary && <section className="grid gap-2 sm:grid-cols-2 xl:grid-cols-4" aria-label="ملخص تكلفة البيع">
      <Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">تكلفة البيع المعروفة</p><p className="mt-1 text-xl font-bold tabular-nums" dir="ltr">{summary.releasedCostText} ج.م</p><p className="mt-1 text-xs text-muted-foreground">{count(summary.verifiedCostLineCount)} سطر تكلفة معروفة</p></CardContent></Card>
      <Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">عكس تكلفة المرتجعات</p><p className="mt-1 text-xl font-bold tabular-nums" dir="ltr">{summary.salesReturnCostReversalText} ج.م</p><p className="mt-1 text-xs text-muted-foreground">حسب تكلفة البيع الأصلية</p></CardContent></Card>
      <Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">{!summary.hasSaleLines ? 'لا توجد سطور بيع' : summary.saleCostCoverageComplete ? 'صافي تكلفة البضاعة' : 'صافي التكلفة المعروف جزئيًا'}</p><p className="mt-1 text-xl font-bold tabular-nums" dir="ltr">{summary.hasSaleLines ? `${summary.netCogsText} ج.م` : '—'}</p><p className="mt-1 text-xs text-muted-foreground">{!summary.hasSaleLines ? 'مفيش فواتير بيع مرحلة ضمن الفترة' : !summary.saleCostMovementReconciliationComplete ? 'حركات المخزون لا تطابق تكلفة سطور البيع' : summary.saleCostCoverageComplete ? 'التغطية مكتملة' : 'لا يمثل إجمالي تكلفة السطور غير المحسومة'}</p></CardContent></Card>
      <Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">تكلفة تحتاج مراجعة</p><p className="mt-1 text-xl font-bold tabular-nums">{count(summary.partialCostLineCount + summary.unknownCostLineCount + summary.unresolvedCostMovementCount)}</p><p className="mt-1 text-xs text-muted-foreground">جزئي أو غير محسوم</p></CardContent></Card>
    </section>}
    {error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-sm text-destructive">{error}</p>}
    {summary && <p className="text-xs text-muted-foreground">{!summary.hasSaleLines ? 'مفيش فواتير بيع تشغيلية مرحلة في الفترة المحددة. مبيعات المصدر التاريخي مش داخلة في التقرير.' : `الخصومات المسجلة ${grouped.data?.recordedDiscountText ?? '…'} ج.م · تجاوزات السعر ${count(grouped.data?.priceOverrideCount ?? 0)} · فرق السعر عن السعر الأصلي ${grouped.data?.priceOverrideDeltaText ?? '…'} ج.م. قيمة البيع هنا بعد الخصم وقبل عكس المرتجعات؛ مبيعات المصدر التاريخي خارج التقرير.`}</p>}
    <GroupedReportTable title={dimension === 'Invoice' ? 'تكلفة البيع حسب الفاتورة' : 'تكلفة البيع حسب الصنف'} groups={grouped.data?.items ?? []} columns={groupColumns} groupPage={grouped.data?.page ?? 1} groupPageSize={grouped.data?.pageSize ?? filters.pageSize ?? 25} totalGroups={grouped.data?.totalGroupCount ?? 0} onGroupPageChange={page => setFilters(current => ({ ...current, page }))} onGroupPageSizeChange={pageSize => setFilters(current => ({ ...current, page: 1, pageSize }))} scopeKey={`${JSON.stringify(groupedRequest)}:${dimension}`} isLoading={grouped.isLoading || grouped.isFetching} error={grouped.error as Error | null} onRetry={() => void grouped.refetch()} detailColumns={detailColumns} loadDetails={loadGroupDetails} renderGroupMobile={(row, expanded, onToggle) => <article className="space-y-2 rounded-md border border-border bg-background p-3"><div className="flex items-start justify-between gap-2"><div className="min-w-0"><p className="text-xs text-muted-foreground">{dimension === 'Invoice' ? 'فاتورة بيع' : 'الصنف'}</p><p className="font-semibold leading-5">{row.label}</p></div><Button type="button" variant="outline" size="sm" aria-expanded={expanded} onClick={onToggle}>{expanded ? 'إخفاء التفاصيل' : 'تفاصيل السطور'}</Button></div><div className="grid grid-cols-2 gap-x-3 gap-y-2 border-t pt-2 text-xs"><span className="text-muted-foreground">الفواتير · السطور</span><b className="text-end tabular-nums">{count(row.invoiceCount)} · {count(row.saleLineCount)}</b><span className="text-muted-foreground">قيمة البيع</span><bdi dir="ltr" className="text-end font-mono tabular-nums">{row.commercialLineValueText} ج.م</bdi><span className="text-muted-foreground">فرق السعر الأصلي</span><bdi dir="ltr" className="text-end font-mono tabular-nums">{row.priceOverrideDeltaText} ج.م</bdi><span className="text-muted-foreground">تكلفة البيع المعروفة</span><bdi dir="ltr" className="text-end font-mono tabular-nums">{row.knownCogsText} ج.م</bdi><span className="text-muted-foreground">عكس تكلفة المرتجع</span><bdi dir="ltr" className="text-end font-mono tabular-nums">{row.returnedCogsText} ج.م</bdi><span className="text-muted-foreground">صافي التكلفة المعروف</span><bdi dir="ltr" className="text-end font-mono tabular-nums">{row.knownNetCogsText} ج.م</bdi><span className="text-muted-foreground">سطور تحتاج مراجعة</span><b className="text-end tabular-nums">{count(row.partialLineCount + row.unknownLineCount + row.unresolvedReturnCostCount)}</b></div></article>} renderDetails={(_group, items) => items.length ? <div className="space-y-2">{items.map((line, index) => <article key={`${line.saleId}:${line.productId}:${index}`} className="space-y-1 rounded-md border bg-background p-3 text-sm"><p className="font-semibold">{line.productNameAr}</p><p className="text-xs text-muted-foreground">فاتورة <bdi>{line.invoiceNumber}</bdi> · {line.quantityText} {line.unitNameAr}</p><div className="grid grid-cols-2 gap-2 border-t pt-2 text-xs"><span>قيمة السطر</span><bdi dir="ltr" className="text-end font-mono">{line.commercialLineValueText} ج.م</bdi><span>فرق السعر الأصلي</span><bdi dir="ltr" className="text-end font-mono">{line.priceOverrideDeltaText} ج.م</bdi><span>تكلفة معروفة</span><bdi dir="ltr" className="text-end font-mono">{line.knownCogsText ?? 'غير محسومة'}</bdi><span>عكس المرتجع</span><bdi dir="ltr" className="text-end font-mono">{line.returnedCogsText} ج.م</bdi><span>حالة التكلفة</span><span className="text-end">{line.costStatus === 'VerifiedZero' ? 'صفر مؤكد' : line.costStatus === 'Verified' ? 'معروفة' : line.costStatus === 'Partial' ? 'جزئية' : 'غير محسومة'}</span></div></article>)}</div> : <p className="py-3 text-center text-xs text-muted-foreground">جاري تحميل السطور أو لا توجد تفاصيل للمجموعة.</p>} emptyTitle="مفيش فواتير بتكلفة مطابقة" emptyDescription="الفواتير التاريخية خارج التقرير. غيّر الفترة أو المخزن أو البحث."/>
  </ReportWorkspace>
}
