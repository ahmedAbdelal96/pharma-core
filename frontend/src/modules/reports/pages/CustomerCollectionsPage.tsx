import { useState } from 'react'
import { Link } from 'react-router-dom'
import { ArrowUpRight } from 'lucide-react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useCustomerCollections, useReportAccounts } from '../hooks/use-reports'
import type { CustomerCollectionRow } from '../types/customers-r10.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { PAYMENT_METHOD_OPTIONS, R9Kpis, R9PartyFilters, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'

const shiftDate = (date: string, delta: number) => { const value = new Date(`${date}T00:00:00Z`); value.setUTCDate(value.getUTCDate() + delta); return value.toISOString().slice(0, 10) }

export function CustomerCollectionsPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'occurred' })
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
  const report = useCustomerCollections(request, Boolean(request.from && request.to))
  const accounts = useReportAccounts(Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canCollections = permissions.includes('reports.financial.view') && permissions.includes('cash.summary.view')
  const canEmployee = permissions.includes('employees.list.view') || permissions.includes('reports.employee.view')
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<CustomerCollectionRow>(request, {
    csv: reportsApi.exportCustomerCollections, excel: reportsApi.exportCustomerCollectionsExcel, pdf: reportsApi.exportCustomerCollectionsPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.customerCollections({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId
  const totals = data?.totals

  const columns: ColumnDef<CustomerCollectionRow>[] = [
    { id: 'occurred', header: 'وقت الحركة', sortable: true, width: '150px', cell: ({ row }) =>
      <span>{r9DateTime(row.occurredAtUtc, tz)}{row.isUndated
        ? <span className="block text-[11px] text-muted-foreground">بدون تاريخ عمل مثبت</span>
        : <span className="block text-[11px] text-muted-foreground">يوم العمل {row.businessDate}</span>}</span> },
    { id: 'kind', header: 'النوع', width: '170px', cell: ({ row }) => row.labelAr },
    { id: 'customer', header: 'العميل', sortable: true, width: '180px', cell: ({ row }) => <span>
      <Link to={`/reports/customer-statement?customerId=${row.customerId}`} className="inline-flex items-center gap-1 font-semibold text-primary hover:underline">{row.customerNameAr}<ArrowUpRight className="size-3.5" /></Link>
      <span className="block text-[11px] text-muted-foreground"><BidiText>{row.customerCode}</BidiText></span></span> },
    ...(canCollections ? [
      { id: 'amount', header: 'القيمة بإشارة', sortable: true, align: 'end' as const, width: '120px', cell: ({ row }: { row: CustomerCollectionRow }) => r9Money(row.amountText) },
      { id: 'allocated', header: 'الموزع على آجل', align: 'end' as const, width: '125px', cell: ({ row }: { row: CustomerCollectionRow }) => r9Money(row.allocatedAmountText) },
      { id: 'creditCreated', header: 'زيادة أصبحت له', align: 'end' as const, width: '125px', cell: ({ row }: { row: CustomerCollectionRow }) => r9Money(row.creditCreatedAmountText) },
    ] : []),
    { id: 'method', header: 'الطريقة', width: '140px', cell: ({ row }) => row.methodLabelAr },
    ...(canCollections ? [{ id: 'account', header: 'الحساب', width: '150px', cell: ({ row }: { row: CustomerCollectionRow }) => row.accountName }] : []),
    ...(canEmployee ? [{ id: 'employee', header: 'الموظف', width: '130px', cell: ({ row }: { row: CustomerCollectionRow }) => row.employeeName ?? 'بدون تسجيل موظف' }] : []),
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  const groupCard = (title: string, groups: { key: string; labelAr: string; count: number; netAmountText?: string | null }[]) =>
    <Card><CardContent className="space-y-2 p-4"><h2 className="text-sm font-bold">{title}</h2>
      {groups.length ? <div className="flex flex-wrap gap-1.5">{groups.map(group =>
        <span key={group.key} className="rounded-md bg-muted/60 px-2 py-1 text-xs tabular-nums">{group.labelAr} · {r9Number(group.count)} · صافي {group.netAmountText ?? 'محجوب'} ج.م</span>)}</div>
        : <p className="text-xs text-muted-foreground">مفيش حركات مطابقة.</p>}</CardContent></Card>

  return <ReportWorkspace reportId="customers.collections" title="تحصيلات وتوريدات العملاء"
    purpose="تحصيلات وتوريدات الفترة بيوم العمل، صافية بعد العكس، وبنفس رقم تحصيلات لوحة المالك لنفس الفترة. اللي بدون تاريخ عمل مثبت ظاهر لوحده ومش بيتحسب في الفترة."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R9PartyFilters idPrefix="collections" filters={filters} update={update} canViewCustomers canViewEmployees={canEmployee} showStore={false} />
      <Combobox id="collections-kind" className="w-52" label="النوع" value={filters.kind ?? null}
        onChange={value => update({ kind: value ?? undefined })}
        options={[{ value: '', label: 'كل الأنواع' }, { value: 'collection', label: 'تحصيل' }, { value: 'deposit', label: 'توريد / مقدم' }, { value: 'collectionWithCredit', label: 'تحصيل وزيادة أصبحت له' }, { value: 'reversal', label: 'عكس تحصيل' }]}
        placeholder="كل الأنواع" searchPlaceholder="ابحث عن نوع" />
      {canCollections && <>
        <Combobox id="collections-method" className="w-48" label="الطريقة" value={filters.method ?? null}
          onChange={value => update({ method: value ?? undefined })}
          options={[{ value: '', label: 'كل الطرق' }, ...PAYMENT_METHOD_OPTIONS.filter(option => option.value !== 'Credit' && option.value !== 'CustomerCredit')]}
          placeholder="كل الطرق" searchPlaceholder="ابحث عن طريقة" />
        <Combobox id="collections-account" className="w-48" label="الحساب" value={filters.accountId ?? null}
          onChange={value => update({ accountId: value ?? undefined })}
          options={[{ value: '', label: 'كل الحسابات' }, ...(accounts.data ?? []).map(account => ({ value: account.accountId, label: account.name }))]}
          placeholder="كل الحسابات" searchPlaceholder="ابحث عن حساب" />
      </>}
      <label className="flex items-center gap-2 pb-2 text-xs font-medium">
        <input type="checkbox" checked={Boolean(filters.includeUndated)}
          onChange={event => update({ includeUndated: event.target.checked || undefined })} />
        اعرض بدون تاريخ عمل كمان
      </label>
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="تحصيلات وتوريدات العملاء"
      period={`${request.from} — ${request.to}`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="الصافي بعد العكس بيوم العمل. بدون تاريخ عمل مثبت منفصل عن إجمالي الفترة."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>صافي التحصيلات {r9Money(totals!.netCollectionsText)} · توريدات {r9Money(totals!.depositsText)} · بدون تاريخ عمل {r9Number(totals!.undatedCount)} بقيمة {r9Money(totals!.undatedAmountText)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل التحصيلات" message="راجع الفترة والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : totals ? <>
        <R9Kpis items={[
          { label: 'صافي تحصيلات الفترة بعد العكس', value: r9Money(totals.netCollectionsText), hint: `${r9Number(totals.collectionCount)} تحصيل وتوريد · نفس رقم اللوحة لنفس الفترة` },
          { label: 'إجمالي قبل العكس', value: r9Money(totals.grossCollectionsText), hint: `عكس ${totals.reversalsText ?? 'محجوب'} في ${r9Number(totals.reversalCount)} حركة` },
          { label: 'توريدات / مقدمات الفترة', value: r9Money(totals.depositsText), hint: `${r9Number(totals.depositCount)} توريد أصبح رصيدًا دائنًا` },
          { label: 'زيادة تحصيل أصبحت له', value: r9Money(totals.creditCreatedText), hint: 'شاملة التوريدات والزيادة فوق الآجل' },
          { label: 'بدون تاريخ عمل مثبت', value: r9Money(totals.undatedAmountText), hint: `${r9Number(totals.undatedCount)} حركة مش محسوبة في الفترة` },
        ]} />
        <section className="grid gap-2 lg:grid-cols-3">
          {groupCard('حسب الطريقة (صافي الفترة)', data!.byMethod)}
          {groupCard('حسب الحساب (صافي الفترة)', data!.byAccount)}
          {canEmployee ? groupCard('حسب الموظف (صافي الفترة)', data!.byEmployee) : null}
        </section>
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">حركات التحصيل والتوريد</h2>
              <p className="mt-1 text-xs text-muted-foreground">الإجماليات فوق لكامل النتائج المطابقة بيوم العمل، مش الصفحة الحالية.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data!.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data!.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'occurred', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.movementId} emptyTitle="مفيش تحصيلات مطابقة" />
            : <EmptyState title="مفيش تحصيلات مطابقة" description="غيّر الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data!.page ?? 1) - 1} pageSize={data!.pageSize} totalCount={data!.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل التحصيلات…" description="بنجهز التحصيلات والتوريدات." />}
  </ReportWorkspace>
}
