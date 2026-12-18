import { useEffect, useMemo, useState } from 'react'
import { Card, CardContent, Combobox, DataTable } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { usePharmacyTime } from '@/modules/platform'
import { ReportWorkspace, saveDownload } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { useReportCosting, useReportStores } from '../hooks/use-reports'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import type { CostingSummary } from '../types/reports.types'

type CostRow = { id: string; metric: string; value: string; coverage: string }
const count = (value: number) => new Intl.NumberFormat('ar-EG-u-nu-latn').format(value)
const shiftDate = (value: string, days: number) => {
  const date = new Date(`${value}T00:00:00Z`)
  date.setUTCDate(date.getUTCDate() + days)
  return date.toISOString().slice(0, 10)
}
const rowsFor = (value: CostingSummary): CostRow[] => [
  { id: 'sales-cost', metric: 'تكلفة البيع المعروفة', value: `${value.releasedCostText} ج.م`, coverage: `${count(value.verifiedCostLineCount)} سطر بتكلفة معروفة` },
  { id: 'return-cost', metric: 'عكس تكلفة المرتجعات', value: `${value.salesReturnCostReversalText} ج.م`, coverage: 'مرتبط بتكلفة سطر البيع الأصلي' },
  { id: 'net-cogs', metric: !value.hasSaleLines ? 'لا توجد سطور بيع' : value.saleCostCoverageComplete ? 'صافي تكلفة البضاعة المباعة' : 'صافي التكلفة المعروف جزئيًا', value: value.hasSaleLines ? `${value.netCogsText} ج.م` : '—', coverage: !value.hasSaleLines ? 'مفيش فواتير بيع مرحلة ضمن الفترة' : !value.saleCostMovementReconciliationComplete ? 'حركات المخزون لا تطابق تكلفة سطور البيع' : value.saleCostCoverageComplete ? 'تغطية تكلفة البيع مكتملة' : 'لا يمثل إجمالي التكلفة لوجود سطور غير محسومة' },
  { id: 'commercial', metric: 'قيمة سطور البيع', value: `${value.commercialLineValueText} ج.م`, coverage: `${count(value.saleLineCount)} سطر بيع` },
  { id: 'verified-zero', metric: 'سطور بصفر تكلفة مؤكد', value: count(value.verifiedZeroCostLineCount), coverage: 'صفر متحقق، وليس تكلفة مجهولة' },
  { id: 'partial', metric: 'سطور بتكلفة جزئية', value: count(value.partialCostLineCount), coverage: 'التكلفة المعروفة لا تشمل الجزء المجهول' },
  { id: 'unknown', metric: 'سطور بتكلفة غير محسومة', value: count(value.unknownCostLineCount), coverage: `${count(value.unresolvedCostMovementCount)} حركة تكلفة غير محسومة` },
]

