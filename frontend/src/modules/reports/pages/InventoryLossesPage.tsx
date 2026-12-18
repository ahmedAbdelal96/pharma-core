import { useEffect, useMemo, useState } from 'react'
import { PackageX } from 'lucide-react'
import { Card, CardContent, Combobox, DataTable, Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useReportStores, useInventoryLosses } from '../hooks/use-reports'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import type { InventoryLossItem } from '../types/reports.types'
import { saveDownload } from '../components/ReportWorkspace'
import { ReportWorkspace } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { formatExactQuantity } from '../utils/exact-quantity-display'

const count = (value: number) => new Intl.NumberFormat('ar-EG-u-nu-latn').format(value)
const reasonLabels: Record<string, string> = { ExpiryWriteOff: 'منتهي الصلاحية', DamageWriteOff: 'تالف', DestructionWriteOff: 'إتلاف', ShortageWriteOff: 'عجز', OtherAuthorizedLoss: 'هالك معتمد' }
const dateTime = (value: string) => new Intl.DateTimeFormat('ar-EG', { dateStyle: 'short', timeStyle: 'short', timeZone: 'Africa/Cairo' }).format(new Date(value))
const costLabel = (row: InventoryLossItem) => {
  if (row.costStatus === 'VerifiedZero') return <span className="text-muted-foreground">صفر تكلفة مؤكد</span>
  if (row.costStatus === 'Partial' && row.knownLossValueText != null) return <span className="text-warning-foreground">جزئي · <bdi dir="ltr" className="font-mono tabular-nums">{row.knownLossValueText} ج.م</bdi> معروف</span>
  if (row.costStatus === 'Verified' && row.knownLossValueText != null) return <bdi dir="ltr" className="font-mono tabular-nums">{row.knownLossValueText} ج.م</bdi>
  return <span className="text-warning-foreground">تكلفة غير محسومة</span>
}

