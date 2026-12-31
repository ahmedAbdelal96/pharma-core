import { useState } from 'react'
import { Link } from 'react-router-dom'
import { ArrowUpRight } from 'lucide-react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useCustomerStatement } from '../hooks/use-reports'
import type { CustomerStatementRow } from '../types/customers-r10.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, R9PartyFilters, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'

const shiftDate = (date: string, delta: number) => { const value = new Date(`${date}T00:00:00Z`); value.setUTCDate(value.getUTCDate() + delta); return value.toISOString().slice(0, 10) }

export function CustomerStatementPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'occurred' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const businessDate = pharmacyTime.data?.businessDate ?? ''
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const request: ReportFilters = {
    ...filters,
    from: filters.from ?? (businessDate ? shiftDate(businessDate, -89) : undefined),
    to: filters.to ?? (businessDate || undefined),
    search: deferredSearch || undefined,
  }
  const report = useCustomerStatement(request, Boolean(request.from && request.to && filters.customerId))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canBalance = permissions.includes('customers.financial.view')
  const canCollections = permissions.includes('reports.financial.view') && permissions.includes('cash.summary.view')
  const canEmployee = permissions.includes('employees.list.view') || permissions.includes('reports.employee.view')
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<CustomerStatementRow>(request, {
    csv: reportsApi.exportCustomerStatement, excel: reportsApi.exportCustomerStatementExcel, pdf: reportsApi.exportCustomerStatementPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.customerStatement({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<CustomerStatementRow>[] = [
    { id: 'occurred', header: 'وقت الحركة', sortable: true, width: '150px', cell: ({ row }) =>
      <span>{r9DateTime(row.occurredAtUtc, tz)}{row.isUndated
        ? <span className="block text-[11px] text-muted-foreground">بدون تاريخ عمل مثبت</span> : null}</span> },
    { id: 'kind', header: 'نوع الحركة', width: '170px', cell: ({ row }) => row.labelAr },
    { id: 'document', header: 'المستند', width: '130px', cell: ({ row }) =>
      row.documentNumber == null ? '—'
        : row.kind === 'sale' && row.documentId
          ? <Link to={`/sales/invoices/${row.documentId}`} className="inline-flex items-center gap-1 font-semibold text-primary hover:underline">فاتورة <BidiText>{row.documentNumber}</BidiText><ArrowUpRight className="size-3.5" /></Link>
          : <span>مرتجع <BidiText>{row.documentNumber}</BidiText></span> },
    { id: 'documentTotal', header: 'قيمة المستند', sortable: true, align: 'end', width: '120px', cell: ({ row }) => r9Money(row.documentTotalText) },
    ...(canBalance ? [
      { id: 'effect', header: 'أثرها على الرصيد', sortable: true, align: 'end' as const, width: '130px', cell: ({ row }: { row: CustomerStatementRow }) => r9Money(row.effectText) },
      { id: 'runningBalance', header: 'الرصيد الجاري', sortable: true, align: 'end' as const, width: '150px', cell: ({ row }: { row: CustomerStatementRow }) =>
        <span>{r9Money(row.runningBalanceText)}<span className="block text-[11px] text-muted-foreground">{row.runningDirectionLabelAr}</span></span> },
    ] : []),
    { id: 'method', header: 'الطريقة', width: '140px', cell: ({ row }) => row.methodLabelAr ?? '—' },
    ...(canCollections ? [{ id: 'account', header: 'الحساب', width: '140px', cell: ({ row }: { row: CustomerStatementRow }) => row.accountName ?? '—' }] : []),
    ...(canEmployee ? [{ id: 'employee', header: 'الموظف', width: '130px', cell: ({ row }: { row: CustomerStatementRow }) => row.employeeName ?? 'بدون تسجيل موظف' }] : []),
    { id: 'detail', header: 'التفاصيل', width: '260px', cell: ({ row }) => row.detailAr ?? '—' },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="customers.statement" title="كشف حساب عميل"
    purpose="رصيد أول الفترة، ثم كل حركة مرحلة بأثرها على الرصيد والرصيد الجاري، ورصيد آخر الفترة. الرصيد الجاري محسوب بالترتيب الزمني تصاعديًا دائمًا حتى لو العرض بالأحدث."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport && filters.customerId ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R9PartyFilters idPrefix="statement" filters={filters} update={update} canViewCustomers canViewEmployees={false} showStore={false} />
      <Combobox id="statement-kind" className="w-52" label="نوع الحركة" value={filters.kind ?? null}
        onChange={value => update({ kind: value ?? undefined })}
        options={[{ value: '', label: 'كل الحركات' }, { value: 'sale', label: 'فاتورة بيع' }, { value: 'collection', label: 'تحصيل' }, { value: 'deposit', label: 'توريد / مقدم' }, { value: 'collectionWithCredit', label: 'تحصيل وزيادة أصبحت له' }, { value: 'returnCredit', label: 'مرتجع رد لحسابه' }, { value: 'return', label: 'مرتجع' }, { value: 'adjustment', label: 'تسوية' }, { value: 'opening', label: 'رصيد افتتاحي' }, { value: 'creditEntry', label: 'رصيد دائن له' }, { value: 'creditConsumption', label: 'دفع من رصيده' }, { value: 'reversal', label: 'عكس تحصيل' }]}
        placeholder="كل الحركات" searchPlaceholder="ابحث عن نوع" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title={`كشف حساب ${data.customerNameAr} (${data.customerCode})`}
      period={`${request.from} — ${request.to}`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="الرصيد الجاري محسوب زمنيًا تصاعديًا. الموجب عليه والسالب له عند الصيدلية."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>أول الفترة {r9Money(data.openingBalanceText)} · أثر حركات الفترة {r9Money(data.periodEffectText)} · آخر الفترة {r9Money(data.closingBalanceText)} ({data.closingDirectionLabelAr ?? 'محجوب بالصلاحية'})</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {!filters.customerId
      ? <EmptyState title="اختار عميل" description="اختار العميل من الفلتر فوق عشان يظهر كشف حسابه برصيد أول وآخر الفترة." />
      : report.isError ? <ErrorState title="تعذر تحميل كشف الحساب" message="راجع العميل والفترة والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R9Kpis items={[
          { label: `رصيد أول الفترة — ${data.customerNameAr}`, value: r9Money(data.openingBalanceText), hint: `كود ${data.customerCode}${data.isActive ? '' : ' · غير نشط'}${data.mobile ?? data.phone ? ` · ${data.mobile ?? data.phone}` : ''}` },
          { label: 'زاد عليه في الفترة', value: r9Money(data.periodDebitText), hint: 'آجل وتسويات ودفع من رصيده وعكس تحصيل' },
          { label: 'نقص من عليه / زاد له في الفترة', value: r9Money(data.periodCreditText), hint: 'تحصيل وتوريد ومرتجع رد لحسابه' },
          { label: 'رصيد آخر الفترة', value: r9Money(data.closingBalanceText), hint: `${data.closingDirectionLabelAr ?? 'محجوب بالصلاحية'} · ${r9Number(data.periodEventCount)} حركة في الفترة · الحد: ${data.creditLimitText ?? 'بدون حد (مفتوح)'} ${data.limitStateLabelAr ?? ''}` },
        ]} />
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">حركات الفترة</h2>
              <p className="mt-1 text-xs text-muted-foreground">العرض بالأحدث افتراضيًا، والرصيد الجاري لكل حركة محسوب بترتيب حدوثها الحقيقي.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'occurred', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.id} emptyTitle="مفيش حركات مطابقة" />
            : <EmptyState title="مفيش حركات في الفترة" description="رصيد أول الفترة هو نفسه رصيد آخرها. غيّر الفترة أو نوع الحركة." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل كشف الحساب…" description="بنجهز الحركات والرصيد الجاري." />}
  </ReportWorkspace>
}
