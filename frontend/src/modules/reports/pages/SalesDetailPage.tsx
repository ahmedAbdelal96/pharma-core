import { useState } from 'react'
import { Link } from 'react-router-dom'
import { ArrowUpRight } from 'lucide-react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useReportAccounts, useSalesDetail } from '../hooks/use-reports'
import type { SalesDetailRow } from '../types/sales-r9.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { PAYMENT_METHOD_OPTIONS, R9Kpis, R9PartyFilters, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'

const shiftDate = (date: string, delta: number) => { const value = new Date(`${date}T00:00:00Z`); value.setUTCDate(value.getUTCDate() + delta); return value.toISOString().slice(0, 10) }

export function SalesDetailPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'postedAtUtc' })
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
  const report = useSalesDetail(request, Boolean(request.from && request.to))
  const accounts = useReportAccounts(Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canViewCustomers = permissions.includes('customers.view')
  const canViewEmployees = permissions.includes('employees.list.view') || permissions.includes('reports.employee.view')
  const canViewPayments = permissions.includes('reports.financial.view') && permissions.includes('cash.summary.view')
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<SalesDetailRow>(request, {
    csv: reportsApi.exportSalesDetail, excel: reportsApi.exportSalesDetailExcel, pdf: reportsApi.exportSalesDetailPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.salesDetail({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<SalesDetailRow>[] = [
    { id: 'number', header: 'رقم الفاتورة', sortable: true, width: '105px', cell: ({ row }) => <Link to={`/sales/invoices/${row.id}`} className="inline-flex items-center gap-1 font-semibold text-primary hover:underline"><BidiText>{row.documentNumber}</BidiText><ArrowUpRight className="size-3.5" /></Link> },
    { id: 'postedAtUtc', header: 'وقت الترحيل', sortable: true, width: '150px', cell: ({ row }) => r9DateTime(row.postedAtUtc, tz) },
    { id: 'store', header: 'المخزن', accessorKey: 'storeNameAr', width: '120px' },
    ...(canViewCustomers ? [{ id: 'customer', header: 'العميل', sortable: true, width: '150px', cell: ({ row }: { row: SalesDetailRow }) => row.customerNameAr ?? 'بدون عميل' }] : []),
    ...(canViewEmployees ? [{ id: 'employee', header: 'الموظف', sortable: true, width: '130px', cell: ({ row }: { row: SalesDetailRow }) => row.employeeName ?? 'بدون تسجيل موظف' }] : []),
    { id: 'lines', header: 'السطور', align: 'end', width: '70px', cell: ({ row }) => r9Number(row.lineCount) },
    { id: 'grossProduct', header: 'الأصناف قبل الخصم', align: 'end', width: '130px', cell: ({ row }) => r9Money(row.grossProductValueText) },
    { id: 'discount', header: 'إجمالي الخصم', sortable: true, align: 'end', width: '115px', cell: ({ row }) => r9Money(row.discountTotalText) },
    { id: 'productNet', header: 'الأصناف بعد الخصم', align: 'end', width: '130px', cell: ({ row }) => r9Money(row.productNetValueText) },
    { id: 'service', header: 'إيراد الخدمات', align: 'end', width: '115px', cell: ({ row }) => r9Money(row.serviceIncomeText) },
    { id: 'total', header: 'إجمالي الفاتورة شامل الخدمات', sortable: true, align: 'end', width: '150px', cell: ({ row }) => r9Money(row.invoiceTotalText) },
    { id: 'settlement', header: 'التسوية', width: '150px', cell: ({ row }) => row.settlementLabelAr },
    { id: 'settledNow', header: 'المسدد الآن', align: 'end', width: '115px', cell: ({ row }) => r9Money(row.settledNowAmountText) },
    { id: 'credit', header: 'الآجل', align: 'end', width: '100px', cell: ({ row }) => r9Money(row.creditAmountText) },
    { id: 'returns', header: 'مرتجعات على الفاتورة', align: 'end', width: '135px', cell: ({ row }) => r9Money(row.returnsAgainstInvoiceText) },
    { id: 'netAfterReturns', header: 'صافي الفاتورة بعد مرتجعاتها', align: 'end', width: '150px', cell: ({ row }) => r9Money(row.netAfterReturnsAgainstInvoiceText) },
    ...(canViewPayments ? [{ id: 'payments', header: 'توزيعات الدفع', width: '220px', cell: ({ row }: { row: SalesDetailRow }) => row.payments?.length
      ? row.payments.map(p => `${p.methodLabelAr}${p.accountName ? ` (${p.accountName})` : ''}: ${p.amountText}`).join('؛ ')
      : 'بدون توزيع دفع مسجل' }] : []),
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))
  const totals = data?.totals

  return <ReportWorkspace reportId="sales.detail" title="تفاصيل المبيعات"
    purpose="فواتير البيع المرحلة فقط بنفس تعريفات لوحة المالك: الإجمالي شامل الخدمات، والخصم من السطور، والتسوية من توزيعات الدفع الفعلية. المرتجعات على الفاتورة حتى الآن غير مرتجعات الفترة."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R9PartyFilters idPrefix="sales-detail" filters={filters} update={update} canViewCustomers={canViewCustomers} canViewEmployees={canViewEmployees} />
      <Combobox id="sales-detail-settlement" className="w-44" label="التسوية" value={filters.settlement ?? null}
        onChange={value => update({ settlement: value ?? undefined })}
        options={[{ value: '', label: 'كل التسويات' }, { value: 'settled', label: 'مسددة' }, { value: 'credit', label: 'آجل' }, { value: 'mixed', label: 'مختلطة' }]}
        placeholder="كل التسويات" searchPlaceholder="ابحث عن تسوية" />
      {canViewPayments && <>
        <Combobox id="sales-detail-method" className="w-48" label="طريقة الدفع" value={filters.paymentMethod ?? null}
          onChange={value => update({ paymentMethod: value ?? undefined })}
          options={[{ value: '', label: 'كل الطرق' }, ...PAYMENT_METHOD_OPTIONS]}
          placeholder="كل الطرق" searchPlaceholder="ابحث عن طريقة" />
        <Combobox id="sales-detail-account" className="w-48" label="الحساب" value={filters.accountId ?? null}
          onChange={value => update({ accountId: value ?? undefined })}
          options={[{ value: '', label: 'كل الحسابات' }, ...(accounts.data ?? []).map(account => ({ value: account.accountId, label: account.name }))]}
          placeholder="كل الحسابات" searchPlaceholder="ابحث عن حساب" />
      </>}
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="تفاصيل المبيعات"
      period={`${request.from} — ${request.to}`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="الإجمالي شامل الخدمات الإضافية. مرتجعات على الفاتورة حتى الآن بأساس مختلف عن مرتجعات الفترة."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>{r9Number(totals!.invoiceCount)} فاتورة · إجمالي شامل الخدمات {r9Money(totals!.grossInvoiceValueText)} · خصم {r9Money(totals!.discountTotalText)} · صافي مبيعات بأساس مرتجعات الفترة {r9Money(totals!.netSalesPeriodBasisText)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل تفاصيل المبيعات" message="راجع الفترة والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : totals ? <>
        <R9Kpis items={[
          { label: 'إجمالي فواتير البيع المرحلة قبل المرتجعات (شامل الخدمات)', value: r9Money(totals.grossInvoiceValueText), hint: `${r9Number(totals.invoiceCount)} فاتورة · كامل النتائج المطابقة` },
          { label: 'مبيعات الأصناف بعد الخصم قبل المرتجعات', value: r9Money(totals.productNetValueText), hint: `قبل الخصم ${totals.grossProductValueText} · خصم ${totals.discountTotalText}` },
          { label: 'إيراد الخدمات الإضافية', value: r9Money(totals.serviceIncomeText), hint: 'منفصل عن مبيعات الأصناف' },
          { label: 'صافي المبيعات شامل الخدمات بعد مرتجعات الفترة', value: r9Money(totals.netSalesPeriodBasisText), hint: totals.netSalesUnavailableReasonAr ?? `مرتجعات تجارية في الفترة ${totals.periodCommercialReturnsText ?? '—'}` },
          { label: 'المسدد الآن من الفواتير', value: r9Money(totals.settledNowAmountText), hint: `${r9Number(totals.settledInvoiceCount)} مسددة · ${r9Number(totals.mixedInvoiceCount)} مختلطة` },
          { label: 'الآجل على العملاء من الفواتير', value: r9Money(totals.creditAmountText), hint: `${r9Number(totals.creditInvoiceCount)} آجل · ${r9Number(totals.unknownSettlementCount)} تسوية غير مسجلة` },
          { label: 'مرتجعات على فواتير الفترة حتى الآن', value: r9Money(totals.returnsAgainstFilteredInvoicesText), hint: 'أساس الفاتورة الأصلية، مش أساس تاريخ المرتجع' },
          { label: 'خصم سطور / خصم فاتورة', value: <span>{r9Money(totals.lineDiscountText)} / {r9Money(totals.invoiceDiscountText)}</span>, hint: `إجمالي الخصم ${totals.discountTotalText}` },
        ]} />
        <section className="grid gap-2 lg:grid-cols-2">
          <Card><CardContent className="space-y-2 p-4"><h2 className="text-sm font-bold">المبيعات حسب ساعة اليوم (بتوقيت الصيدلية)</h2>
            {data!.byHour.length ? <div className="flex flex-wrap gap-1.5">{data!.byHour.map(bucket =>
              <span key={bucket.key} className="rounded-md bg-muted/60 px-2 py-1 text-xs tabular-nums">{bucket.labelAr} · {r9Number(bucket.invoiceCount)} فاتورة · {bucket.invoiceTotalText} ج.م</span>)}</div>
              : <p className="text-xs text-muted-foreground">مفيش فواتير مطابقة.</p>}</CardContent></Card>
          <Card><CardContent className="space-y-2 p-4"><h2 className="text-sm font-bold">المبيعات حسب يوم الأسبوع</h2>
            {data!.byDayOfWeek.length ? <div className="flex flex-wrap gap-1.5">{data!.byDayOfWeek.map(bucket =>
              <span key={bucket.key} className="rounded-md bg-muted/60 px-2 py-1 text-xs tabular-nums">{bucket.labelAr} · {r9Number(bucket.invoiceCount)} فاتورة · {bucket.invoiceTotalText} ج.م</span>)}</div>
              : <p className="text-xs text-muted-foreground">مفيش فواتير مطابقة.</p>}</CardContent></Card>
        </section>
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">فواتير البيع المرحلة</h2>
              <p className="mt-1 text-xs text-muted-foreground">الإجماليات فوق لكامل النتائج المطابقة، مش الصفحة الحالية.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data!.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data!.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'postedAtUtc', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.id} emptyTitle="مفيش فواتير بيع مطابقة" />
            : <EmptyState title="مفيش فواتير بيع مطابقة" description="غيّر الفترة أو الفلاتر. الفواتير المعلقة في تقرير الفواتير المعلقة ولا تدخل هنا." />}
          <Pagination pageIndex={(data!.page ?? 1) - 1} pageSize={data!.pageSize} totalCount={data!.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل تفاصيل المبيعات…" description="بنجهز الفواتير المرحلة وإجمالياتها." />}
  </ReportWorkspace>
}
