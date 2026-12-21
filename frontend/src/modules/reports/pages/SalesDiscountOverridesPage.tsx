import { useEffect, useMemo, useState } from 'react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, MoneyDisplay, Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { usePharmacyTime } from '@/modules/platform'
import { useReportStores, useSalesDiscountOverrides } from '../hooks/use-reports'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { ReportWorkspace, saveDownload } from '../components/ReportWorkspace'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import type { SalesDiscountOverrideItem } from '../types/reports.types'

const shiftDate = (value: string, days: number) => { const date = new Date(`${value}T00:00:00Z`); date.setUTCDate(date.getUTCDate() + days); return date.toISOString().slice(0, 10) }

export function SalesDiscountOverridesPage() {
  const time = usePharmacyTime()
  const today = time.data?.businessDate ?? ''
  const [filters, setFilters] = useState<ReportFilters>({ page: 1, pageSize: 25 })
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [printRows, setPrintRows] = useState<SalesDiscountOverrideItem[] | null>(null)
  const [visibleColumns, setVisibleColumns] = useState(['actor', 'invoices', 'lines', 'discount', 'overrideCount', 'overrideDelta'])
  const from = filters.from || (today ? shiftDate(today, -29) : '')
  const to = filters.to || today
  const request = { ...filters, from: from || undefined, to: to || undefined, search: filters.search?.trim() || undefined, page: filters.page ?? 1, pageSize: filters.pageSize ?? 25 }
  const result = useSalesDiscountOverrides(request, Boolean(from && to))
  const stores = useReportStores()
  const update = (changes: Partial<ReportFilters>) => setFilters(current => ({ ...current, ...changes, page: 1 }))
  const columns: ColumnDef<SalesDiscountOverrideItem>[] = useMemo(() => [
    { id: 'actor', header: 'المستخدم', cell: ({ row }) => <span>{row.actorDisplayName}{row.actorUserId && <span className="ms-2 text-xs text-muted-foreground" dir="ltr">{row.actorUserId.slice(0, 8)}</span>}</span>, className: 'min-w-40 whitespace-normal' },
    { id: 'invoices', header: 'الفواتير المتأثرة', accessorKey: 'invoiceCount', align: 'end', width: '125px' },
    { id: 'lines', header: 'سطور البيع', accessorKey: 'saleLineCount', align: 'end', width: '105px' },
    { id: 'discount', header: 'الخصم المسجل', align: 'end', width: '145px', cell: ({ row }) => <MoneyDisplay value={row.discountAmountText} currency="EGP" /> },
    { id: 'overrideCount', header: 'تجاوزات السعر', accessorKey: 'priceOverrideCount', align: 'end', width: '125px' },
    { id: 'overrideDelta', header: 'فرق السعر الأصلي', align: 'end', width: '155px', cell: ({ row }) => <MoneyDisplay value={row.priceOverrideDeltaText} currency="EGP" /> },
  ], [])
  const selectedColumns = columns.filter(column => visibleColumns.includes(column.id))
  const exportFile = async (excel: boolean) => {
    setBusy(true); setError('')
    try { const file = excel ? await reportsApi.exportSalesDiscountOverridesXlsx(request) : await reportsApi.exportSalesDiscountOverrides(request); saveDownload(file.blob, file.filename) }
    catch { setError('تعذر تجهيز التقرير. راجع الفترة والصلاحيات وحاول تاني.') }
    finally { setBusy(false) }
  }
  const print = async () => {
    setBusy(true); setError('')
    try {
      const total = result.data?.totalActorCount ?? 0
      if (total > 10_000) throw new Error('النتائج أكبر من حد الطباعة 10,000 مستخدم. ضيّق الفترة أو البحث.')
      const rows: SalesDiscountOverrideItem[] = []
      for (let page = 1; rows.length < total; page++) rows.push(...(await reportsApi.salesDiscountOverrides({ ...request, page, pageSize: 100 })).items)
      setPrintRows(rows); window.setTimeout(() => window.print(), 80)
    } catch (cause) { setError(cause instanceof Error ? cause.message : 'تعذر تجهيز التقرير للطباعة.') }
    finally { setBusy(false) }
  }
  useEffect(() => { const clear = () => setPrintRows(null); window.addEventListener('afterprint', clear); return () => window.removeEventListener('afterprint', clear) }, [])

  return <ReportWorkspace reportId="sales.discounts-overrides" title="الخصومات وتجاوزات السعر" purpose="الخصم المسجل وفروق السعر حسب المستخدم على سطور البيع المرحلة. فرق السعر مقارنة بالسعر الأصلي، ومش هو نفس الخصم المسجل." filters={{ ...filters, from: from || undefined, to: to || undefined }} onFiltersChange={next => setFilters(current => ({ ...current, ...next, page: 1 }))} search={filters.search ?? ''} onSearchChange={search => update({ search })} showPeriod actions={<ReportOutputMenu onCsv={() => void exportFile(false)} onExcel={() => void exportFile(true)} onPrint={() => void print()} disabled={busy || !result.data} />} columnOptions={columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))} visibleColumns={visibleColumns} onVisibleColumnsChange={setVisibleColumns}>
    {result.data && <section className="grid gap-2 sm:grid-cols-2 lg:grid-cols-4" aria-label="ملخص الخصومات وتجاوزات السعر">
      {[["الفواتير المتأثرة", String(result.data.invoiceCount)], ["سطور البيع المتأثرة", String(result.data.saleLineCount)], ["الخصم المسجل", result.data.discountAmountText], ["عدد تجاوزات السعر", String(result.data.priceOverrideCount)]].map(([label, value]) => <Card key={label}><CardContent className="p-3"><p className="text-xs text-muted-foreground">{label}</p><p className="mt-1 text-lg font-bold" dir="ltr">{label === 'الخصم المسجل' ? <MoneyDisplay value={value} currency="EGP" /> : value}</p></CardContent></Card>)}
      <Card className="sm:col-span-2 lg:col-span-4"><CardContent className="flex flex-wrap items-center justify-between gap-2 p-3"><span className="text-sm text-muted-foreground">صافي فرق السعر عن السعر الأصلي عبر سطور التجاوز</span><b dir="ltr"><MoneyDisplay value={result.data.priceOverrideDeltaText} currency="EGP" /></b></CardContent></Card>
    </section>}
    <div className="flex flex-wrap items-end gap-2"><Combobox id="discount-report-store" label="المخزن" className="w-52" value={filters.storeId ?? null} onChange={storeId => update({ storeId: storeId ?? undefined })} options={[{ value: '', label: 'كل المخازن' }, ...(stores.data ?? []).map(store => ({ value: store.id, label: store.nameAr }))]} placeholder="كل المخازن" searchPlaceholder="ابحث عن مخزن" /></div>
    {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
    {result.isError ? <ErrorState title="تعذر تحميل التقرير" message="راجع الفترة والصلاحيات ثم حاول تاني." onRetry={() => void result.refetch()} /> : result.data?.items.length ? <><DataTable columns={selectedColumns} data={result.data.items} /><Pagination pageIndex={(filters.page ?? 1) - 1} pageSize={filters.pageSize ?? 25} totalCount={result.data.totalActorCount} onPageChange={page => setFilters(current => ({ ...current, page: page + 1 }))} onPageSizeChange={pageSize => update({ pageSize })} /></> : <EmptyState title={result.isLoading ? 'جاري تحميل التقرير…' : 'مفيش خصومات أو تجاوزات سعر للفترة'} description="بيظهر هنا سطر البيع لما يكون عليه خصم مسجل أو تجاوز سعر معتمد." />}
    {printRows && result.data && <ReportPrintDocument title="الخصومات وتجاوزات السعر حسب المستخدم" period={<span dir="rtl">من <bdi dir="ltr">{from}</bdi> إلى <bdi dir="ltr">{to}</bdi></span>} filters={filters.storeId ? 'مخزن محدد' : 'كل المخازن'} generatedAt={new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'short', timeZone: time.data?.timeZoneId ?? 'Africa/Cairo' }).format(new Date())} note="الفواتير والسطور هنا من البيع التشغيلي المرحل فقط. الخصم المسجل وفروق السعر مقياسان منفصلان؛ المستخدم غير المتاح في سجل البيع يظهر غير محدد." columns={selectedColumns} rows={printRows} totals={<span>{result.data.invoiceCount} فاتورة · {result.data.saleLineCount} سطر · خصم مسجل <bdi dir="ltr">{result.data.discountAmountText}</bdi> ج.م · فرق السعر الأصلي <bdi dir="ltr">{result.data.priceOverrideDeltaText}</bdi> ج.م</span>} />}
  </ReportWorkspace>
}
