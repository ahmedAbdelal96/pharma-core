import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { usePaymentMix, useReportAccounts } from '../hooks/use-reports'
import type { PaymentMixRow } from '../types/sales-r9.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { PAYMENT_METHOD_OPTIONS, R9Kpis, R9PartyFilters, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'

const shiftDate = (date: string, delta: number) => { const value = new Date(`${date}T00:00:00Z`); value.setUTCDate(value.getUTCDate() + delta); return value.toISOString().slice(0, 10) }

export function PaymentMixPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'gross' })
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
  const report = usePaymentMix(request, Boolean(request.from && request.to))
  const accounts = useReportAccounts(Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canViewCustomers = permissions.includes('customers.view')
  const canViewEmployees = permissions.includes('employees.list.view') || permissions.includes('reports.employee.view')
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<PaymentMixRow>(request, {
    csv: reportsApi.exportPaymentMix, excel: reportsApi.exportPaymentMixExcel, pdf: reportsApi.exportPaymentMixPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.paymentMix({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const totals = data?.totals
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<PaymentMixRow>[] = [
    { id: 'method', header: 'طريقة الدفع', sortable: true, width: '170px', cell: ({ row }) => <span className="font-semibold">{row.methodLabelAr}</span> },
    { id: 'account', header: 'الحساب', width: '170px', cell: ({ row }) => row.accountName ?? 'بدون حساب محدد' },
    { id: 'allocations', header: 'عمليات الدفع', align: 'end', width: '110px', cell: ({ row }) => r9Number(row.allocationCount) },
    { id: 'invoices', header: 'الفواتير', sortable: true, align: 'end', width: '95px', cell: ({ row }) => r9Number(row.invoiceCount) },
    { id: 'gross', header: 'إجمالي توزيعات الدفع', sortable: true, align: 'end', width: '155px', cell: ({ row }) => r9Money(row.grossAllocationText) },
    { id: 'customerFee', header: 'رسوم دفعها العميل', align: 'end', width: '140px', cell: ({ row }) => r9Money(row.customerFeeText) },
    { id: 'pharmacyFee', header: 'رسوم على الصيدلية', sortable: true, align: 'end', width: '140px', cell: ({ row }) => r9Money(row.pharmacyFeeText) },
    { id: 'netSettled', header: 'صافي التسوية بعد الرسوم', sortable: true, align: 'end', width: '165px', cell: ({ row }) => r9Money(row.netSettledText) },
    { id: 'refunds', header: 'مردودات بنفس الطريقة في الفترة', align: 'end', width: '190px', cell: ({ row }) => r9Money(row.refundsByMethodText) },
    { id: 'netAfterRefunds', header: 'الصافي بعد مردودات الفترة', align: 'end', width: '170px', cell: ({ row }) => r9Money(row.netAfterRefundsText) },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="sales.payment-mix" title="طرق الدفع ورسومها"
    purpose="توزيعات دفع الفواتير المرحلة حسب الطريقة والحساب بالرسوم المحفوظة وقت البيع. الفاتورة المقسمة على أكثر من طريقة تظهر في كل طريقة بقيمتها الجزئية وتتحسب مرة واحدة في إجمالي الفواتير. مردودات الفترة بأساس تاريخ المرتجع."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R9PartyFilters idPrefix="payment-mix" filters={filters} update={update} canViewCustomers={canViewCustomers} canViewEmployees={canViewEmployees} />
      <Combobox id="payment-mix-method" className="w-48" label="طريقة الدفع" value={filters.method ?? null}
        onChange={value => update({ method: value ?? undefined })}
        options={[{ value: '', label: 'كل الطرق' }, ...PAYMENT_METHOD_OPTIONS]}
        placeholder="كل الطرق" searchPlaceholder="ابحث عن طريقة" />
      <Combobox id="payment-mix-account" className="w-48" label="الحساب" value={filters.accountId ?? null}
        onChange={value => update({ accountId: value ?? undefined })}
        options={[{ value: '', label: 'كل الحسابات' }, ...(accounts.data ?? []).map(account => ({ value: account.accountId, label: account.name }))]}
        placeholder="كل الحسابات" searchPlaceholder="ابحث عن حساب" />
      <Link to="/reports/payment-fees" className="pb-2 text-xs font-semibold text-primary hover:underline">رسوم كل عملية دفع بالتفصيل</Link>
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="طرق الدفع ورسومها"
      period={`${request.from} — ${request.to}`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="صافي التسوية = توزيع الدفع + رسوم العميل − رسوم الصيدلية. مردودات الفترة بأساس تاريخ المرتجع وليست من نفس فواتير الفترة بالضرورة."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>توزيعات {r9Money(totals!.grossAllocationText)} · صافي تسوية {r9Money(totals!.netSettledText)} · مردودات الفترة {r9Money(totals!.refundsByMethodText)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل طرق الدفع" message="راجع الفترة والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : totals ? <>
        <R9Kpis items={[
          { label: 'إجمالي توزيعات الدفع', value: r9Money(totals.grossAllocationText), hint: `${r9Number(totals.allocationCount)} عملية دفع على ${r9Number(totals.invoiceCount)} فاتورة` },
          { label: 'إجمالي فواتير الفترة المطابقة (مرة واحدة)', value: r9Money(totals.filteredInvoiceTotalText),
            hint: totals.allocationMinusInvoiceTotalText === '0' ? 'توزيعات الدفع مطابقة لإجمالي الفواتير' : `فرق التوزيعات عن الفواتير ${totals.allocationMinusInvoiceTotalText} ج.م` },
          { label: 'رسوم دفعها العميل', value: r9Money(totals.customerFeeText), hint: 'باللقطة المحفوظة وقت البيع' },
          { label: 'رسوم على الصيدلية', value: r9Money(totals.pharmacyFeeText), hint: 'مصروف رسوم الدفع' },
          { label: 'صافي التسوية بعد الرسوم', value: r9Money(totals.netSettledText), hint: 'توزيع + رسوم عميل − رسوم صيدلية' },
          { label: 'مردودات مرتجعات الفترة', value: r9Money(totals.refundsByMethodText), hint: 'بتاريخ المرتجع وطريقة رده' },
          { label: 'الصافي بعد مردودات الفترة', value: r9Money(totals.netAfterRefundsText), hint: 'أساس مختلط: دفع فواتير الفترة ناقص مردودات مرتجعات الفترة' },
        ]} />
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">طرق الدفع والحسابات</h2>
              <p className="mt-1 text-xs text-muted-foreground">الإجماليات فوق لكامل النتائج المطابقة، مش الصفحة الحالية.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data!.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data!.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'gross', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => `${row.method}-${row.accountId ?? 'none'}`} emptyTitle="مفيش توزيعات دفع مطابقة" />
            : <EmptyState title="مفيش توزيعات دفع مطابقة" description="غيّر الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data!.page ?? 1) - 1} pageSize={data!.pageSize} totalCount={data!.totalGroupCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل طرق الدفع…" description="بنجهز توزيعات الدفع ورسومها." />}
  </ReportWorkspace>
}
