import { useState } from 'react'
import { Link } from 'react-router-dom'
import { ArrowUpRight } from 'lucide-react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useCustomersReport } from '../hooks/use-reports'
import type { CustomerReportRow } from '../types/customers-r10.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'

const shiftDate = (date: string, delta: number) => { const value = new Date(`${date}T00:00:00Z`); value.setUTCDate(value.getUTCDate() + delta); return value.toISOString().slice(0, 10) }
const masked = 'محجوب بالصلاحية'

export function CustomersReportPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'lastActivity' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const businessDate = pharmacyTime.data?.businessDate ?? ''
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const request: ReportFilters = {
    ...filters,
    from: filters.from ?? (businessDate ? shiftDate(businessDate, -29) : undefined),
    to: filters.to ?? (businessDate || undefined),
    search: deferredSearch || undefined,
  }
  const report = useCustomersReport(request, Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canBalance = permissions.includes('customers.financial.view')
  const canContact = permissions.includes('customers.contact.view')
  const canCollections = permissions.includes('reports.financial.view') && permissions.includes('cash.summary.view')
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<CustomerReportRow>(request, {
    csv: reportsApi.exportCustomersReport, excel: reportsApi.exportCustomersReportExcel, pdf: reportsApi.exportCustomersReportPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.customersReport({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId
  const when = (value?: string | null) => value ? r9DateTime(value, tz) : '—'

  const columns: ColumnDef<CustomerReportRow>[] = [
    { id: 'customer', header: 'العميل', sortable: true, width: '190px', cell: ({ row }) => <span className="space-y-0.5">
      <Link to={`/reports/customer-statement?customerId=${row.id}`} className="inline-flex items-center gap-1 font-semibold text-primary hover:underline">{row.nameAr}<ArrowUpRight className="size-3.5" /></Link>
      <span className="block text-[11px] text-muted-foreground"><BidiText>{row.code}</BidiText>{row.isNew ? ' · جديد في الفترة' : ''}{row.isDormant ? ' · خامل' : ''}</span></span> },
    { id: 'status', header: 'الحالة', width: '90px', cell: ({ row }) => row.isActive ? 'نشط' : 'غير نشط' },
    ...(canContact ? [{ id: 'contact', header: 'التواصل', width: '150px', cell: ({ row }: { row: CustomerReportRow }) =>
      <span><BidiText>{row.mobile ?? row.phone ?? '—'}</BidiText>{row.address ? <span className="block text-[11px] text-muted-foreground">{row.address}</span> : null}</span> }] : []),
    ...(canBalance ? [
      { id: 'dueFrom', header: 'عليه', sortable: true, align: 'end' as const, width: '110px', cell: ({ row }: { row: CustomerReportRow }) => r9Money(row.dueFromText) },
      { id: 'dueTo', header: 'له عند الصيدلية', sortable: true, align: 'end' as const, width: '125px', cell: ({ row }: { row: CustomerReportRow }) => r9Money(row.dueToText) },
      { id: 'balance', header: 'الصافي واتجاهه', sortable: true, align: 'end' as const, width: '140px', cell: ({ row }: { row: CustomerReportRow }) =>
        <span>{r9Money(row.signedBalanceText)}<span className="block text-[11px] text-muted-foreground">{row.directionLabelAr}</span></span> },
      { id: 'limit', header: 'الحد الأقصى', align: 'end' as const, width: '120px', cell: ({ row }: { row: CustomerReportRow }) =>
        row.creditLimitText == null ? 'بدون حد (مفتوح)' : r9Money(row.creditLimitText) },
      { id: 'limitState', header: 'حالة الحد', width: '150px', cell: ({ row }: { row: CustomerReportRow }) => row.limitStateLabelAr ?? masked },
      { id: 'utilization', header: 'استخدام الحد %', sortable: true, align: 'end' as const, width: '110px', cell: ({ row }: { row: CustomerReportRow }) =>
        row.utilizationPercentText == null ? '—' : <BidiText>{row.utilizationPercentText}%</BidiText> },
      { id: 'oldestAge', header: 'عمر أقدم رصيد', sortable: true, align: 'end' as const, width: '120px', cell: ({ row }: { row: CustomerReportRow }) =>
        row.oldestBalanceAgeDays == null ? '—' : `${r9Number(row.oldestBalanceAgeDays)} يوم` },
    ] : []),
    { id: 'lastPurchase', header: 'آخر شراء', sortable: true, width: '140px', cell: ({ row }) => when(row.lastPurchaseAtUtc) },
    ...(canCollections ? [
      { id: 'lastCollection', header: 'آخر تحصيل', width: '140px', cell: ({ row }: { row: CustomerReportRow }) => when(row.lastCollectionAtUtc) },
      { id: 'periodCollections', header: 'تحصيلات الفترة', sortable: true, align: 'end' as const, width: '125px', cell: ({ row }: { row: CustomerReportRow }) => r9Money(row.periodCollectionsText) },
      { id: 'periodDeposits', header: 'توريدات الفترة', align: 'end' as const, width: '120px', cell: ({ row }: { row: CustomerReportRow }) => r9Money(row.periodDepositsText) },
    ] : []),
    { id: 'lastReturn', header: 'آخر مرتجع', width: '140px', cell: ({ row }) => when(row.lastReturnAtUtc) },
    { id: 'invoiceCount', header: 'فواتير الفترة', sortable: true, align: 'end', width: '100px', cell: ({ row }) => r9Number(row.periodInvoiceCount) },
    { id: 'periodSales', header: 'مبيعات الفترة شامل الخدمات', sortable: true, align: 'end', width: '155px', cell: ({ row }) => r9Money(row.periodSalesText) },
    { id: 'averageInvoice', header: 'متوسط الفاتورة', align: 'end', width: '120px', cell: ({ row }) => r9Money(row.periodAverageInvoiceText) },
    { id: 'periodReturns', header: 'مرتجعات تجارية في الفترة', align: 'end', width: '150px', cell: ({ row }) =>
      <span>{r9Money(row.periodReturnsCommercialText)}{row.periodUnknownReturnLines > 0
        ? <span className="block text-[11px] text-muted-foreground">+ {r9Number(row.periodUnknownReturnLines)} سطر غير محسوم</span> : null}</span> },
    { id: 'periodDiscounts', header: 'خصومات الفترة', align: 'end', width: '120px', cell: ({ row }) => r9Money(row.periodDiscountsText) },
    ...(canBalance ? [{ id: 'creditConsumption', header: 'دفع من رصيده في الفترة', align: 'end' as const, width: '145px', cell: ({ row }: { row: CustomerReportRow }) => r9Money(row.periodCreditConsumptionText) }] : []),
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))
  const totals = data?.totals

  return <ReportWorkspace reportId="customers.balances" title="العملاء وأرصدتهم"
    purpose="عليه وله بعد المقاصة داخل كل عميل لوحده كما في نهاية الفترة، فلا رصيد عميل يخفي دين عميل تاني. بدون حد يعني مفتوح، مش صفر ومش ممنوع. عمر الرصيد من تاريخ ترحيله، مش تاريخ استحقاق."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <Combobox id="customers-status" className="w-40" label="حالة العميل" value={filters.status ?? null}
        onChange={value => update({ status: value ?? undefined })}
        options={[{ value: '', label: 'كل العملاء' }, { value: 'active', label: 'نشط' }, { value: 'inactive', label: 'غير نشط' }]}
        placeholder="كل العملاء" searchPlaceholder="ابحث عن حالة" />
      {canBalance && <>
        <Combobox id="customers-direction" className="w-44" label="اتجاه الرصيد" value={filters.direction ?? null}
          onChange={value => update({ direction: value ?? undefined })}
          options={[{ value: '', label: 'كل الاتجاهات' }, { value: 'dueFrom', label: 'عليه' }, { value: 'dueTo', label: 'له عند الصيدلية' }, { value: 'settled', label: 'خالص' }, { value: 'withBalance', label: 'له رصيد أي اتجاه' }]}
          placeholder="كل الاتجاهات" searchPlaceholder="ابحث عن اتجاه" />
        <Combobox id="customers-limit" className="w-48" label="حالة الحد" value={filters.limitState ?? null}
          onChange={value => update({ limitState: value ?? undefined })}
          options={[{ value: '', label: 'كل حالات الحد' }, { value: 'open', label: 'بدون حد (مفتوح)' }, { value: 'withLimit', label: 'له حد' }, { value: 'over', label: 'عدّى الحد' }, { value: 'near', label: 'قرب من الحد' }, { value: 'within', label: 'داخل الحد' }]}
          placeholder="كل حالات الحد" searchPlaceholder="ابحث عن حالة حد" />
      </>}
      <Combobox id="customers-activity" className="w-52" label="نشاط الفترة" value={filters.activity ?? null}
        onChange={value => update({ activity: value ?? undefined })}
        options={[{ value: '', label: 'كل النشاط' }, { value: 'new', label: 'جديد اتسجل في الفترة' }, { value: 'bought', label: 'اشترى في الفترة' }, { value: 'dormant', label: 'خامل: اشترى قبلها ومشتراش فيها' }]}
        placeholder="كل النشاط" searchPlaceholder="ابحث عن نشاط" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="العملاء وأرصدتهم"
      period={`${request.from} — ${request.to} · الرصيد كما في نهاية ${data.balanceAsOf}`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="عليه وله بعد المقاصة داخل كل عميل. بدون حد يعني مفتوح. عمر الرصيد من تاريخ الترحيل، مش استحقاق."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>{r9Number(totals!.customerCount)} عميل · عليه {r9Money(totals!.dueFromTotalText)} · له {r9Money(totals!.dueToTotalText)} · الصافي {r9Money(totals!.netTotalText)} · مبيعات الفترة {r9Money(totals!.periodSalesText)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل تقرير العملاء" message="راجع الفترة والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : totals ? <>
        <R9Kpis items={[
          { label: 'عليه (بعد مقاصة كل عميل)', value: r9Money(totals.dueFromTotalText), hint: totals.dueFromCount == null ? masked : `${r9Number(totals.dueFromCount)} عميل عليه · كامل النتائج المطابقة` },
          { label: 'له عند الصيدلية', value: r9Money(totals.dueToTotalText), hint: totals.dueToCount == null ? masked : `${r9Number(totals.dueToCount)} عميل له رصيد دائن` },
          { label: 'الصافي (عليه − له)', value: r9Money(totals.netTotalText), hint: totals.settledCount == null ? masked : `${r9Number(totals.settledCount)} عميل خالص` },
          { label: 'عدّى الحد / قرب من الحد', value: totals.overLimitCount == null ? '—' : `${r9Number(totals.overLimitCount)} / ${r9Number(totals.nearLimitCount ?? 0)}`, hint: totals.openLimitCount == null ? masked : `${r9Number(totals.openLimitCount)} بدون حد مفتوح · ${r9Number(totals.withLimitCount ?? 0)} له حد` },
          { label: 'مبيعات الفترة شامل الخدمات', value: r9Money(totals.periodSalesText), hint: `${r9Number(totals.periodInvoiceCount)} فاتورة مرحلة` },
          { label: 'مرتجعات تجارية في الفترة', value: r9Money(totals.periodReturnsCommercialText), hint: totals.periodUnknownReturnLines > 0 ? `+ ${r9Number(totals.periodUnknownReturnLines)} سطر غير محسوم` : 'كل السطور محسومة' },
          { label: 'تحصيلات الفترة صافية بعد العكس', value: r9Money(totals.periodCollectionsText), hint: `منها توريدات ${totals.periodDepositsText ?? masked}` },
          { label: 'جديد / خامل في الفترة', value: `${r9Number(totals.newCount)} / ${r9Number(totals.dormantCount)}`, hint: 'الخامل اشترى قبل الفترة ومشتراش فيها' },
        ]} />
        <section className="grid gap-2 lg:grid-cols-2">
          <Card><CardContent className="space-y-2 p-4"><h2 className="text-sm font-bold">أكبر عليه (من النتائج المطابقة)</h2>
            {data!.topDebtors?.length ? <div className="flex flex-wrap gap-1.5">{data!.topDebtors.map(entry =>
              <Link key={entry.id} to={`/reports/customer-statement?customerId=${entry.id}`} className="rounded-md bg-muted/60 px-2 py-1 text-xs tabular-nums hover:underline">{entry.nameAr} · {entry.amountText} ج.م</Link>)}</div>
              : <p className="text-xs text-muted-foreground">{canBalance ? 'مفيش عليه في النتائج.' : masked}</p>}</CardContent></Card>
          <Card><CardContent className="space-y-2 p-4"><h2 className="text-sm font-bold">أكبر مشترين في الفترة</h2>
            {data!.topBuyers.length ? <div className="flex flex-wrap gap-1.5">{data!.topBuyers.map(entry =>
              <Link key={entry.id} to={`/reports/customer-statement?customerId=${entry.id}`} className="rounded-md bg-muted/60 px-2 py-1 text-xs tabular-nums hover:underline">{entry.nameAr} · {entry.amountText} ج.م</Link>)}</div>
              : <p className="text-xs text-muted-foreground">مفيش مشتريات في الفترة.</p>}</CardContent></Card>
        </section>
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">العملاء</h2>
              <p className="mt-1 text-xs text-muted-foreground">الإجماليات فوق لكامل النتائج المطابقة، مش الصفحة الحالية. دوس على العميل يفتح كشف حسابه.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data!.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data!.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'lastActivity', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.id} emptyTitle="مفيش عملاء مطابقين" />
            : <EmptyState title="مفيش عملاء مطابقين" description="غيّر الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data!.page ?? 1) - 1} pageSize={data!.pageSize} totalCount={data!.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل تقرير العملاء…" description="بنجهز الأرصدة ونشاط الفترة." />}
  </ReportWorkspace>
}
