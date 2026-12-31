import { useState } from 'react'
import { Link } from 'react-router-dom'
import { ArrowUpRight } from 'lucide-react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useCustomerAging } from '../hooks/use-reports'
import type { CustomerAgingRow } from '../types/customers-r10.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'

export function CustomerAgingPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'oldestAge' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const businessDate = pharmacyTime.data?.businessDate ?? ''
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const request: ReportFilters = {
    ...filters,
    asOf: filters.asOf ?? (businessDate || undefined),
    search: deferredSearch || undefined,
  }
  const report = useCustomerAging(request, Boolean(request.asOf))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canBalance = permissions.includes('customers.financial.view')
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<CustomerAgingRow>(request, {
    csv: reportsApi.exportCustomerAging, excel: reportsApi.exportCustomerAgingExcel, pdf: reportsApi.exportCustomerAgingPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.customerAging({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId
  const bucketLabels = data?.buckets.map(bucket => bucket.labelAr) ?? []

  const columns: ColumnDef<CustomerAgingRow>[] = [
    { id: 'customer', header: 'العميل', sortable: true, width: '190px', cell: ({ row }) => <span>
      <Link to={`/reports/customer-statement?customerId=${row.id}`} className="inline-flex items-center gap-1 font-semibold text-primary hover:underline">{row.nameAr}<ArrowUpRight className="size-3.5" /></Link>
      <span className="block text-[11px] text-muted-foreground"><BidiText>{row.code}</BidiText>{row.isActive ? '' : ' · غير نشط'}</span></span> },
    ...(canBalance ? [
      { id: 'direction', header: 'اتجاه الرصيد', width: '120px', cell: ({ row }: { row: CustomerAgingRow }) => row.directionLabelAr ?? 'محجوب بالصلاحية' },
      { id: 'dueFrom', header: 'عليه', sortable: true, align: 'end' as const, width: '110px', cell: ({ row }: { row: CustomerAgingRow }) => r9Money(row.dueFromText) },
      { id: 'dueTo', header: 'له عند الصيدلية', sortable: true, align: 'end' as const, width: '125px', cell: ({ row }: { row: CustomerAgingRow }) => r9Money(row.dueToText) },
      { id: 'oldestAge', header: 'عمر أقدم رصيد', sortable: true, align: 'end' as const, width: '125px', cell: ({ row }: { row: CustomerAgingRow }) =>
        row.oldestBalanceAgeDays == null ? '—' : `${r9Number(row.oldestBalanceAgeDays)} يوم` },
      { id: 'buckets', header: 'توزيع العمر (عليه / له)', width: '330px', cell: ({ row }: { row: CustomerAgingRow }) =>
        <span className="text-xs tabular-nums">{bucketLabels.map((label, index) =>
          `${label}: ${row.dueFromBucketsText[index] ?? '—'} / ${row.dueToBucketsText[index] ?? '—'}`).join(' · ')}</span> },
    ] : []),
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="customers.aging" title="أعمار أرصدة العملاء"
    purpose="عليه وله منفصلين حسب عمر ترحيل الرصيد الصافي لكل عميل، وإجمالياتهم تطابق عليه وله في لوحة المالك لنفس التاريخ. العمر من يوم الترحيل، مش تاريخ استحقاق — مفيش تواريخ استحقاق مسجلة."
    filters={{ ...filters, asOf: request.asOf }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch}
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <label className="grid gap-1 text-xs font-medium">كما في تاريخ
        <input type="date" className="h-9 rounded-md border bg-background px-2 text-sm" value={request.asOf ?? ''}
          onChange={event => update({ asOf: event.target.value || undefined })} /></label>
      <Combobox id="aging-status" className="w-40" label="حالة العميل" value={filters.status ?? null}
        onChange={value => update({ status: value ?? undefined })}
        options={[{ value: '', label: 'كل العملاء' }, { value: 'active', label: 'نشط' }, { value: 'inactive', label: 'غير نشط' }]}
        placeholder="كل العملاء" searchPlaceholder="ابحث عن حالة" />
      {canBalance && <Combobox id="aging-direction" className="w-44" label="اتجاه الرصيد" value={filters.direction ?? null}
        onChange={value => update({ direction: value ?? undefined })}
        options={[{ value: '', label: 'عليه وله' }, { value: 'dueFrom', label: 'عليه بس' }, { value: 'dueTo', label: 'له بس' }]}
        placeholder="عليه وله" searchPlaceholder="ابحث عن اتجاه" />}
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="أعمار أرصدة العملاء"
      period={`كما في ${data.asOf}`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="العمر من تاريخ ترحيل الرصيد الصافي، مش تاريخ استحقاق."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>عليه {r9Money(data.dueFromTotalText)} · له {r9Money(data.dueToTotalText)} · الصافي {r9Money(data.netTotalText)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل أعمار الأرصدة" message="راجع التاريخ والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R9Kpis items={[
          { label: 'عليه كما في التاريخ', value: r9Money(data.dueFromTotalText), hint: data.dueFromCustomerCount == null ? 'محجوب بالصلاحية' : `${r9Number(data.dueFromCustomerCount)} عميل` },
          { label: 'له عند الصيدلية', value: r9Money(data.dueToTotalText), hint: data.dueToCustomerCount == null ? 'محجوب بالصلاحية' : `${r9Number(data.dueToCustomerCount)} عميل` },
          { label: 'الصافي (عليه − له)', value: r9Money(data.netTotalText), hint: 'يطابق لوحة المالك لنفس التاريخ بدون فلاتر' },
          { label: 'عملاء لهم رصيد', value: r9Number(data.totalCount), hint: 'كامل النتائج المطابقة، مش الصفحة' },
        ]} />
        <Card><CardContent className="space-y-2 p-4">
          <h2 className="text-sm font-bold">الأعمار — عليه وله منفصلين</h2>
          <div className="flex flex-wrap gap-1.5">{data.buckets.map(bucket =>
            <span key={bucket.key} className="rounded-md bg-muted/60 px-2 py-1 text-xs tabular-nums">
              {bucket.labelAr} · عليه {bucket.dueFromAmountText ?? 'محجوب'} ({bucket.dueFromCustomerCount ?? '—'} عميل) · له {bucket.dueToAmountText ?? 'محجوب'} ({bucket.dueToCustomerCount ?? '—'} عميل)
            </span>)}</div>
        </CardContent></Card>
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">العملاء بأقدم رصيد أولًا</h2>
              <p className="mt-1 text-xs text-muted-foreground">الترتيب الافتراضي أقدم رصيد أولًا عشان المتابعة، وتقدر تغيّره من أي عمود.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'oldestAge', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.id} emptyTitle="مفيش أرصدة مطابقة" />
            : <EmptyState title="مفيش أرصدة مطابقة" description="كل العملاء خالصين في التاريخ ده أو الفلاتر ضيقة." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل أعمار الأرصدة…" description="بنجهز عليه وله حسب العمر." />}
  </ReportWorkspace>
}
