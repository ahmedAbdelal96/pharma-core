import { useState } from 'react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useShiftsReport } from '../hooks/use-reports'
import type { ShiftReportRow } from '../types/finance-r14.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { r11ShiftDate } from '../components/SuppliersR11Shared'
import { R12Chips, R12Section } from '../components/ProductsR12Shared'
import { R14AccountFilter, R14Actions, R14EmployeeUserFilter, R14StoreFilter, r14Money, r14Unknown } from '../components/FinanceR14Shared'

export function CashierShiftReportPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'opened' })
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
  const report = useShiftsReport(request, Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const canEmployee = permissions.includes('employees.list.view') || permissions.includes('reports.employee.view')
  const output = useR9Output<ShiftReportRow>(request, {
    csv: reportsApi.exportShiftsReport, excel: reportsApi.exportShiftsReportExcel, pdf: reportsApi.exportShiftsReportPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.shiftsReport({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<ShiftReportRow>[] = [
    { id: 'businessDate', header: 'تاريخ العمل / الفتح', sortable: true, width: '160px', cell: ({ row }) =>
      <span>{row.businessDate}<span className="block text-[11px] text-muted-foreground">{r9DateTime(row.openedAtUtc, tz)}</span></span> },
    { id: 'account', header: 'الدرج', sortable: true, width: '170px', cell: ({ row }) =>
      <span>{row.accountName}<span className="block text-[11px] text-muted-foreground">{row.storeNameAr} · {row.currency}</span></span> },
    ...(data?.includeEmployee ? [
      { id: 'employee', header: 'الكاشير', width: '150px', cell: ({ row }: { row: ShiftReportRow }) =>
        <span>{row.cashierName ?? 'غير مسجل'}
          {row.handedOverToName ? <span className="block text-[11px] text-muted-foreground">سلّم لـ {row.handedOverToName}</span> : null}</span> },
    ] : []),
    { id: 'status', header: 'الحالة', width: '190px', cell: ({ row }) =>
      <span>{row.statusLabelAr}
        {row.forgottenClose ? <span className="block text-[11px] font-semibold text-destructive">نسي يقفل · مفتوحة من {r9Number(row.openAgeDays)} يوم</span> : null}
        {row.reviewed ? <span className="block text-[11px] text-muted-foreground">اترجعت من المالك</span> : null}</span> },
    { id: 'opening', header: 'الافتتاح الموجود', sortable: true, align: 'end', width: '140px', cell: ({ row }) =>
      <span>{r14Money(row.openingFoundText, row.currency)}
        {row.openingChainBreak
          ? <span className="block text-[11px] font-semibold text-destructive">اللي قبلها ساب {row.previousLeftText} · فرق {row.openingDifferenceText}</span>
          : row.previousLeftText != null
            ? <span className="block text-[11px] text-muted-foreground">مطابق لمتروك اللي قبلها</span> : null}</span> },
    { id: 'movementNet', header: 'صافي حركات الوردية', align: 'end', width: '150px', cell: ({ row }) =>
      <span>{r14Money(row.movementNetText, row.currency)}
        <span className="block text-[11px] text-muted-foreground">{r9Number(row.movementCount)} حركة</span></span> },
    { id: 'expected', header: 'المتوقع عند التقفيل', align: 'end', width: '150px', cell: ({ row }) =>
      row.expectedClosingText == null ? r14Unknown : r14Money(row.expectedClosingText, row.currency) },
    { id: 'counted', header: 'المعدود / المتروك', sortable: true, align: 'end', width: '150px', cell: ({ row }) =>
      row.countedLeftText == null ? 'اتقفلت من غير عدّ' : r14Money(row.countedLeftText, row.currency) },
    { id: 'variance', header: 'الفرق', sortable: true, align: 'end', width: '150px', cell: ({ row }) =>
      row.varianceText == null ? r14Unknown
        : <span className={row.varianceKind === 'shortage' ? 'font-bold text-destructive' : undefined}>
            {r14Money(row.varianceText, row.currency)}
            <span className="block text-[11px] text-muted-foreground">{row.varianceLabelAr}</span></span> },
    { id: 'handover', header: 'سلسلة التسليم', width: '190px', cell: ({ row }) =>
      row.nextOpeningFoundText == null ? 'مفيش وردية بعدها'
        : <span>اللي بعدها وجدت {row.nextOpeningFoundText}
            {row.handoverChainBreak
              ? <span className="block text-[11px] font-semibold text-destructive">كسر تسليم · فرق {row.handoverDifferenceText}</span>
              : <span className="block text-[11px] text-muted-foreground">التسليم مطابق</span>}</span> },
    { id: 'reason', header: 'سبب التقفيل / المراجعة', width: '200px', cell: ({ row }) =>
      <span>{row.closeReason ?? '—'}
        {row.reviewNote ? <span className="block text-[11px] text-muted-foreground">مراجعة: {row.reviewNote}</span> : null}</span> },
    { id: 'actions', header: 'إجراءات', width: '130px', cell: ({ row }) => <R14Actions actions={row.actions} /> },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="financial.cashier-shifts" title="ورديات الكاشير وفروق الدرج"
    purpose="كل وردية: الافتتاح الموجود وصافي حركاتها والمتوقع والمعدود المتروك والفرق، ومين نسي يقفل، وسلسلة التسليم بين اللي ساب واللي وجد. العدّ والفرق ملاحظة للمالك — المراجعة ما بتعملش حركة تعديل على رصيد الدرج."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R14StoreFilter idPrefix="shifts" filters={filters} update={update} />
      <R14AccountFilter idPrefix="shifts" filters={filters} update={update} label="الدرج" />
      {canEmployee && <R14EmployeeUserFilter idPrefix="shifts" filters={filters} update={update} />}
      <Combobox id="shifts-status" className="w-48" label="الحالة"
        value={filters.status ?? null} onChange={value => update({ status: value ?? undefined })}
        options={[
          { value: '', label: 'الكل' }, { value: 'Open', label: 'مفتوحة' },
          { value: 'Closed', label: 'مقفولة بعدّ' }, { value: 'NeedsReview', label: 'محتاجة مراجعة' },
          { value: 'Reviewed', label: 'اترجعت' }, { value: 'ClosedWithoutCount', label: 'اتقفلت من غير عدّ' },
        ]}
        placeholder="الكل" searchPlaceholder="ابحث عن حالة" />
      <Combobox id="shifts-discrepancies" className="w-44" label="الفروق"
        value={filters.discrepanciesOnly ? 'true' : ''} onChange={value => update({ discrepanciesOnly: value === 'true' ? true : undefined })}
        options={[{ value: '', label: 'كل الورديات' }, { value: 'true', label: 'فروق ومن غير عدّ بس' }]}
        placeholder="كل الورديات" searchPlaceholder="ابحث" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="ورديات الكاشير وفروق الدرج"
      period={`${request.from} — ${request.to} (${tz ?? 'Africa/Cairo'})`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="العدّ والفرق ملاحظة للمالك؛ المراجعة ما بتعملش حركة تعديل على رصيد الدرج."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>{r9Number(data.totals.shiftCount)} وردية · عجز {data.totals.shortageTotalText} · زيادة {data.totals.surplusTotalText} · صافي فرق {data.totals.netVarianceText}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل الورديات" message="راجع الفترة والفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R9Kpis items={[
          { label: 'ورديات في الفترة', value: r9Number(data.totals.shiftCount), hint: `مفتوحة ${r9Number(data.totals.openCount)} · مقفولة ${r9Number(data.totals.closedCount)} · اترجعت ${r9Number(data.totals.reviewedCount)}` },
          { label: 'عجز / زيادة', value: `${data.totals.shortageTotalText} / ${data.totals.surplusTotalText}`, hint: `عجز في ${r9Number(data.totals.shortageCount)} وردية · زيادة في ${r9Number(data.totals.surplusCount)} · صافي ${data.totals.netVarianceText}` },
          { label: 'نسي يقفل / من غير عدّ', value: `${r9Number(data.totals.forgottenCloseCount)} / ${r9Number(data.totals.closedWithoutCountCount)}`, hint: 'الفرق فيهم غير محسوم ومش بصفر' },
          { label: 'كسر سلسلة التسليم', value: r9Number(data.totals.handoverBreakCount), hint: 'اللي وجد غير اللي اتساب في نفس الدرج' },
        ]} />
        {data.byEmployee.length > 0 && <R12Section title="نمط كل كاشير في الفترة"
          hint="عدد الورديات والعجز والزيادة ومتوسط الفرق ومن غير عدّ ونسي يقفل وكسر التسليم لكل كاشير.">
          <R12Chips items={data.byEmployee.map(pattern =>
            <span key={pattern.cashierUserId}>
              {pattern.cashierName ?? 'كاشير محجوب بالصلاحية'}: {r9Number(pattern.shiftCount)} وردية
              {` · عجز ${pattern.shortageTotalText} (${r9Number(pattern.shortageCount)}) · زيادة ${pattern.surplusTotalText} (${r9Number(pattern.surplusCount)})`}
              {` · متوسط فرق ${pattern.averageVarianceText ?? r14Unknown}`}
              {pattern.closedWithoutCountCount ? ` · من غير عدّ ${r9Number(pattern.closedWithoutCountCount)}` : ''}
              {pattern.forgottenCloseCount ? ` · نسي يقفل ${r9Number(pattern.forgottenCloseCount)}` : ''}
              {pattern.handoverBreakCount ? ` · كسر تسليم ${r9Number(pattern.handoverBreakCount)}` : ''}
            </span>)} />
        </R12Section>}
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">الورديات</h2>
              <p className="mt-1 text-xs text-muted-foreground">الأحدث الأول افتراضيًا. المتوقع = الافتتاح الموجود + صافي حركات الوردية كما اتسجل وقت التقفيل.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: (filters.sortBy ?? 'opened') === 'opened' ? 'businessDate' : (filters.sortBy ?? 'opened'), direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId === 'businessDate' ? 'opened' : sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.shiftId} emptyTitle="مفيش ورديات مطابقة" />
            : <EmptyState title="مفيش ورديات مطابقة" description="غيّر الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل الورديات…" description="بنراجع الافتتاح والتقفيل وسلسلة التسليم." />}
  </ReportWorkspace>
}
