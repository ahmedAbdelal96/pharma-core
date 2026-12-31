import { useEffect, useMemo, useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { AlertTriangle, ArrowUpRight, Bell, PackageSearch, RotateCcw, Search } from 'lucide-react'
import { Button, Card, CardContent, DataTable, EmptyState, ErrorState, Input, KpiCard, MoneyDisplay, Pagination } from '@/common/components'
import type { ColumnDef, SortState } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { useOwnerDashboard } from '../hooks/use-owner-dashboard'
import { reportsApi } from '../services/reports.api'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { saveDownload, SavedViewsToolbar } from '../components/ReportWorkspace'
import { parseReportCsv } from '../utils/parse-report-csv'
import type { OwnerDashboardParams, OwnerDashboardPeriod, OwnerDashboardProductRow } from '../types/owner-dashboard.types'

const periods: { value: OwnerDashboardPeriod; label: string }[] = [
  { value: 'today', label: 'النهارده' },
  { value: 'yesterday', label: 'امبارح' },
  { value: 'last7days', label: 'آخر 7 أيام' },
  { value: 'thisMonth', label: 'الشهر الحالي' },
  { value: 'lastMonth', label: 'الشهر اللي فات' },
]
const number = (value: number) => new Intl.NumberFormat('ar-EG-u-nu-latn').format(value)
const money = (value?: string | null) => value == null || value === '' ? 'غير محسوم' : <MoneyDisplay value={value} currency="EGP" size="sm" />

function DrillCard({ title, value, subtitle, to, accent }: { title: string; value: React.ReactNode; subtitle: string; to: string; accent?: 'teal' | 'blue' | 'green' | 'amber' | 'purple' | 'destructive' }) {
  return (
    <Link to={to} className="block rounded-xl focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring" aria-label={`${title} — افتح التفاصيل`}>
      <KpiCard title={title} value={value} subtitle={subtitle} accent={accent} icon={<ArrowUpRight className="size-4" />} className="h-full" />
    </Link>
  )
}

export function ReportsDashboardPage() {
  const [searchParams, setSearchParams] = useSearchParams()
  const period = (periods.some(item => item.value === searchParams.get('period')) ? searchParams.get('period') : 'today') as OwnerDashboardPeriod
  const customFrom = searchParams.get('from') || undefined
  const customTo = searchParams.get('to') || undefined
  const [productSearch, setProductSearch] = useState(() => searchParams.get('productSearch') ?? '')
  const [debouncedSearch, setDebouncedSearch] = useState(productSearch)
  const [exporting, setExporting] = useState(false)
  const [exportError, setExportError] = useState('')
  const [printRows, setPrintRows] = useState<string[][] | null>(null)
  const user = useCurrentUser()
  const canExport = Boolean(user.data?.permissions.includes('reports.export.standard') && user.data?.permissions.includes('reports.export.sensitive'))

  useEffect(() => {
    const timer = window.setTimeout(() => setDebouncedSearch(productSearch.trim()), 300)
    return () => window.clearTimeout(timer)
  }, [productSearch])

  const params: OwnerDashboardParams = useMemo(() => ({
    period: customFrom || customTo ? undefined : period,
    from: customFrom,
    to: customTo,
    productSearch: debouncedSearch || undefined,
    productSortBy: (['value', 'quantity', 'name', 'invoices'].includes(searchParams.get('productSortBy') ?? '')
      ? searchParams.get('productSortBy') : 'value') as OwnerDashboardParams['productSortBy'],
    productSortDirection: searchParams.get('productSortDirection') === 'asc' ? 'asc' : 'desc',
    productPage: Math.max(1, Number(searchParams.get('productPage')) || 1),
    productPageSize: [10, 25, 50, 100].includes(Number(searchParams.get('productPageSize'))) ? Number(searchParams.get('productPageSize')) : 10,
  }), [period, customFrom, customTo, debouncedSearch, searchParams])

  const dashboard = useOwnerDashboard(params)
  const data = dashboard.data

  const updateParams = (changes: Record<string, string | undefined>, replace = false) => {
    const next = new URLSearchParams(searchParams)
    for (const [key, value] of Object.entries(changes)) {
      if (value) next.set(key, value)
      else next.delete(key)
    }
    setSearchParams(next, { replace })
  }

  const from = data?.from ?? customFrom ?? ''
  const to = data?.to ?? customTo ?? ''
  const periodQuery = from && to ? `from=${from}&to=${to}` : ''
  const salesHref = `/reports/sales?${periodQuery}`
  const collectionsHref = `/reports/financial-activity?${periodQuery}&movementType=CustomerCollectionsNet`

  const productColumns: ColumnDef<OwnerDashboardProductRow>[] = [
    { id: 'name', header: 'الصنف', sortable: true, className: 'min-w-48 whitespace-normal', cell: ({ row }) => <Link className="font-medium text-primary hover:underline" to={`/reports/sales?${periodQuery}&search=${encodeURIComponent(row.productNameAr)}`}>{row.productNameAr}</Link> },
    { id: 'quantity', header: 'الكمية المباعة (بالوحدة)', sortable: true, align: 'end', cell: ({ row }) => <span className="tabular-nums"><bdi dir="ltr">{row.quantityText}</bdi> {row.unitNameAr}</span> },
    { id: 'value', header: 'قيمة سطور البيع بعد الخصم', sortable: true, align: 'end', cell: ({ row }) => money(row.lineValueText) },
    { id: 'invoices', header: 'عدد الفواتير', sortable: true, align: 'end', cell: ({ row }) => number(row.invoiceCount) },
  ]

  const download = async (run: () => Promise<{ blob: Blob; filename: string }>) => {
    setExporting(true); setExportError('')
    try { const file = await run(); saveDownload(file.blob, file.filename) }
    catch { setExportError('تعذر تجهيز الملف. راجع الفترة والصلاحيات وحد 10,000 سجل ثم حاول تاني.') }
    finally { setExporting(false) }
  }

  const print = async () => {
    // Print the exact full rows of the backend export (one snapshot), never a
    // frontend-rebuilt subset that could drift from CSV/Excel/PDF.
    setExporting(true); setExportError('')
    try {
      const file = await reportsApi.exportOwnerDashboard(params)
      const rows = parseReportCsv(await file.blob.text()).slice(1)
      setPrintRows(rows.map(row => row.slice(0, 4)))
      window.setTimeout(() => window.print(), 80)
    } catch { setExportError('تعذر تجهيز الطباعة كاملة. ضيّق بحث الأصناف أو استخدم التصدير.') }
    finally { setExporting(false) }
  }

  if (dashboard.isError) return <ErrorState title="تعذر تحميل لوحة المتابعة" message="راجع الاتصال والصلاحيات ثم حاول تاني." onRetry={() => { void dashboard.refetch() }} />

  return (
    <div className="space-y-5" dir="rtl">
      <div className="space-y-5 print:hidden">
      <header className="flex flex-wrap items-start justify-between gap-3 print:hidden">
        <div>
          <h1 className="text-xl font-bold">لوحة متابعة الصيدلية</h1>
          <p className="mt-1 text-sm text-muted-foreground">
            {data ? `${data.periodLabelAr} · من ${data.from} إلى ${data.to} · يوم العمل ${data.businessDate} (${data.timeZoneId})` : 'جاري تحميل أرقام الفترة…'}
          </p>
          <p className="mt-1 text-xs text-muted-foreground">كل رقم له تعريف واحد، وبيفتح التقرير أو الشاشة اللي جاي منها بنفس الفترة.</p>
        </div>
        {canExport && data && (
          <ReportOutputMenu sensitive
            disabled={exporting}
            onCsv={() => download(() => reportsApi.exportOwnerDashboard(params))}
            onExcel={() => download(() => reportsApi.exportOwnerDashboardExcel(params))}
            onPdf={() => download(() => reportsApi.exportOwnerDashboardPdf(params))}
            onPrint={print}
          />
        )}
      </header>

      <div className="flex flex-wrap items-center gap-2 print:hidden" role="group" aria-label="فترة لوحة المتابعة">
        {periods.map(item => (
          <Button key={item.value} type="button" size="sm"
            variant={!customFrom && !customTo && period === item.value ? 'default' : 'outline'}
            aria-pressed={!customFrom && !customTo && period === item.value}
            onClick={() => updateParams({ period: item.value === 'today' ? undefined : item.value, from: undefined, to: undefined, productPage: undefined })}>
            {item.label}
          </Button>
        ))}
        <label className="ms-2 flex items-center gap-1 text-xs text-muted-foreground">من
          <Input type="date" className="h-8 w-36" value={customFrom ?? ''} onChange={event => updateParams({ from: event.target.value || undefined, productPage: undefined })} />
        </label>
        <label className="flex items-center gap-1 text-xs text-muted-foreground">إلى
          <Input type="date" className="h-8 w-36" value={customTo ?? ''} onChange={event => updateParams({ to: event.target.value || undefined, productPage: undefined })} />
        </label>
        <SavedViewsToolbar reportId="owner.dashboard"
          filters={{ period: customFrom || customTo ? undefined : period, from: customFrom, to: customTo, productSearch: debouncedSearch || undefined, productSortBy: params.productSortBy, productSortDirection: params.productSortDirection, productPageSize: params.productPageSize } as never}
          visibleColumns={['section', 'metric', 'value', 'basis']}
          onApply={value => {
            const saved = value as unknown as Record<string, string | undefined>
            setProductSearch(saved.productSearch ?? '')
            setSearchParams(new URLSearchParams(Object.entries({
              period: saved.period, from: saved.from, to: saved.to, productSearch: saved.productSearch,
              productSortBy: saved.productSortBy, productSortDirection: saved.productSortDirection,
              productPageSize: saved.productPageSize,
            }).filter(([, v]) => v) as [string, string][]))
          }} />
        {(searchParams.toString() || productSearch) && (
          <Button type="button" size="sm" variant="ghost" onClick={() => { setProductSearch(''); setSearchParams(new URLSearchParams()) }}>
            <RotateCcw className="me-1 size-4" />تصفير الفلاتر
          </Button>
        )}
      </div>
      {exportError && <p role="alert" className="rounded-md bg-destructive-muted p-3 text-sm text-destructive">{exportError}</p>}
      {dashboard.isLoading && <p className="text-sm text-muted-foreground">جاري تحميل اللوحة…</p>}
      {data && !data.sales && !data.collections && !data.purchases && !data.held && !data.cash && !data.customers && !data.suppliers && !data.inventory && !data.products && !data.alerts && (
        <EmptyState icon={<PackageSearch className="size-8" />} title="مفيش أقسام متاحة بصلاحياتك" description="كل قسم في اللوحة محتاج صلاحية البيانات بتاعته، ومش هنعرض أرقام صفر بدل المحجوب." />
      )}

      {data?.alerts && data.alerts.totalCount > 0 && (
        <Link to="/reports/alerts" className="flex flex-wrap items-center gap-3 rounded-xl border border-warning bg-warning-muted p-4 print:hidden">
          <Bell className="size-5 text-warning-foreground" />
          <span className="font-semibold">تنبيهات محتاجة متابعة: {number(data.alerts.totalCount)}</span>
          <span className="text-sm">حرجة {number(data.alerts.criticalCount)} · تحذير {number(data.alerts.warningCount)}</span>
          <span className="ms-auto text-sm font-medium">افتح التنبيهات واتصرف <ArrowUpRight className="inline size-4" /></span>
        </Link>
      )}

      {data?.sales && (
        <section aria-label="المبيعات والمرتجعات" className="space-y-2">
          <h2 className="font-semibold">المبيعات والمرتجعات في الفترة</h2>
          <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
            <DrillCard title="إجمالي فواتير البيع المرحلة قبل المرتجعات" value={money(data.sales.grossInvoiceValueText)}
              subtitle={`${number(data.sales.invoiceCount)} فاتورة · شامل الخدمات الإضافية · نفس إجمالي تقرير المبيعات`} to={salesHref} accent="green" />
            <DrillCard title="مرتجعات تجارية مرحلة في الفترة" value={money(data.sales.returnsValueText)}
              subtitle={`${number(data.sales.returnsCount)} مستند مرتجع بتاريخ حدوث المرتجع`} to={`/reports/sales-returns?${periodQuery}`} accent="amber" />
            <DrillCard title="صافي المبيعات شامل الخدمات بعد مرتجعات الفترة" value={money(data.sales.netSalesText)}
              subtitle={data.sales.netSalesUnavailableReasonAr ?? 'إجمالي الفواتير ناقص مرتجعات الفترة'} to={salesHref} accent="teal" />
            <DrillCard title="إيراد الخدمات الإضافية" value={money(data.sales.serviceIncomeText)}
              subtitle={`منفصل عن مبيعات الأصناف (${data.sales.productLineValueText} ج.م بعد الخصم) · خصومات ${data.sales.discountsText} ج.م`} to={salesHref} accent="purple" />
          </div>
        </section>
      )}

      <section aria-label="التحصيل والمشتريات والمعلق" className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
        {data?.collections && (
          <DrillCard title="تحصيلات عملاء مستلمة في الفترة" value={money(data.collections.amountText)}
            subtitle={`${number(data.collections.collectionCount)} عملية · دي فلوس دخلت، مش مبيعات${data.collections.undatedCollectionCount ? ` · ${number(data.collections.undatedCollectionCount)} من غير تاريخ عمل (${data.collections.undatedAmountText} ج.م) خارج الفترة` : ''}`}
            to={collectionsHref} accent="blue" />
        )}
        {data?.purchases && (
          <DrillCard title="قيمة فواتير الشراء المرحلة بتاريخ الفاتورة" value={money(data.purchases.postedInvoiceValueText)}
            subtitle={`${number(data.purchases.postedInvoiceCount)} فاتورة · ${number(data.purchases.postedReceiptCount)} استلام مرحل في الفترة`} to={`/reports/purchases-analysis?status=Posted&${periodQuery}`} accent="amber" />
        )}
        {data?.held?.heldSalesCount != null && (
          <DrillCard title="فواتير بيع معلقة الآن" value={`${number(data.held.heldSalesCount)} فاتورة`}
            subtitle={`قيمة معروفة ${data.held.heldSalesKnownValueText ?? 'غير محسومة'} ج.م${data.held.heldSalesUnknownValueCount ? ` · ${number(data.held.heldSalesUnknownValueCount)} قيمتها غير محسومة` : ''}${data.held.oldestHeldSaleAgeDays != null ? ` · أقدمها من ${number(data.held.oldestHeldSaleAgeDays)} يوم` : ''} · لا تدخل المبيعات`}
            to="/reports/held-sales" accent="destructive" />
        )}
        {data?.held?.heldPurchasesCount != null && (
          <DrillCard title="فواتير شراء معلقة الآن" value={`${number(data.held.heldPurchasesCount)} فاتورة`}
            subtitle={`قيمتها ${data.held.heldPurchasesValueText ?? 'غير محسومة'} ج.م${data.held.oldestHeldPurchaseAgeDays != null ? ` · أقدمها من ${number(data.held.oldestHeldPurchaseAgeDays)} يوم` : ''}${data.held.postingFailedPurchasesCount ? ` · ${number(data.held.postingFailedPurchasesCount)} فشل ترحيلها` : ''} · لا تدخل المشتريات`}
            to={`/reports/purchases-analysis?status=Held&${periodQuery}`} accent="destructive" />
        )}
      </section>

      {data?.cash && (
        <section aria-label="النقدية والحسابات" className="space-y-2">
          <div className="flex flex-wrap items-baseline justify-between gap-2">
            <h2 className="font-semibold">النقدية والحسابات دلوقتي</h2>
            <Link to="/reports/cash-position" className="text-sm font-medium text-primary print:hidden">مركز النقدية <ArrowUpRight className="inline size-4" /></Link>
          </div>
          <Card><CardContent className="p-0">
            <div className="grid sm:grid-cols-2 xl:grid-cols-4">
              {data.cash.byType.map(slice => (
                <div key={slice.type} className="border-b border-border p-4 sm:border-e">
                  <p className="text-xs text-muted-foreground">{slice.typeLabelAr} · {number(slice.accountCount)} حساب نشط</p>
                  <div className="mt-1 text-lg font-bold">{money(slice.balanceText)}</div>
                </div>
              ))}
            </div>
            <div className="flex flex-wrap gap-x-6 gap-y-1 border-t border-border p-4 text-sm">
              <span>إجمالي حسابات التشغيل النشطة بالجنيه: {money(data.cash.operatingEgpBalanceText)}</span>
              {data.cash.inactiveAccountsWithBalance > 0 && (
                <span className="font-medium text-destructive"><AlertTriangle className="me-1 inline size-4" />
                  {number(data.cash.inactiveAccountsWithBalance)} حساب غير نشط له رصيد {data.cash.inactiveBalanceText} ج.م — خارج إجمالي التشغيل ولازم يتصفى
                </span>
              )}
              {data.cash.nonEgp.map(slice => (
                <span key={`${slice.type}-${slice.currency}`}>{slice.typeLabelAr} ({slice.currency}): <bdi dir="ltr">{slice.balanceText}</bdi> — لا تُجمع مع الجنيه</span>
              ))}
              {data.cash.pendingOpeningBalances > 0 && <span>أرصدة افتتاحية مستنية اعتماد: {number(data.cash.pendingOpeningBalances)}</span>}
              {data.cash.reconciliationExceptions > 0 && <span className="text-destructive">استثناءات تسوية: {number(data.cash.reconciliationExceptions)}</span>}
            </div>
          </CardContent></Card>
        </section>
      )}

      {(data?.customers || data?.suppliers) && (
        <section aria-label="العملاء والموردون" className="grid gap-3 lg:grid-cols-2">
          {data.customers && (
            <Card><CardContent className="space-y-2 p-4">
              <div className="flex items-center justify-between"><h2 className="font-semibold">العملاء دلوقتي</h2>
                <Link to={`/reports/customer-aging?asOf=${data.businessDate}`} className="text-sm font-medium text-primary print:hidden">أعمار أرصدة العملاء <ArrowUpRight className="inline size-4" /></Link></div>
              <div>عليه: {money(data.customers.positiveDirectionText)} ({number(data.customers.positiveCount)} عميل)</div>
              <div>له عند الصيدلية: {money(data.customers.negativeDirectionText)} ({number(data.customers.negativeCount)} عميل) — رصيده بعد خصم اللي عليه</div>
              <div className="text-sm text-muted-foreground">الصافي (عليه ناقص له): {money(data.customers.netText)}</div>
            </CardContent></Card>
          )}
          {data.suppliers && (
            <Card><CardContent className="space-y-2 p-4">
              <div className="flex items-center justify-between"><h2 className="font-semibold">الموردون دلوقتي</h2>
                <Link to={`/reports/supplier-aging?asOf=${data.businessDate}`} className="text-sm font-medium text-primary print:hidden">أعمار أرصدة الموردين <ArrowUpRight className="inline size-4" /></Link></div>
              <div>علينا للموردين: {money(data.suppliers.positiveDirectionText)} ({number(data.suppliers.positiveCount)} مورد)</div>
              <div>لنا عند الموردين: {money(data.suppliers.negativeDirectionText)} ({number(data.suppliers.negativeCount)} مورد)</div>
              <div className="text-sm text-muted-foreground">الصافي (علينا ناقص لنا): {money(data.suppliers.netText)} — الاتجاهين ظاهرين ومش بيخفوا بعض</div>
            </CardContent></Card>
          )}
        </section>
      )}

      {data?.inventory && (
        <section aria-label="النواقص والصلاحية" className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
          <DrillCard title="النواقص المفتوحة" value={data.inventory.shortagesCount == null ? 'غير متاح بصلاحيتك' : `${number(data.inventory.shortagesCount)} صنف`}
            subtitle={data.inventory.shortagesCount == null ? 'محتاجة صلاحية النواقص' : `تلقائية ${number(data.inventory.automaticShortagesCount ?? 0)} · مسجلة يدويًا ${number(data.inventory.manualShortagesCount ?? 0)}`}
            to="/reports/shortages" accent="amber" />
          <DrillCard title="منتهية الصلاحية ولها رصيد" value={`${number(data.inventory.expiredCount)} مركز مخزون`}
            subtitle="افتح تقرير الصلاحية واتصرف" to="/reports/expiry?bucket=Expired&horizonDays=180" accent="destructive" />
          <DrillCard title={`قربت تنتهي خلال ${number(data.inventory.expiryHorizonDays)} يوم`} value={`${number(data.inventory.nearExpiryCount)} مركز مخزون`}
            subtitle={`حتى ${data.inventory.expiryHorizonEndDate} · نفس أفق تقرير الصلاحية الافتراضي`} to="/reports/expiry?bucket=NearExpiry&horizonDays=180" accent="amber" />
          <DrillCard title="من غير تاريخ صلاحية موثق" value={`${number(data.inventory.unknownExpiryCount)} مركز مخزون`}
            subtitle="المجهول مش معناه سليم" to="/reports/expiry?bucket=UnknownExpiry&horizonDays=180" accent="purple" />
        </section>
      )}

      {data?.products && (
        <section aria-label="أداء الأصناف" className="space-y-2">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div>
              <h2 className="font-semibold">أداء الأصناف في الفترة — كل صنف ووحدة لوحدهم</h2>
              <div className="text-xs text-muted-foreground">
                الترتيب الافتراضي بقيمة سطور البيع بعد الخصم، مش بعدد السطور. الكميات لا تُجمع بين وحدات مختلفة.
                إجمالي كل النتائج المطابقة: {money(data.products.filteredLineValueText)} في {number(data.products.filteredInvoiceCount)} فاتورة · {number(data.products.totalCount)} صنف/وحدة.
              </div>
              {params.productSortBy === 'quantity' && <p className="text-xs font-medium text-warning-foreground">تنبيه: ترتيب الكمية بيقارن أرقام وحدات مختلفة (علبة وشريط وقرص) فمش مقارنة عادلة بين الأصناف.</p>}
            </div>
            <label className="relative print:hidden">
              <Search className="pointer-events-none absolute start-2 top-2.5 size-4 text-muted-foreground" />
              <Input value={productSearch} placeholder="دور على صنف" aria-label="بحث في أداء الأصناف" className="ps-8"
                onChange={event => { setProductSearch(event.target.value); updateParams({ productSearch: event.target.value.trim() || undefined, productPage: undefined }, true) }} />
            </label>
          </div>
          {data.products.items.length === 0
            ? <EmptyState icon={<PackageSearch className="size-8" />} title="مفيش مبيعات أصناف مطابقة" description="غيّر الفترة أو بحث الصنف." />
            : <DataTable columns={productColumns} data={data.products.items}
                sort={{ columnId: params.productSortBy ?? 'value', direction: params.productSortDirection ?? 'desc' } satisfies SortState}
                onSortChange={sort => updateParams({ productSortBy: sort.columnId, productSortDirection: sort.direction, productPage: undefined })} />}
          <Pagination pageIndex={(params.productPage ?? 1) - 1} pageSize={params.productPageSize ?? 10} totalCount={data.products.totalCount}
            onPageChange={pageIndex => updateParams({ productPage: pageIndex === 0 ? undefined : String(pageIndex + 1) })}
            onPageSizeChange={pageSize => updateParams({ productPageSize: pageSize === 10 ? undefined : String(pageSize), productPage: undefined })} />
        </section>
      )}

      </div>
      {data && printRows && (
        <ReportPrintDocument title="لوحة متابعة الصيدلية"
          period={`${data.periodLabelAr} من ${data.from} إلى ${data.to}`}
          filters={`بحث الأصناف: ${debouncedSearch || 'بدون'} · ترتيب الأصناف: ${params.productSortBy} ${params.productSortDirection} · عدد السجلات: ${printRows.length}`}
          generatedAt={new Date(data.generatedAtUtc).toLocaleString('ar-EG')}
          note="الطباعة من نفس صفوف تصدير الخادم كاملة بالفلاتر والترتيب، والأقسام الظاهرة حسب صلاحيات المستخدم."
          columns={[{ id: 'section', header: 'القسم', cell: ({ row }) => row[0] }, { id: 'metric', header: 'المقياس', cell: ({ row }) => row[1] }, { id: 'value', header: 'القيمة', cell: ({ row }) => row[2] }, { id: 'basis', header: 'الأساس', cell: ({ row }) => row[3] }]}
          rows={printRows}
          totals={data.products ? <span>إجمالي قيمة سطور الأصناف المطابقة {data.products.filteredLineValueText} ج.م · {data.products.totalCount} صنف/وحدة</span> : undefined} />
      )}
    </div>
  )
}