export function CostOfSalesPage() {
  const pharmacyTime = usePharmacyTime()
  const today = pharmacyTime.data?.businessDate ?? ''
  const [filters, setFilters] = useState<ReportFilters>({ page: 1, pageSize: 25 })
  const [exporting, setExporting] = useState(false)
  const [error, setError] = useState('')
  const [printRows, setPrintRows] = useState<CostRow[] | null>(null)
  const stores = useReportStores()
  const to = filters.to || today
  const from = filters.from || (today ? shiftDate(today, -29) : '')
  const report = useReportCosting(from, to, Boolean(from && to), filters.storeId)
  const summary = report.data
  const rows = useMemo(() => summary ? rowsFor(summary) : [], [summary])
  const columns: ColumnDef<CostRow>[] = useMemo(() => [
    { id: 'metric', header: 'المقياس', accessorKey: 'metric', width: '30%' },
    { id: 'value', header: 'القيمة', accessorKey: 'value', align: 'end', width: '22%' },
    { id: 'coverage', header: 'التغطية', accessorKey: 'coverage', className: 'whitespace-normal' },
  ], [])
  const update = (changes: Partial<ReportFilters>) => setFilters(current => ({ ...current, ...changes, page: 1 }))
  const exportFile = async (excel: boolean) => {
    setExporting(true); setError('')
    try {
      const file = excel
        ? await reportsApi.exportCostingSummaryXlsx(from || undefined, to || undefined, filters.storeId)
        : await reportsApi.exportCostingSummary(from || undefined, to || undefined, filters.storeId)
      saveDownload(file.blob, file.filename)
    } catch { setError('تعذر تجهيز التصدير. راجع الفترة والصلاحيات ثم حاول تاني.') }
    finally { setExporting(false) }
  }
  const print = () => { setPrintRows(rows); window.setTimeout(() => window.print(), 80) }
  useEffect(() => { const clear = () => setPrintRows(null); window.addEventListener('afterprint', clear); return () => window.removeEventListener('afterprint', clear) }, [])
  const updateFilters = (value: ReportFilters) => setFilters(current => ({ ...current, ...value }))

  return <ReportWorkspace reportId="sales.cogs" title="تكلفة البضاعة المباعة" purpose="تكلفة البيع المعروفة وعكس تكلفة المرتجعات. عند نقص التكلفة يظهر الجزء المعروف فقط." filters={{ ...filters, from: from || undefined, to: to || undefined }} onFiltersChange={updateFilters} showPeriod actions={<ReportOutputMenu onCsv={() => void exportFile(false)} onExcel={() => void exportFile(true)} onPrint={print} disabled={exporting || !summary}/>}
    toolbarFilters={<Combobox id="cogs-store" label="المخزن" className="w-56" value={filters.storeId ?? null} onChange={storeId => update({ storeId: storeId ?? undefined })} options={[{ value: '', label: 'كل المخازن' }, ...(stores.data ?? []).map(store => ({ value: store.id, label: store.nameAr }))]} placeholder="كل المخازن" searchPlaceholder="ابحث عن مخزن"/>}
    printDocument={printRows && summary ? <ReportPrintDocument title="تكلفة البضاعة المباعة" period={<span dir="rtl">من <bdi dir="ltr">{summary.from}</bdi> إلى <bdi dir="ltr">{summary.to}</bdi></span>} filters={filters.storeId ? 'مخزن محدد' : 'كل المخازن'} generatedAt={new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'Africa/Cairo' }).format(new Date())} note="عكس تكلفة المرتجعات مربوط بسطر البيع الأصلي. صافي التكلفة غير مكتمل عند وجود تكلفة مجهولة أو جزئية." columns={columns} rows={printRows} totals={<span>{summary.saleCostCoverageComplete ? 'صافي تكلفة مؤكدة' : 'جزء معروف من صافي التكلفة'} · {summary.netCogsText} ج.م · {count(summary.saleLineCount)} سطر بيع</span>}/> : null}>
    {summary && <section className="grid gap-2 sm:grid-cols-2 xl:grid-cols-4" aria-label="ملخص تكلفة البيع">
      <Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">تكلفة البيع المعروفة</p><p className="mt-1 text-xl font-bold tabular-nums" dir="ltr">{summary.releasedCostText} ج.م</p><p className="mt-1 text-xs text-muted-foreground">{count(summary.verifiedCostLineCount)} سطر تكلفة معروفة</p></CardContent></Card>
      <Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">عكس تكلفة المرتجعات</p><p className="mt-1 text-xl font-bold tabular-nums" dir="ltr">{summary.salesReturnCostReversalText} ج.م</p><p className="mt-1 text-xs text-muted-foreground">حسب تكلفة البيع الأصلية</p></CardContent></Card>
      <Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">{!summary.hasSaleLines ? 'لا توجد سطور بيع' : summary.saleCostCoverageComplete ? 'صافي تكلفة البضاعة' : 'صافي التكلفة المعروف جزئيًا'}</p><p className="mt-1 text-xl font-bold tabular-nums" dir="ltr">{summary.hasSaleLines ? `${summary.netCogsText} ج.م` : '—'}</p><p className="mt-1 text-xs text-muted-foreground">{!summary.hasSaleLines ? 'مفيش فواتير بيع مرحلة ضمن الفترة' : !summary.saleCostMovementReconciliationComplete ? 'حركات المخزون لا تطابق تكلفة سطور البيع' : summary.saleCostCoverageComplete ? 'التغطية مكتملة' : 'لا يمثل إجمالي تكلفة السطور غير المحسومة'}</p></CardContent></Card>
      <Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">تكلفة تحتاج مراجعة</p><p className="mt-1 text-xl font-bold tabular-nums">{count(summary.partialCostLineCount + summary.unknownCostLineCount + summary.unresolvedCostMovementCount)}</p><p className="mt-1 text-xs text-muted-foreground">جزئي أو غير محسوم</p></CardContent></Card>
    </section>}
    {error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-sm text-destructive">{error}</p>}
    {summary && <p className="text-xs text-muted-foreground">{!summary.hasSaleLines ? 'مفيش فواتير بيع تشغيلية مرحلة في الفترة المحددة. مبيعات المصدر التاريخي مش داخلة في التقرير.' : 'فترة التقرير حسب تاريخ البيع التشغيلي. تكلفة المرتجع محسوبة على رابط السطر الأصلي، ولا تظهر مبيعات المصدر التاريخي هنا.'} الربح والهامش غير معروضين قبل اعتماد تعريف تجاري موحد للخصومات والمرتجعات.</p>}
    <Card><CardContent className="space-y-2 p-3"><div><h2 className="font-semibold">تغطية تكلفة سطور البيع</h2><p className="text-xs text-muted-foreground">الأرقام تخص الفترة والمخزن المختارين، ولا يحول التقرير التكلفة المجهولة إلى صفر.</p></div><div className="hidden sm:block"><DataTable columns={columns} data={rows} isLoading={report.isLoading || report.isFetching} error={report.error as Error | null} onRetry={() => void report.refetch()} getRowId={row => row.id} emptyTitle="مفيش سطور بيع في الفترة" emptyDescription="جرّب فترة أو مخزن مختلفًا."/></div><div className="grid grid-cols-2 gap-2 sm:hidden" aria-label="حالة تغطية التكلفة"><p className="rounded-md border p-2 text-xs">تكلفة معروفة <bdi className="font-semibold">{count(summary?.verifiedCostLineCount ?? 0)}</bdi></p><p className="rounded-md border p-2 text-xs">صفر مؤكد <bdi className="font-semibold">{count(summary?.verifiedZeroCostLineCount ?? 0)}</bdi></p><p className="rounded-md border p-2 text-xs">تكلفة جزئية <bdi className="font-semibold">{count(summary?.partialCostLineCount ?? 0)}</bdi></p><p className="rounded-md border p-2 text-xs">غير محسوم <bdi className="font-semibold">{count(summary?.unknownCostLineCount ?? 0)}</bdi></p></div></CardContent></Card>
  </ReportWorkspace>
}
