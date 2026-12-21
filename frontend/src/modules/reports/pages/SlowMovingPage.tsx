import { useEffect, useMemo, useState } from 'react'
import { Card, CardContent, Combobox, DataTable, Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { ReportWorkspace } from '../components/ReportWorkspace'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { useReportStores, useSlowMoving } from '../hooks/use-reports'
import { reportsApi } from '../services/reports.api'
import type { ReportFilters } from '../services/reports.api'
import type { SlowMovingItem } from '../types/reports.types'

const statusLabels = { NoVerifiedSalesHistory: 'مفيش بيع تشغيلي موثق', SlowMoving: 'مفيش حركة بيع خلال الفترة', Moving: 'له حركة بيع' }
export function SlowMovingPage() {
  const [periodDays, setPeriodDays] = useState(30)
  const [storeId, setStoreId] = useState('')
  const [page, setPage] = useState(1)
  const [printRows, setPrintRows] = useState<SlowMovingItem[] | null>(null)
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const report = useSlowMoving(periodDays, storeId || undefined, page)
  const stores = useReportStores()
  const columns: ColumnDef<SlowMovingItem>[] = useMemo(() => [
    { id: 'product', header: 'الصنف', accessorKey: 'productNameAr', className: 'min-w-44 whitespace-normal' },
    { id: 'store', header: 'المخزن', accessorKey: 'storeNameAr', width: '140px' },
    { id: 'quantity', header: 'الرصيد القابل للبيع', align: 'end', cell: ({ row }) => <bdi dir="ltr" className="font-mono">{row.quantityText ?? 'غير محسوم'} {row.unitNameAr}</bdi> },
    { id: 'periodSales', header: 'سطور البيع بالفترة', align: 'end', accessorKey: 'selectedPeriodSaleLines' },
    { id: 'lifetimeSales', header: 'سطور بيع موثقة', align: 'end', accessorKey: 'verifiedLifetimeSaleLines' },
    { id: 'status', header: 'الحالة', cell: ({ row }) => statusLabels[row.activityStatus] },
  ], [])
  const filters: ReportFilters = { page, pageSize: 25, storeId: storeId || undefined }
  const printAll = async () => {
    setBusy(true); setError('')
    try {
      const rows: SlowMovingItem[] = []
      const first = await reportsApi.slowMoving({ periodDays, storeId: storeId || undefined, page: 1, pageSize: 100 })
      if (first.totalCount > 10_000) throw new Error('النتائج أكبر من حد الطباعة الآمن. اختار مخزنًا محددًا.')
      rows.push(...first.items)
      for (let current = 2; rows.length < first.totalCount; current++) rows.push(...(await reportsApi.slowMoving({ periodDays, storeId: storeId || undefined, page: current, pageSize: 100 })).items)
      setPrintRows(rows); window.setTimeout(() => window.print(), 80)
    } catch (e) { setError(e instanceof Error ? e.message : 'تعذر تجهيز الطباعة.') } finally { setBusy(false) }
  }
  useEffect(() => { const clear = () => setPrintRows(null); window.addEventListener('afterprint', clear); return () => window.removeEventListener('afterprint', clear) }, [])
  return <ReportWorkspace title="الأصناف بطيئة الحركة" purpose="أصناف برصيد قابل للبيع لم تسجل حركة بيع خلال الفترة؛ الأصناف التي لا يوجد لها تاريخ بيع موثق تظهر منفصلة." filters={filters} onFiltersChange={() => setPage(1)} actions={<ReportOutputMenu onPrint={() => void printAll()} disabled={busy || !report.data?.totalCount} />} toolbarFilters={<div className="flex flex-wrap gap-2"><Combobox id="slow-moving-period" className="w-44" label="فترة المراجعة" value={String(periodDays)} onChange={value => { setPeriodDays(Number(value)); setPage(1) }} options={[{value:'30',label:'آخر 30 يوم'},{value:'60',label:'آخر 60 يوم'},{value:'90',label:'آخر 90 يوم'}]} /><Combobox id="slow-moving-store" className="w-56" label="المخزن" value={storeId} onChange={value => { setStoreId(value ?? ''); setPage(1) }} options={[{value:'',label:'كل المخازن'}, ...(stores.data ?? []).map(store => ({value:store.id,label:store.nameAr}))]} /></div>} printDocument={printRows ? <ReportPrintDocument title="الأصناف بطيئة الحركة" period={`آخر ${periodDays} يوم`} filters={storeId ? 'مخزن محدد' : 'كل المخازن'} generatedAt={new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'short', timeZone: 'Africa/Cairo' }).format(new Date())} note="التقرير يعتمد على سطور البيع التشغيلية المرحلة فقط. السجلات التاريخية القديمة غير داخلة في احتساب الحركة." columns={columns} rows={printRows} totals={<span>{printRows.length} موضع مخزون</span>} /> : null}>
    {error && <p role="alert" className="rounded border border-destructive/30 p-2 text-sm text-destructive">{error}</p>}
    <Card><CardContent className="space-y-0 p-0"><div className="flex justify-between px-4 py-3"><div><h2 className="text-sm font-bold">أصناف تحتاج مراجعة</h2><p className="text-xs text-muted-foreground">الأصناف بدون أي سطور بيع موثقة منفصلة عن الأصناف التي تحركت سابقًا.</p></div>{report.isFetching && <span role="status" className="text-xs">تحديث…</span>}</div><DataTable columns={columns} data={report.data?.items ?? []} getRowId={row => `${row.productId}-${row.storeId}-${row.unitId}`} isLoading={report.isLoading} error={report.error as Error | null} emptyTitle="مفيش أصناف بطيئة الحركة" emptyDescription="الأصناف القابلة للبيع اللي مفيش عليها حركة خلال الفترة هتظهر هنا."/><Pagination pageIndex={page - 1} pageSize={25} totalCount={report.data?.totalCount ?? 0} onPageChange={index => setPage(index + 1)} /></CardContent></Card>
  </ReportWorkspace>
}
