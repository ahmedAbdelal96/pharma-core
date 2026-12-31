import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useAccountStatement } from '../hooks/use-reports'
import type { AccountStatementRow } from '../types/finance-r14.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { r11ShiftDate } from '../components/SuppliersR11Shared'
import { R12Chips, R12Section } from '../components/ProductsR12Shared'
import { MOVEMENT_TYPE_OPTIONS, R14AccountFilter, R14AccountTypeFilter, R14EmployeeUserFilter, R14StoreFilter, r14Masked, r14Money } from '../components/FinanceR14Shared'

export function AccountStatementPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'occurred' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const businessDate = pharmacyTime.data?.businessDate ?? ''
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const request: ReportFilters = {
    ...filters,
    from: filters.from ?? (businessDate ? r11ShiftDate(businessDate, -29) : undefined),
    to: filters.to ?? (businessDate || undefined),
    search: deferredSearch || undefined,
  }
  const report = useAccountStatement(request, Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const canEmployee = permissions.includes('employees.list.view') || permissions.includes('reports.employee.view')
  const output = useR9Output<AccountStatementRow>(request, {
    csv: reportsApi.exportAccountStatement, excel: reportsApi.exportAccountStatementExcel, pdf: reportsApi.exportAccountStatementPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.accountStatement({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<AccountStatementRow>[] = [
    { id: 'businessDate', header: 'تاريخ العمل', sortable: true, width: '150px', cell: ({ row }) =>
      <span>{row.businessDate ?? 'بدون تاريخ عمل'}
        <span className="block text-[11px] text-muted-foreground">{r9DateTime(row.createdAtUtc, tz)}</span></span> },
    { id: 'account', header: 'الحساب', sortable: true, width: '180px', cell: ({ row }) =>
      <span>{row.accountName}<span className="block text-[11px] text-muted-foreground">{row.accountTypeLabelAr} · {row.currency}</span></span> },
    { id: 'movementType', header: 'نوع الحركة', sortable: true, width: '190px', cell: ({ row }) =>
      <span>{row.movementTypeLabelAr}
        {row.isReversal ? <span className="ms-1 rounded bg-muted px-1 text-[11px] font-semibold">عكس</span> : null}
        <span className="block text-[11px] text-muted-foreground">{row.bucketLabelAr}</span></span> },
    { id: 'amount', header: 'المبلغ (موجب داخل / سالب خارج)', sortable: true, align: 'end', width: '170px', cell: ({ row }) => r14Money(row.amountText, row.currency) },
    { id: 'runningBalance', header: 'رصيد الحساب بعد الحركة', align: 'end', width: '170px', cell: ({ row }) => r14Money(row.runningBalanceText, row.currency) },
    { id: 'source', header: 'المستند المصدر', width: '200px', cell: ({ row }) =>
      row.sourcePath
        ? <Link to={row.sourcePath} className="font-medium text-primary hover:underline">{row.sourceLabelAr ?? row.sourceDocumentId}</Link>
        : <span>{row.sourceLabelAr ?? row.sourceModule}<span className="block break-all text-[11px] text-muted-foreground"><BidiText>{row.sourceDocumentId}</BidiText></span></span> },
    { id: 'reason', header: 'السبب / المرجع', width: '180px', cell: ({ row }) => row.reason ?? row.operatorReference ?? '—' },
    ...(data?.includeEmployee ? [
      { id: 'actor', header: 'الموظف', width: '140px', cell: ({ row }: { row: AccountStatementRow }) => row.actorName ?? 'غير مسجل' },
    ] : []),
    { id: 'reconciliation', header: 'المطابقة الخارجية', width: '180px', cell: ({ row }) =>
      <span className={row.externalReconciliationStatus === 'Exception' ? 'font-semibold text-destructive' : undefined}>{row.externalReconciliationLabelAr}</span> },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="financial.account-statement" title="كشف حسابات النقدية"
    purpose="حركات كل الحسابات بتاريخ عمل الصيدلية، والرصيد الجاري محسوب زمنيًا لكل حساب لوحده مهما كان ترتيب العرض أو الفلاتر. إجماليات الترويسة من نفس الحركات المفلترة بالظبط، والحركات بدون تاريخ عمل في إجمالي لوحده ومش بتتوزع على أيام، وكل حركة تفتح مستندها المصدر."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R14StoreFilter idPrefix="account-statement" filters={filters} update={update} />
      <R14AccountFilter idPrefix="account-statement" filters={filters} update={update} />
      <R14AccountTypeFilter idPrefix="account-statement" filters={filters} update={update} />
      <Combobox id="account-statement-movement-type" className="w-52" label="نوع الحركة"
        value={filters.movementType ?? null} onChange={value => update({ movementType: value ?? undefined })}
        options={[{ value: '', label: 'كل الأنواع' }, ...MOVEMENT_TYPE_OPTIONS]}
        placeholder="كل الأنواع" searchPlaceholder="ابحث عن نوع" />
      {canEmployee && <R14EmployeeUserFilter idPrefix="account-statement" filters={filters} update={update} />}
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="كشف حسابات النقدية"
      period={`${request.from} — ${request.to} (${tz ?? 'Africa/Cairo'})`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="إجماليات الترويسة من نفس الحركات المفلترة؛ الرصيد الجاري لكل حساب لوحده بالترتيب الزمني."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>{r9Number(data.totals.movementCount)} حركة · داخل {data.totals.inText} · خارج {data.totals.outText} · صافي {data.totals.netText}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل كشف الحسابات" message="راجع الفترة والفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R9Kpis items={[
          { label: 'حركات مطابقة للفلاتر', value: r9Number(data.totals.movementCount), hint: `داخل ${data.totals.inText} · خارج ${data.totals.outText}` },
          { label: 'صافي الحركات المفلترة', value: r14Money(data.totals.netText), hint: 'من نفس صفوف الجدول بعد الفلاتر، مش رقم تاني' },
          { label: 'عكس في الفترة', value: `${r9Number(data.totals.reversalCount)} · ${data.totals.reversalsNetText}`, hint: 'العكس حركة جديدة مصنفة على بند أصلها' },
          { label: 'بدون تاريخ عمل', value: `${r9Number(data.totals.undatedCount)} · صافي ${data.totals.undatedNetText}`, hint: 'مش داخلة في حركات الفترة ولا متوزعة على أيام' },
        ]} />
        {!data.includeOwnerCapital && <p className="rounded-md border border-border px-3 py-2 text-xs text-muted-foreground">حركات رأس مال المالك {r14Masked} ومستبعدة من الصفوف والإجماليات والرصيد الجاري المعروض.</p>}
        <R12Section title="مطابقة كل حساب: أول الفترة + حركات الفترة = آخر الفترة"
          hint="أول وآخر الفترة لكل حساب لوحده بنفس أساس مركز النقدية، والمفلتر هو مجموع الصفوف الظاهرة بعد الفلاتر.">
          <R12Chips items={data.accounts.map(account =>
            <span key={account.accountId}>
              {account.accountName} · {account.accountTypeLabelAr} · {account.currency}{account.isActive ? '' : ' · موقوف'}
              {`: أول ${account.openingText} + داخل ${account.periodInText} − خارج ${account.periodOutText} = آخر ${account.closingText}`}
              {` · مفلتر ${r9Number(account.filteredCount)} حركة بصافي ${account.filteredNetText}`}
            </span>)} />
        </R12Section>
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">الحركات</h2>
              <p className="mt-1 text-xs text-muted-foreground">الأحدث الأول افتراضيًا، والرصيد الجاري محسوب بالترتيب الزمني مهما كان ترتيب العرض.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: (filters.sortBy ?? 'occurred') === 'occurred' ? 'businessDate' : (filters.sortBy ?? 'occurred'), direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId === 'businessDate' ? 'occurred' : sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.movementId} emptyTitle="مفيش حركات مطابقة" />
            : <EmptyState title="مفيش حركات مطابقة" description="غيّر الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل كشف الحسابات…" description="بنحسب الرصيد الجاري لكل حساب." />}
  </ReportWorkspace>
}
