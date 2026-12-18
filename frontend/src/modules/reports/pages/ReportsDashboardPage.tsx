import { useMemo, useState } from 'react'
import { Download, Printer, RefreshCw } from 'lucide-react'
import { Link } from 'react-router-dom'
import { Button, Card, CardContent, DataTable, KpiCard, MoneyDisplay, PageHeader, SearchField } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi } from '../services/reports.api'
import { useReportDashboard, useReportEmployees, useReportFinance, useReportCosting, useReportInventory, useReportMigration } from '../hooks/use-reports'
import type { ReportStockRow } from '../types/reports.types'
import { currencyAxisTicks } from '../utils/currency-axis-ticks'
import { formatExactQuantity, normalizeDecimalText } from '@/common/utils/exact-quantity-display'
import { BidiText } from '@/common/components'

const shiftDate = (value: string, days: number) => {
  const date = new Date(`${value}T00:00:00Z`)
  date.setUTCDate(date.getUTCDate() + days)
  return date.toISOString().slice(0, 10)
}
const count = (value: number) => new Intl.NumberFormat('ar-EG').format(value)

export function ReportsDashboardPage() {
  const user = useCurrentUser()
  const pharmacyTime = usePharmacyTime()
  const permissions = useMemo(() => new Set(user.data?.permissions ?? []), [user.data?.permissions])
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const businessDate = pharmacyTime.data?.businessDate ?? ''
  const effectiveTo = to || businessDate
  const effectiveFrom = from || (businessDate ? shiftDate(businessDate, -29) : '')
  const [bucket, setBucket] = useState('day')
  const [search, setSearch] = useState('')
  const dashboard = useReportDashboard(effectiveFrom || undefined, effectiveTo || undefined, bucket)
  const employees = useReportEmployees(effectiveFrom, effectiveTo, permissions.has('reports.employee.view') && Boolean(effectiveFrom && effectiveTo))
  const finance = useReportFinance(permissions.has('reports.financial.view'))
  const costing = useReportCosting(effectiveFrom, effectiveTo, permissions.has('reports.cost.view') && Boolean(effectiveFrom && effectiveTo))
  const migration = useReportMigration(permissions.has('reports.migration.view'))
  const stock = useReportInventory(search)
  const d = dashboard.data
  const stockColumns: ColumnDef<ReportStockRow>[] = [
    { id: 'product', header: 'الصنف', accessorKey: 'productNameAr', sortable: true },
    { id: 'store', header: 'المخزن', accessorKey: 'storeNameAr' },
    { id: 'quantity', header: 'الرصيد الفعلي', cell: ({ row }) => <span dir="ltr" className="tabular-nums">{row.exactNumerator && row.exactDenominator ? formatExactQuantity(row.exactNumerator, row.exactDenominator) ?? normalizeDecimalText(row.quantityText) : normalizeDecimalText(row.quantityText) || '—'} <BidiText>{row.unitNameAr}</BidiText></span> },
    { id: 'expiry', header: 'الصلاحية', cell: ({ row }) => row.expiryDate ?? 'غير محددة' },
    { id: 'status', header: 'حالة البيع', cell: ({ row }) => row.sellable ? <span className="text-emerald-700">متاح للبيع</span> : <span className="text-amber-800">غير متاح للبيع{row.nonSellableReason ? ` · ${({ Expired: 'منتهي الصلاحية', InactiveStore: 'المخزن غير نشط', LegacyEvidenceOnly: 'رصيد تاريخي', BatchIdentityUnverified: 'التشغيلة غير معتمدة', BatchExpiryConflict: 'بيانات التشغيلة والصلاحية غير متوافقة', ExpiryMissing: 'الصلاحية غير محددة', EstablishedZero: 'رصيد صفر معتمد', NotEstablished: 'الرصيد غير مثبت', UnresolvedUnit: 'وحدة غير محسومة', UnresolvedStore: 'مخزن غير محسوم', BlockedPendingApproval: 'ينتظر الاعتماد' } as Record<string, string>)[row.nonSellableReason] ?? 'راجع بيانات المخزون'}` : ''}</span> },
  ]
  const download = async () => {
    if (!effectiveFrom || !effectiveTo) return
    const { blob, filename } = await reportsApi.exportSales(effectiveFrom, effectiveTo)
    const href = URL.createObjectURL(blob); const link = document.createElement('a'); link.href = href; link.download = filename; link.click(); URL.revokeObjectURL(href)
  }
  return <main className="space-y-5 p-4 md:p-6 print:p-0">
    <PageHeader title="التقارير ومتابعة الصيدلية" subtitle="ملخص تشغيل من فواتير PharmaCore المرحلة وأرصدة المخزون الحالية. بيانات المصدر القديم تظهر منفصلة كدليل تاريخي." secondaryActions={<div className="flex gap-2 print:hidden"><Button variant="outline" onClick={() => window.print()}><Printer className="me-2 size-4"/>طباعة</Button>{permissions.has('reports.export.standard') && <Button variant="outline" onClick={download}><Download className="me-2 size-4"/>تصدير المبيعات CSV</Button>}</div>} />
    <div className="flex flex-wrap items-end gap-3 print:hidden"><label className="text-sm">من تاريخ<input className="mt-1 block rounded-md border bg-background p-2" type="date" value={effectiveFrom} onChange={e => setFrom(e.target.value)} /></label><label className="text-sm">إلى تاريخ<input className="mt-1 block rounded-md border bg-background p-2" type="date" value={effectiveTo} onChange={e => setTo(e.target.value)} /></label><div className="flex gap-1" role="group" aria-label="تجميع اتجاه البيع">{[['day', 'يومي'], ['week', 'أسبوعي'], ['month', 'شهري']].map(([key, label]) => <Button key={key} variant={bucket === key ? 'default' : 'outline'} onClick={() => setBucket(key)}>{label}</Button>)}</div><Button variant="outline" onClick={() => { void dashboard.refetch(); void finance.refetch() }}><RefreshCw className="me-2 size-4"/>تحديث</Button><Link className="text-sm font-semibold text-primary underline" to="/sales/invoices">فواتير البيع</Link></div>
    {dashboard.isError ? <Card><CardContent className="text-destructive">تعذر تحميل ملخص التقارير. <Button variant="outline" onClick={() => void dashboard.refetch()}>إعادة المحاولة</Button></CardContent></Card> : <>
      <section className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        <KpiCard title="فواتير البيع المرحلة" value={d ? count(d.postedSalesCount) : '…'} subtitle={`إجمالي ${d?.postedSalesValueText ?? '—'} ج.م • الفترة السابقة: ${d?.previousSalesCount ?? '—'} فاتورة / ${d?.previousSalesValueText ?? '—'} ج.م`} accent="green" />
        <KpiCard title="أصناف مباعة" value={d ? count(d.postedSalesLines) : '…'} subtitle="من فواتير المرحلة في الفترة" accent="blue" />
        <KpiCard title="مرتجعات البيع" value={d ? count(d.postedReturnsCount) : '…'} subtitle="مستندات مرتجع مرحلة، مستقلة عن البيع" accent="amber" />
        <KpiCard title="استلامات مشتريات" value={d ? count(d.postedPurchaseReceiptsCount) : '…'} subtitle="عمليات استلام مرحلة في الفترة" accent="purple" />
        <KpiCard title="أرصدة فعلية" value={d ? count(d.availableStockPositions) : '…'} subtitle={`${count(d?.sellableStockPositions ?? 0)} مركز متاح للبيع حسب قواعد المخزون`} />
        <KpiCard title="رصيد صفر معتمد" value={d ? count(d.zeroStockPositions) : '…'} subtitle="مراكز مثبتة بصفر" accent="amber" />
        <KpiCard title="منتهي الصلاحية" value={d ? count(d.expiredPositions) : '…'} subtitle="حسب تاريخ الصلاحية المسجل" accent="destructive" />
        <KpiCard title="قرب انتهاء الصلاحية" value={d ? count(d.nearExpiryPositions) : '…'} subtitle="خلال 90 يومًا من اليوم" accent="amber" />
      </section>
      <Card><CardContent><h2 className="mb-3 text-lg font-bold">اتجاه البيع اليومي</h2>{!d?.dailySales.length ? <p className="text-sm text-muted-foreground">لا توجد فواتير مرحلة خلال الفترة المختارة.</p> : <div className="flex h-48 items-end gap-2 overflow-x-auto border-b pb-2" role="img" aria-label="مخطط إجمالي البيع اليومي بالجنيه"><div aria-hidden="true" className="flex h-40 w-16 shrink-0 flex-col justify-between text-[10px] tabular-nums text-muted-foreground">{currencyAxisTicks(d.peakSalesValueText).map((tick, index) => <span key={index} className="whitespace-nowrap text-end">{tick} ج.م</span>)}</div><div className="flex min-w-full items-end justify-around gap-1">{d.dailySales.map(point => <div key={point.day} className="flex h-40 min-w-8 flex-col items-center justify-end gap-1" title={`${point.day}: ${point.valueText} جنيه`}><div className="flex h-32 w-5 items-end"><div className="w-full rounded-t bg-primary" style={{ height: `${point.heightPercent}%`, minHeight: point.heightPercent > 0 ? 4 : 0 }} /></div><span className="text-[10px] text-muted-foreground">{point.day.slice(5)}</span></div>)}</div></div>}</CardContent></Card>
      <Card><CardContent><h2 className="mb-3 text-lg font-bold">الأصناف الأكثر ظهورًا في فواتير البيع</h2>{!d?.topProducts.length ? <p className="text-sm text-muted-foreground">لا توجد أصناف مباعة خلال الفترة.</p> : <DataTable columns={[{ id: 'name', header: 'الصنف', accessorKey: 'nameAr' }, { id: 'lines', header: 'عدد السطور', accessorKey: 'lineCount' }, { id: 'value', header: 'إجمالي السطور بالجنيه', cell: ({ row }) => <MoneyDisplay value={row.valueText} currency="EGP" size="sm"/> }]} data={d.topProducts} getRowId={r => r.productId} />}</CardContent></Card>
      {permissions.has('reports.employee.view') && <Card><CardContent><h2 className="mb-3 text-lg font-bold">نشاط الكاشيرين</h2><p className="mb-2 text-xs text-muted-foreground">يعرض الفواتير المرتبطة بحساب المستخدم وقت الترحيل؛ لا يعتمد على كلمات مرور أو صلاحيات النظام القديم.</p><DataTable columns={[{ id: 'employee', header: 'المستخدم', accessorKey: 'name' }, { id: 'sales', header: 'فواتير البيع', accessorKey: 'salesCount' }, { id: 'value', header: 'إجمالي الفواتير', cell: ({ row }) => <MoneyDisplay value={row.salesValueText} currency="EGP" size="sm"/> }, { id: 'returns', header: 'مرتجعات البيع', accessorKey: 'returnsCount' }]} data={employees.data ?? []} isLoading={employees.isLoading} error={employees.error as Error | null} onRetry={() => void employees.refetch()} getRowId={(r, i) => r.userId ?? `unassigned-${i}`} emptyTitle="لا يوجد نشاط موظفين في الفترة" /></CardContent></Card>}
      {permissions.has('reports.financial.view') && <section className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">{finance.data ? <><KpiCard title="رصيد الحسابات المالية" value={<MoneyDisplay value={finance.data.confirmedCashBalanceText} currency="EGP" size="lg"/>} subtitle={`${count(finance.data.activeCashAccounts)} حساب نشط`} accent="green"/><KpiCard title="مديونية العملاء المؤكدة" value={<MoneyDisplay value={finance.data.customerReceivableText} currency="EGP" size="lg"/>} accent="blue"/><KpiCard title="مستحقات الموردين المؤكدة" value={<MoneyDisplay value={finance.data.supplierPayableText} currency="EGP" size="lg"/>} accent="amber"/><KpiCard title="أرصدة بداية تنتظر اعتماد" value={count(finance.data.pendingOpeningBalances)} /><KpiCard title="فروق مطابقة نقدية" value={count(finance.data.reconciliationExceptions)} accent="destructive"/></> : <Card><CardContent>ملخص الحسابات جارٍ تحميله أو غير متاح.</CardContent></Card>}</section>}
      {permissions.has('reports.cost.view') && <Card><CardContent className="space-y-3"><div className="flex flex-wrap items-start justify-between gap-2"><div><h2 className="text-lg font-bold">التكلفة وتغطية المخزون</h2><p className="mt-1 text-xs text-muted-foreground">القيم المعروضة من طبقات التكلفة المعروفة فقط؛ أي رصيد أو تكلفة غير محسومة تفضل واضحة وما تتحسبش بصفر.</p></div>{permissions.has('inventory.cost.review') && <Link className="text-sm font-semibold text-primary underline" to="/inventory/cost-review/opening">مراجعة تكلفة رصيد البداية</Link>}</div>{costing.isError ? <p role="alert" className="text-sm text-destructive">تعذر تحميل ملخص التكلفة. راجع صلاحية عرض التكلفة وحاول تاني.</p> : costing.data ? <><div className="grid gap-2 sm:grid-cols-2 xl:grid-cols-4"><KpiCard title="قيمة تكلفة معروفة — فعلي" value={<MoneyDisplay value={costing.data.knownPhysicalInventoryValueText} currency="EGP" size="md"/>} subtitle={`${count(costing.data.fullyKnownCostPositionCount)} موضع تكلفة مكتمل · ${count(costing.data.partialCostPositionCount + costing.data.unknownCostPositionCount)} يحتاج مراجعة`}/><KpiCard title="قيمة معروفة — قابل للبيع" value={<MoneyDisplay value={costing.data.knownSellableInventoryValueText} currency="EGP" size="md"/>} subtitle="حسب أهلية البيع المعتمدة في المخزون" accent="green"/><KpiCard title="تكلفة البيع المسجلة" value={<MoneyDisplay value={costing.data.releasedCostText} currency="EGP" size="md"/>} subtitle={`${count(costing.data.verifiedCostLineCount)} سطر مؤكد من ${count(costing.data.saleLineCount)}`} accent="blue"/><KpiCard title="عكس تكلفة المرتجعات" value={<MoneyDisplay value={costing.data.salesReturnCostReversalText} currency="EGP" size="md"/>} subtitle={`${count(costing.data.unresolvedCostMovementCount)} حركة تكلفة غير محسومة`} accent="amber"/></div><p className="text-xs text-muted-foreground">{costing.data.saleCostCoverageComplete ? 'تكلفة سطور البيع في الفترة مكتملة حسب السجلات المرحلة.' : `تغطية تكلفة السطور: مؤكد ${count(costing.data.verifiedCostLineCount)} · صفر مؤكد ${count(costing.data.verifiedZeroCostLineCount)} · جزئي ${count(costing.data.partialCostLineCount)} · غير محسوم ${count(costing.data.unknownCostLineCount)}.`} الربح والهامش غير معروضين قبل اكتمال ربط صافي المبيعات والمرتجعات بسياسة موحدة.</p></> : <p role="status" className="text-sm text-muted-foreground">جاري تحميل التكلفة للفترة المحددة…</p>}</CardContent></Card>}
      {permissions.has('reports.migration.view') && migration.data && <Card><CardContent><h2 className="mb-2 text-lg font-bold">الدليل التاريخي وجودة الاستيراد</h2><p>سجلات مالية قديمة محفوظة كدليل: {count(migration.data.legacyFinancialEvidenceRows)}، تحتاج مراجعة: {count(migration.data.legacyFinancialReviewRows)}.</p><p>صفوف مبيعات قديمة: {count(migration.data.sourceSalesRows)}، مشتريات قديمة: {count(migration.data.sourcePurchaseRows)}.</p><p>آخر تحديث ناجح: {migration.data.lastSuccessfulLegacyRefreshUtc ? new Date(migration.data.lastSuccessfulLegacyRefreshUtc).toLocaleString('ar-EG') : 'لا يوجد تحديث مسجل'}.</p><Link className="mt-2 inline-block text-primary underline" to="/legacy-import">مراجعة الاستيراد</Link><Link className="ms-4 inline-block text-primary underline" to="/sales/history">سجل المبيعات التاريخي</Link></CardContent></Card>}
      <Card><CardContent><div className="mb-3 flex flex-wrap items-center justify-between gap-2"><h2 className="text-lg font-bold">الرصيد حسب المخزن والصلاحية</h2><SearchField value={search} onChange={setSearch} placeholder="ابحث عن صنف" /></div><DataTable columns={stockColumns} data={stock.data ?? []} isLoading={stock.isLoading} error={stock.error as Error | null} onRetry={() => void stock.refetch()} getRowId={(r, i) => `${r.productId}-${r.storeId}-${r.unitId}-${r.expiryDate ?? 'none'}-${i}`} emptyTitle="لا توجد أرصدة مطابقة" /></CardContent></Card>
      <Card><CardContent><h2 className="mb-2 text-lg font-bold">المقاييس غير المتاحة</h2><ul className="list-inside list-disc text-sm text-muted-foreground">{d?.unavailableMetrics.map(text => <li key={text}>{text}</li>)}</ul><p className="mt-3 text-xs text-muted-foreground">أساس الفترة: يوم العمل بتوقيت الصيدلية ({pharmacyTime.data?.timeZoneId ?? 'جارٍ تحديد التوقيت'})، وحد النهاية شامل. التاريخ التاريخي للمصدر لا يُخلط مع هذا التقرير.</p></CardContent></Card>
    </>}
  </main>
}
