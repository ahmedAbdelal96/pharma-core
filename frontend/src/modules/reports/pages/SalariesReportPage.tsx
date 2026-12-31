import { useState } from 'react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useSalariesReport } from '../hooks/use-reports'
import type { SalaryReportRow } from '../types/finance-r14.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9FilterSummary, r9GeneratedAt, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { R14AccountFilter, R14Actions, R14EmployeeFilter, r14Money, r14Unknown } from '../components/FinanceR14Shared'

export function SalariesReportPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'month' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const businessDate = pharmacyTime.data?.businessDate ?? ''
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const request: ReportFilters = {
    ...filters,
    from: filters.from ?? (businessDate ? `${businessDate.slice(0, 8)}01` : undefined),
    to: filters.to ?? (businessDate || undefined),
    search: deferredSearch || undefined,
  }
  const report = useSalariesReport(request, Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<SalaryReportRow>(request, {
    csv: reportsApi.exportSalariesReport, excel: reportsApi.exportSalariesReportExcel, pdf: reportsApi.exportSalariesReportPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.salariesReport({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<SalaryReportRow>[] = [
    { id: 'employee', header: 'الموظف', sortable: true, width: '200px', cell: ({ row }) =>
      <span>{row.employeeName}
        <span className="block text-[11px] text-muted-foreground">{row.employeeCode ? <>كود <BidiText>{row.employeeCode}</BidiText> · </> : null}{row.employmentStatusLabelAr}</span></span> },
    { id: 'month', header: 'الشهر', sortable: true, width: '120px', cell: ({ row }) => row.monthLabelAr },
    { id: 'state', header: 'الحالة', width: '210px', cell: ({ row }) =>
      <span className={row.state === 'unpaid' || row.state === 'unknown' ? 'font-semibold text-destructive' : undefined}>{row.stateLabelAr}</span> },
    { id: 'obligation', header: 'الاستحقاق المجهز (مصروف الشهر)', align: 'end', width: '190px', cell: ({ row }) =>
      row.agreedAmountText == null ? r14Unknown : r14Money(row.agreedAmountText) },
    { id: 'currentSalary', header: 'المرتب الشهري المسجل حاليًا', align: 'end', width: '180px', cell: ({ row }) =>
      row.currentMonthlySalaryText == null ? 'غير مسجل' : r14Money(row.currentMonthlySalaryText) },
    { id: 'paid', header: 'المدفوع نقدًا', sortable: true, align: 'end', width: '140px', cell: ({ row }) => r14Money(row.paidText) },
    { id: 'paidInPeriod', header: 'المدفوع في الفترة', align: 'end', width: '140px', cell: ({ row }) => r14Money(row.paidInPeriodText) },
    { id: 'remaining', header: 'المتبقي', sortable: true, align: 'end', width: '130px', cell: ({ row }) =>
      row.remainingText == null ? r14Unknown : <span className="font-bold">{r14Money(row.remainingText)}</span> },
    { id: 'age', header: 'عمر المتبقي', sortable: true, align: 'end', width: '120px', cell: ({ row }) =>
      row.unpaidAgeDays == null ? '—' : `${r9Number(row.unpaidAgeDays)} يوم` },
    { id: 'payments', header: 'الدفعات ومن أي حساب', width: '300px', cell: ({ row }) =>
      row.payments.length
        ? <span>{row.payments.map(payment =>
            <span key={payment.paymentId} className="block text-[11px]">
              {payment.paymentDate}: {payment.amountText} من {payment.accountName} ({payment.accountTypeLabelAr}) · {payment.statusLabelAr}
            </span>)}</span>
        : <span className="text-muted-foreground">مفيش دفعات</span> },
    { id: 'actions', header: 'إجراءات', width: '140px', cell: ({ row }) => <R14Actions actions={row.actions} /> },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="financial.salaries" title="المرتبات: استحقاق ومدفوع ومتبقي"
    purpose="لكل موظف وشهر: الاستحقاق المجهز هو مصروف المرتبات في نتيجة التشغيل مرة واحدة، والمدفوع نقدًا بيظهر في التدفق النقدي ومش بيتحسب مصروف تاني. الشهر غير المجهز والمرتب غير المسجل ظاهرين بحالتهم ومش بصفر، والمتبقي بعمره من آخر الشهر."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R14EmployeeFilter idPrefix="salaries" filters={filters} update={update} />
      <R14AccountFilter idPrefix="salaries" filters={filters} update={update} label="حساب الدفع" />
      <Combobox id="salaries-status" className="w-48" label="الحالة"
        value={filters.status ?? null} onChange={value => update({ status: value ?? undefined })}
        options={[
          { value: '', label: 'الكل' }, { value: 'paid', label: 'مدفوع بالكامل' },
          { value: 'partial', label: 'مدفوع جزء' }, { value: 'unpaid', label: 'لسه ما اتدفعش' },
          { value: 'unprepared', label: 'الشهر غير مجهز' }, { value: 'unknown', label: 'المرتب غير مسجل' },
        ]}
        placeholder="الكل" searchPlaceholder="ابحث عن حالة" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="المرتبات: استحقاق ومدفوع ومتبقي"
      period={`${request.from} — ${request.to} (${tz ?? 'Africa/Cairo'})`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="الاستحقاق المجهز مصروف الشهر مرة واحدة في نتيجة التشغيل؛ المدفوع نقدًا في التدفق النقدي ومش مصروف تاني. غير المجهز وغير المسجل مش بصفر."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>استحقاق {data.totals.obligationText} · مدفوع {data.totals.paidText} · متبقي {data.totals.remainingText}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل المرتبات" message="راجع الفترة والفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R9Kpis items={[
          { label: 'استحقاق مجهز (مصروف الشهور)', value: r14Money(data.totals.obligationText), hint: `${r9Number(data.totals.preparedCount)} موظف-شهر مجهز · نفس رقم نتيجة التشغيل` },
          { label: 'مدفوع نقدًا', value: r14Money(data.totals.paidText), hint: `منه في الفترة ${data.totals.paidInPeriodText} · نفس بند التدفق النقدي` },
          { label: 'متبقي', value: r14Money(data.totals.remainingText), hint: `أقدم متبقي عمره ${r9Number(data.totals.oldestUnpaidAgeDays)} يوم` },
          { label: 'غير مجهز / مرتب غير مسجل', value: `${r9Number(data.totals.unpreparedCount)} / ${r9Number(data.totals.unknownSalaryCount)}`, hint: 'ظاهرين بحالتهم ومش داخلين الإجماليات بصفر' },
        ]} />
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">الموظفون والشهور</h2>
              <p className="mt-1 text-xs text-muted-foreground">الأحدث شهرًا الأول افتراضيًا. مدفوع بالكامل {r9Number(data.totals.paidInFullCount)} · جزء {r9Number(data.totals.partialCount)} · لسه {r9Number(data.totals.unpaidCount)}.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'month', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.rowKey} emptyTitle="مفيش مرتبات مطابقة" />
            : <EmptyState title="مفيش مرتبات مطابقة" description="غيّر الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل المرتبات…" description="بنراجع الاستحقاق والمدفوع والمتبقي لكل موظف وشهر." />}
  </ReportWorkspace>
}
