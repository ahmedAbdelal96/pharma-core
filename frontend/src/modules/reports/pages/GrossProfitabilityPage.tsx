import { useMemo, useState } from 'react'
import { Button, Card, CardContent, Combobox } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { usePharmacyTime } from '@/modules/platform'
import { GroupedReportTable } from '../components/GroupedReportTable'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { ReportWorkspace, saveDownload } from '../components/ReportWorkspace'
import { useCostOfSalesGroups, useReportStores } from '../hooks/use-reports'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import type { CostOfSalesGroup, CostOfSalesLine } from '../types/reports.types'
import { formatDecimalDisplay } from '@/common/utils/decimal-parser'

const count = (value: number) => new Intl.NumberFormat('ar-EG-u-nu-latn').format(value)
const shiftDate = (value: string, days: number) => {
  const date = new Date(`${value}T00:00:00Z`)
  date.setUTCDate(date.getUTCDate() + days)
  return date.toISOString().slice(0, 10)
}
const costStatus = (value: string) => value === 'VerifiedZero' ? 'صفر تكلفة مؤكد' : value === 'Verified' ? 'تكلفة معروفة' : value === 'Partial' ? 'تكلفة جزئية' : 'تكلفة غير محسومة'

export function GrossProfitabilityPage() {
  const businessTime = usePharmacyTime()
  const today = businessTime.data?.businessDate ?? ''
  const [filters, setFilters] = useState<ReportFilters>({ page: 1, pageSize: 25 })
  const [dimension, setDimension] = useState<'Invoice' | 'Product'>(filters.dimension ?? 'Product')
  const [exporting, setExporting] = useState(false)
  const [error, setError] = useState('')
  const [printRows, setPrintRows] = useState<CostOfSalesGroup[] | null>(null)
  const stores = useReportStores()
  const to = filters.to || today
  const from = filters.from || (today ? shiftDate(today, -29) : '')
  const request: ReportFilters = { ...filters, from: from || undefined, to: to || undefined, search: filters.search?.trim() || undefined }
  const report = useCostOfSalesGroups(request, dimension, Boolean(from && to))
  const data = report.data
  const columns: ColumnDef<CostOfSalesGroup>[] = useMemo(() => [
    { id: 'label', header: dimension === 'Invoice' ? 'الفاتورة' : 'الصنف', accessorKey: 'label', className: 'min-w-40 whitespace-normal' },
    { id: 'invoices', header: 'الفواتير', accessorKey: 'invoiceCount', align: 'end', width: '80px' },
    { id: 'netSales', header: 'صافي قيمة البيع', align: 'end', width: '130px', cell: ({ row }) => formatDecimalDisplay(row.netCommercialSalesText) },
    { id: 'netCogs', header: 'صافي تكلفة البيع المعروفة', align: 'end', width: '155px', cell: ({ row }) => formatDecimalDisplay(row.knownNetCogsText) },
    { id: 'grossProfit', header: 'مساهمة الربح', align: 'end', width: '125px', cell: ({ row }) => row.grossProfitText ?? 'غير مكتمل' },
    { id: 'margin', header: 'الهامش', align: 'end', width: '100px', cell: ({ row }) => row.grossMarginPercentText ? `${row.grossMarginPercentText}%` : 'غير متاح' },
    { id: 'coverage', header: 'سطور تحتاج مراجعة', align: 'end', width: '130px', cell: ({ row }) => row.partialLineCount + row.unknownLineCount + row.unresolvedReturnCostCount + row.unresolvedReturnCommercialCount },
  ], [dimension])
  const detailColumns: ColumnDef<CostOfSalesLine>[] = useMemo(() => [
    { id: 'invoice', header: 'الفاتورة', accessorKey: 'invoiceNumber', width: '100px' },
    { id: 'product', header: 'الصنف', accessorKey: 'productNameAr', className: 'min-w-40 whitespace-normal' },
    { id: 'quantity', header: 'الكمية', width: '110px', cell: ({ row }) => `${formatDecimalDisplay(row.quantityText)} ${row.unitNameAr}` },
    { id: 'sales', header: 'قيمة السطر', align: 'end', width: '110px', cell: ({ row }) => formatDecimalDisplay(row.commercialLineValueText) },
    { id: 'returns', header: 'قيمة المرتجع', align: 'end', width: '110px', cell: ({ row }) => formatDecimalDisplay(row.returnedCommercialValueText) },
    { id: 'cogs', header: 'التكلفة المعروفة', align: 'end', width: '120px', cell: ({ row }) => row.knownCogsText ?? 'غير محسومة' },
    { id: 'status', header: 'حالة التكلفة', width: '120px', cell: ({ row }) => costStatus(row.costStatus) },
  ], [])

  const update = (changes: Partial<ReportFilters>) => setFilters(current => ({ ...current, ...changes, page: 1 }))
  const updateFilters = (value: ReportFilters) => {
    setFilters(value)
    setDimension(value.dimension === 'Invoice' ? 'Invoice' : 'Product')
  }
  const updateDimension = (value: 'Invoice' | 'Product') => { setDimension(value); update({ dimension: value }) }
  const exportFile = async (excel: boolean) => {
    setExporting(true); setError('')
    try {
      const file = excel ? await reportsApi.exportCostOfSalesGroupsXlsx(request, dimension) : await reportsApi.exportCostOfSalesGroups(request, dimension)
      saveDownload(file.blob, file.filename)
    } catch { setError('تعذر تجهيز التصدير. راجع الفترة والصلاحيات وحاول تاني.') }
    finally { setExporting(false) }
  }
  const print = async () => {
    setExporting(true); setError('')
    try {
      if ((data?.totalGroupCount ?? 0) > 10_000) throw new Error('النتائج أكبر من حد الطباعة 10,000 مجموعة. ضيّق البحث أو اختر مخزنًا.')
      const rows: CostOfSalesGroup[] = []
      for (let page = 1; rows.length < (data?.totalGroupCount ?? 0); page++) rows.push(...(await reportsApi.costOfSalesGroups({ ...request, page, pageSize: 100 }, dimension)).items)
      setPrintRows(rows); window.setTimeout(() => window.print(), 80)
    } catch (cause) { setError(cause instanceof Error ? cause.message : 'تعذر تجهيز التقرير للطباعة.') }
    finally { setExporting(false) }
  }
  const loadDetails = async (group: CostOfSalesGroup, page: number, pageSize: number, signal: AbortSignal) => {
    const result = await reportsApi.costOfSalesGroupDetails({ ...request, page, pageSize }, dimension, group.key, signal)
    return { items: result.items, totalCount: result.totalCount }
  }
  const period = <span dir="rtl">من <bdi dir="ltr">{from}</bdi> إلى <bdi dir="ltr">{to}</bdi></span>
  const generatedAt = new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'Africa/Cairo' }).format(new Date())

  return <ReportWorkspace reportId="sales.profitability" title="الربحية الإجمالية" purpose="قيمة البيع بعد المرتجعات ناقص تكلفة البيع المعروفة؛ من غير المصاريف أو الضرائب." filters={{ ...filters, from: from || undefined, to: to || undefined }} onFiltersChange={updateFilters} search={filters.search ?? ''} onSearchChange={search => update({ search })}
    actions={<ReportOutputMenu onCsv={() => void exportFile(false)} onExcel={() => void exportFile(true)} onPrint={print} disabled={exporting || !data}/>}
    toolbarFilters={<div className="flex min-w-0 flex-wrap items-end gap-2"><Combobox id="profitability-store" label="المخزن" className="w-56" value={filters.storeId ?? null} onChange={storeId => update({ storeId: storeId ?? undefined })} options={[{ value: '', label: 'كل المخازن' }, ...(stores.data ?? []).map(store => ({ value: store.id, label: store.nameAr }))]} placeholder="كل المخازن" searchPlaceholder="ابحث عن مخزن"/><Combobox id="profitability-grouping" label="التجميع" className="w-44" value={dimension} onChange={value => updateDimension(value === 'Invoice' ? 'Invoice' : 'Product')} options={[{ value: 'Product', label: 'حسب الصنف' }, { value: 'Invoice', label: 'حسب الفاتورة' }]} placeholder="حسب الصنف"/></div>}
    printDocument={printRows ? <ReportPrintDocument title="الربحية الإجمالية" period={period} filters={`${filters.storeId ? 'مخزن محدد' : 'كل المخازن'} · ${dimension === 'Product' ? 'حسب الصنف' : 'حسب الفاتورة'}`} generatedAt={generatedAt} note="القيمة التجارية للمرتجع مشتقة من سعر السطر الأصلي والكمية الدقيقة. الخصم لا يُسجل كحقل منفصل في عقد البيع الحالي؛ قيمة السطر هي القيمة المثبتة بالفاتورة." columns={columns} rows={printRows} totals={<span>{data?.profitabilityComplete ? `مساهمة الربح المعروفة · ${data.grossProfitText} ج.م` : 'مساهمة الربح غير مكتملة بسبب تكلفة أو قيمة مرتجع تحتاج مراجعة'}</span>}/> : null}>
    {data && <section className="grid gap-2 sm:grid-cols-2 xl:grid-cols-4" aria-label="ملخص الربحية الإجمالية">
      <Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">صافي قيمة البيع بعد المرتجعات</p><p className="mt-1 text-xl font-bold tabular-nums" dir="ltr">{data.netCommercialSalesText} ج.م</p><p className="mt-1 text-xs text-muted-foreground">{count(data.invoiceCount)} فاتورة · {count(data.saleLineCount)} سطر</p></CardContent></Card>
      <Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">مساهمة الربح الإجمالية</p><p className="mt-1 text-xl font-bold tabular-nums" dir="ltr">{data.profitabilityComplete ? `${data.grossProfitText} ج.م` : 'غير مكتملة'}</p><p className="mt-1 text-xs text-muted-foreground">بعد تكلفة البيع المعروفة والمرتجعات المرتبطة</p></CardContent></Card>
      <Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">هامش مساهمة الربح</p><p className="mt-1 text-xl font-bold tabular-nums" dir="ltr">{data.profitabilityComplete && data.grossMarginPercentText ? `${data.grossMarginPercentText}%` : 'غير متاح'}</p><p className="mt-1 text-xs text-muted-foreground">{data.profitabilityComplete ? 'النسبة من صافي قيمة البيع' : 'لا يظهر مع تكلفة أو مرتجع غير محسوم'}</p></CardContent></Card>
      <Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">الخصومات المنفصلة</p><p className="mt-1 text-lg font-bold">غير مسجلة في الفاتورة</p><p className="mt-1 text-xs text-muted-foreground">القيمة المعروضة هي صافي قيمة السطر المثبتة</p></CardContent></Card>
    </section>}
    {error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-sm text-destructive">{error}</p>}
    <p className="text-xs text-muted-foreground">الفترة حسب تاريخ البيع التشغيلي. المرتجع مربوط بسطر البيع الأصلي ومستقل عن مبلغ النقد أو الائتمان المردود. التقرير لا يشمل المصروفات أو الضرائب ولا يمثل صافي الربح المحاسبي.</p>
    <GroupedReportTable title={dimension === 'Product' ? 'الربحية حسب الصنف' : 'الربحية حسب الفاتورة'} groups={data?.items ?? []} columns={columns} groupPage={data?.page ?? 1} groupPageSize={data?.pageSize ?? filters.pageSize ?? 25} totalGroups={data?.totalGroupCount ?? 0} onGroupPageChange={page => setFilters(current => ({ ...current, page }))} onGroupPageSizeChange={pageSize => setFilters(current => ({ ...current, page: 1, pageSize }))} scopeKey={`${JSON.stringify(request)}:${dimension}`} isLoading={report.isLoading || report.isFetching} error={report.error as Error | null} onRetry={() => void report.refetch()} detailColumns={detailColumns} loadDetails={loadDetails}
      renderGroupMobile={(row, expanded, onToggle) => <article className="space-y-2 rounded-md border bg-background p-3"><div className="flex items-start justify-between gap-2"><div className="min-w-0"><p className="text-xs text-muted-foreground">{dimension === 'Product' ? 'الصنف' : 'فاتورة بيع'}</p><p className="font-semibold">{row.label}</p></div><Button type="button" variant="outline" size="sm" aria-expanded={expanded} onClick={onToggle}>{expanded ? 'إخفاء التفاصيل' : 'تفاصيل السطور'}</Button></div><div className="grid grid-cols-2 gap-x-3 gap-y-2 border-t pt-2 text-xs"><span className="text-muted-foreground">صافي البيع</span><bdi dir="ltr" className="text-end font-mono">{row.netCommercialSalesText} ج.م</bdi><span className="text-muted-foreground">صافي التكلفة المعروفة</span><bdi dir="ltr" className="text-end font-mono">{row.knownNetCogsText} ج.م</bdi><span className="text-muted-foreground">مساهمة الربح</span><bdi dir="ltr" className="text-end font-mono">{row.grossProfitText ? `${row.grossProfitText} ج.م` : 'غير مكتملة'}</bdi><span className="text-muted-foreground">الهامش</span><bdi dir="ltr" className="text-end font-mono">{row.grossMarginPercentText ? `${row.grossMarginPercentText}%` : 'غير متاح'}</bdi></div></article>}
      renderDetails={(_group, lines) => lines.length ? <div className="space-y-2">{lines.map((line, index) => <article key={`${line.saleId}:${line.productId}:${index}`} className="space-y-1 rounded-md border bg-background p-3 text-sm"><p className="font-semibold">{line.productNameAr}</p><p className="text-xs text-muted-foreground">فاتورة <bdi>{line.invoiceNumber}</bdi> · {line.quantityText} {line.unitNameAr}</p><div className="grid grid-cols-2 gap-2 border-t pt-2 text-xs"><span>قيمة السطر</span><bdi dir="ltr" className="text-end">{line.commercialLineValueText} ج.م</bdi><span>قيمة المرتجع</span><bdi dir="ltr" className="text-end">{line.returnedCommercialValueText} ج.م</bdi><span>تكلفة البيع المعروفة</span><bdi dir="ltr" className="text-end">{line.knownCogsText ?? 'غير محسومة'}</bdi><span>حالة التكلفة</span><span className="text-end">{costStatus(line.costStatus)}</span></div></article>)}</div> : <p className="py-3 text-center text-xs text-muted-foreground">مفيش تفاصيل للمجموعة.</p>} emptyTitle="مفيش فواتير بيع في الفترة" emptyDescription="جرّب فترة أو مخزن مختلف."/>
  </ReportWorkspace>
}