export function InventoryLossesPage() {
  const [filters, setFilters] = useState<ReportFilters>({ page: 1, pageSize: 25, sortBy: 'effectiveAtUtc', sortDirection: 'desc' })
  const [exporting, setExporting] = useState(false)
  const [exportError, setExportError] = useState('')
  const [printRows, setPrintRows] = useState<InventoryLossItem[] | null>(null)
  const stores = useReportStores()
  const report = useInventoryLosses(filters)
  const data = report.data
  const columns: ColumnDef<InventoryLossItem>[] = useMemo(() => [
    { id: 'date', header: 'وقت الحركة', accessorKey: 'effectiveAtUtc', width: '150px', cell: ({ row }) => dateTime(row.effectiveAtUtc) },
    { id: 'product', header: 'الصنف', accessorKey: 'productNameAr', className: 'min-w-44 whitespace-normal' },
    { id: 'store', header: 'المخزن', accessorKey: 'storeNameAr', width: '145px' },
    { id: 'quantity', header: 'الكمية المسحوبة', align: 'end', width: '140px', cell: ({ row }) => <span dir="ltr" className="font-mono text-xs tabular-nums"><span dir="auto">{formatExactQuantity(row.quantityNumerator, row.quantityDenominator) ?? `${row.quantityNumerator}/${row.quantityDenominator}`}</span> <span dir="rtl" className="font-sans">{row.unitNameAr}</span></span> },
    { id: 'reason', header: 'سبب الهالك', accessorKey: 'reason', width: '130px', cell: ({ row }) => reasonLabels[row.reason] ?? 'غير معروف' },
    { id: 'value', header: 'قيمة معروفة', align: 'end', width: '140px', cell: ({ row }) => costLabel(row) },
    { id: 'source', header: 'مرجع الحركة', accessorKey: 'sourceDocumentId', className: 'max-w-52 truncate font-mono text-xs' },
  ], [])
  const exportCsv = async () => {
    setExporting(true); setExportError('')
    try { const file = await reportsApi.exportInventoryLosses(filters); saveDownload(file.blob, file.filename) }
    catch { setExportError('تعذر التصدير. ضيّق الفترة أو الفلاتر وحاول تاني.') }
    finally { setExporting(false) }
  }
  const exportExcel = async () => {
    setExporting(true); setExportError('')
    try { const file = await reportsApi.exportInventoryLossesXlsx(filters); saveDownload(file.blob, file.filename) }
    catch { setExportError('تعذر تصدير Excel. ضيّق الفترة أو الفلاتر وحاول تاني.') }
    finally { setExporting(false) }
  }
  const printAll = async () => {
    setExporting(true); setExportError('')
    try {
      if ((data?.totalCount ?? 0) > 10_000) throw new Error('النتائج أكبر من حد الطباعة البالغ 10,000 حركة. ضيّق الفترة.')
      const rows: InventoryLossItem[] = []
      const total = data?.totalCount ?? 0
      for (let page = 1; rows.length < total; page++) {
        const result = await reportsApi.inventoryLosses({ ...filters, page, pageSize: 100 })
        rows.push(...result.items)
      }
      setPrintRows(rows)
      window.setTimeout(() => window.print(), 80)
    } catch (error) { setExportError(error instanceof Error ? error.message : 'تعذر تجهيز التقرير للطباعة.') }
    finally { setExporting(false) }
  }
  useEffect(() => { const clear = () => setPrintRows(null); window.addEventListener('afterprint', clear); return () => window.removeEventListener('afterprint', clear) }, [])
  const quantity = (row: InventoryLossItem) => formatExactQuantity(row.quantityNumerator, row.quantityDenominator) ?? `${row.quantityNumerator}/${row.quantityDenominator}`
  const update = (changes: Partial<ReportFilters>) => setFilters(value => ({ ...value, ...changes, page: 1 }))
  return <ReportWorkspace title="هالك المخزون" purpose="حركات الهالك المرحلة حسب سببها. التكلفة غير المحسومة لا تُحسب بصفر." filters={filters} onFiltersChange={value => setFilters(current => ({ ...current, ...value }))} actions={<ReportOutputMenu onCsv={() => void exportCsv()} onExcel={() => void exportExcel()} onPrint={() => void printAll()} disabled={exporting || !data?.totalCount}/>} toolbarFilters={<div className="flex min-w-0 flex-wrap items-end gap-2">
      <Combobox id="loss-store" className="w-56" label="المخزن" value={filters.storeId ?? null} onChange={storeId => update({ storeId: storeId ?? undefined })} options={[{ value: '', label: 'كل المخازن' }, ...(stores.data ?? []).map(store => ({ value: store.id, label: store.nameAr }))]} placeholder="كل المخازن" searchPlaceholder="ابحث عن مخزن"/>
      <Combobox id="loss-reason" className="w-48" label="سبب الهالك" value={filters.reason ?? null} onChange={reason => update({ reason: reason ?? undefined })} options={[{ value: '', label: 'كل الأسباب' }, ...Object.entries(reasonLabels).map(([value, label]) => ({ value, label }))]} placeholder="كل الأسباب" searchPlaceholder="ابحث عن سبب"/>
    </div>} printDocument={printRows ? <ReportPrintDocument title="هالك المخزون" period={`${filters.from ?? 'آخر 30 يوم'} — ${filters.to ?? 'النهارده'}`} filters={`${filters.storeId ? 'مخزن محدد' : 'كل المخازن'} · ${filters.reason ? reasonLabels[filters.reason] ?? filters.reason : 'كل الأسباب'}`} generatedAt={new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'Africa/Cairo' }).format(new Date())} note="القيمة المعروفة تعرض الجزء المؤكد فقط، ولا تمثل التكلفة الكاملة عند وجود رصيد غير محسوم." columns={columns.filter(column => column.id !== 'source')} rows={printRows} totals={<span>{count(data?.totalCount ?? 0)} حركة · قيمة تكلفة معروفة {data?.knownLossValueText ?? '0'} ج.م</span>}/> : null}>
    <section className="grid gap-2 sm:grid-cols-3" aria-label="ملخص الهالك">
      <Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">حركات هالك مطابقة</p><p className="mt-1 text-xl font-bold tabular-nums">{count(data?.totalCount ?? 0)}</p></CardContent></Card>
      <Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">قيمة تكلفة معروفة</p><p className="mt-1 text-xl font-bold tabular-nums">{data?.knownLossValueText ?? '—'} <span className="text-sm font-medium">ج.م</span></p></CardContent></Card>
      <Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">حركات بتكلفة غير محسومة</p><p className="mt-1 text-xl font-bold tabular-nums">{count(data?.unknownCostCount ?? 0)}</p></CardContent></Card>
    </section>
    {data && <p className="text-xs text-muted-foreground">التكلفة المعروفة في كامل النتيجة · {count(data.knownCostCount)} حركة محددة القيمة</p>}
    {exportError && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-sm text-destructive">{exportError}</p>}
    <Card><CardContent className="space-y-0 p-0"><div className="flex items-center justify-between px-4 py-3"><div><h2 className="text-sm font-bold">حركات الهالك</h2><p className="mt-1 text-xs text-muted-foreground">تصحيحات الجرد لا تظهر كهالك. القيمة المعروفة في الحركة الجزئية لا تعني اكتمال تكلفتها.</p></div>{report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث…</span>}</div><div className="hidden sm:block"><DataTable columns={columns} data={data?.items ?? []} getRowId={row => row.movementId} isLoading={report.isLoading} error={report.error as Error | null} emptyTitle="مفيش حركات هالك في الفترة" emptyDescription="لما تسجل حركة هالك معتمدة هتظهر هنا، مع سببها ومرجعها."/></div><div className="space-y-2 px-3 pb-3 sm:hidden">{report.isLoading ? <p role="status" className="py-8 text-center text-sm text-muted-foreground">جاري تحميل الحركات…</p> : data?.items.length ? data.items.map(row => <article key={row.movementId} className="space-y-2 rounded-md border border-border p-3"><div className="flex items-start justify-between gap-3"><div className="min-w-0"><p className="break-words text-sm font-semibold">{row.productNameAr}</p><p className="mt-1 text-xs text-muted-foreground">{dateTime(row.effectiveAtUtc)} · {row.storeNameAr}</p></div><span className="shrink-0 rounded-full bg-warning-muted px-2 py-1 text-xs font-medium text-warning-foreground">{reasonLabels[row.reason] ?? 'غير معروف'}</span></div><div className="flex flex-wrap items-center justify-between gap-2 text-xs"><span>الكمية: <bdi dir="ltr" className="font-mono">{quantity(row)} {row.unitNameAr}</bdi></span><span>{costLabel(row)}</span></div><p className="break-all border-t border-border pt-2 text-[11px] text-muted-foreground">مرجع الحركة: <bdi dir="ltr" className="font-mono">{row.sourceDocumentId}</bdi></p></article>) : <div className="rounded-md border border-dashed border-border px-3 py-8 text-center"><PackageX className="mx-auto mb-2 size-6 text-muted-foreground"/><p className="text-sm font-semibold">مفيش حركات هالك في الفترة</p><p className="mt-1 text-xs text-muted-foreground">لما تسجل حركة هالك معتمدة هتظهر هنا.</p></div>}</div><Pagination pageIndex={(data?.page ?? 1)-1} pageSize={data?.pageSize ?? filters.pageSize ?? 25} totalCount={data?.totalCount ?? 0} onPageChange={page => setFilters(value => ({ ...value, page: page + 1 }))} onPageSizeChange={pageSize => setFilters(value => ({ ...value, page: 1, pageSize }))}/></CardContent></Card>
  </ReportWorkspace>
}
