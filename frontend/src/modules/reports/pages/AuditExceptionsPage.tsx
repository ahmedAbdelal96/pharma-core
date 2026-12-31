import { useState } from 'react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useAuditExceptions } from '../hooks/use-reports'
import type { AuditExceptionRow } from '../types/employees-audit-quality-r16.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, R9PartyFilters, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { R16Actions, R16Basis } from '../components/EmployeesAuditQualityR16Shared'

export function AuditExceptionsPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'occurred' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const request: ReportFilters = { ...filters, exceptionsOnly: filters.exceptionsOnly ?? true, search: deferredSearch || undefined }
  const report = useAuditExceptions(request)
  const permissions = useCurrentUser().data?.permissions ?? []
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const canIdentity = permissions.includes('employees.list.view') || permissions.includes('reports.employee.view')
  const output = useR9Output<AuditExceptionRow>(request, {
    csv: reportsApi.exportAuditExceptions, excel: reportsApi.exportAuditExceptionsExcel,
    pdf: reportsApi.exportAuditExceptionsPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.auditExceptions({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<AuditExceptionRow>[] = [
    { id: 'occurred', header: 'الوقت', sortable: true, width: '150px',
      cell: ({ row }) => r9DateTime(row.occurredAtUtc, tz) },
    { id: 'actor', header: 'الفاعل', sortable: true, width: '190px', cell: ({ row }) =>
      <span>{row.actorName ?? 'محجوب بالصلاحية'}<br />
      <span className="text-muted-foreground">{row.linkStatusLabelAr}</span></span> },
    { id: 'link', header: 'الربط', width: '160px', cell: ({ row }) => row.linkStatusLabelAr },
    { id: 'module', header: 'الوحدة', sortable: true, width: '170px',
      cell: ({ row }) => `${row.moduleLabelAr} (${row.module})` },
    { id: 'action', header: 'العملية', sortable: true, width: '210px',
      cell: ({ row }) => `${row.actionLabelAr} (${row.action})` },
    { id: 'result', header: 'النتيجة', sortable: true, width: '170px', cell: ({ row }) =>
      <span className={row.result === 'DENIED' ? 'font-bold text-destructive' : undefined}>
        {row.resultLabelAr} ({row.result})</span> },
    { id: 'exception', header: 'استثناء / حساسة', width: '140px',
      cell: ({ row }) => `${row.isException ? 'استثناء' : 'عادي'}${row.isSensitive ? ' · حساسة' : ''}` },
    { id: 'resource', header: 'السجل', width: '220px', cell: ({ row }) =>
      row.resourceType ? `${row.resourceType}${row.resourceId ? ` · ${row.resourceId}` : ''}` : '—' },
    { id: 'reason', header: 'السبب', width: '220px', cell: ({ row }) => row.reason ?? '—' },
    { id: 'before', header: 'قبل (ملخص مسموح)', width: '260px', cell: ({ row }) => row.beforeSummaryAr ?? '—' },
    { id: 'after', header: 'بعد (ملخص مسموح)', width: '260px', cell: ({ row }) => row.afterSummaryAr ?? '—' },
    { id: 'change', header: 'التغيير', width: '280px', cell: ({ row }) => row.changeSummaryAr ?? '—' },
    { id: 'actions', header: 'تفاصيل', width: '220px', cell: ({ row }) => <R16Actions actions={row.actions} /> },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: String(column.header) }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="audit.exceptions" title="استثناءات التدقيق"
    purpose="المحاولات المرفوضة والمتعارضة والفاشلة والعمليات الحساسة حتى لو نجحت. قبل/بعد ملخص مسموح بس، ومفيش كلمات مرور أو جلسات أو أسرار."
    filters={filters} onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch}
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R9PartyFilters idPrefix="audit-exceptions" filters={filters} update={update}
        canViewCustomers={false} canViewEmployees={canIdentity} showStore={false} />
      <Combobox id="audit-exceptions-only" className="w-52" label="النطاق"
        value={String(filters.exceptionsOnly ?? true)}
        onChange={value => update({ exceptionsOnly: value === 'true' })}
        options={[{ value: 'true', label: 'استثناءات بس' }, { value: 'false', label: 'كل الأحداث' }]}
        placeholder="استثناءات بس" searchPlaceholder="ابحث" />
      <Combobox id="audit-exceptions-result" className="w-52" label="النتيجة"
        value={filters.result ?? null} onChange={value => update({ result: value ?? undefined })}
        options={[{ value: '', label: 'كل النتائج' },
          { value: 'DENIED', label: 'مرفوض بالصلاحية' },
          { value: 'CONFLICT', label: 'تعارض' },
          { value: 'FAILED', label: 'فشل' },
          { value: 'FAILURE', label: 'فشل (FAILURE)' },
          { value: 'REJECTED', label: 'مرفوض' },
          { value: 'SUCCESS', label: 'نجاح' }]}
        placeholder="كل النتائج" searchPlaceholder="ابحث" />
      <Combobox id="audit-exceptions-module" className="w-56" label="الوحدة"
        value={filters.module ?? null} onChange={value => update({ module: value ?? undefined })}
        options={[{ value: '', label: 'كل الوحدات' },
          { value: 'identity', label: 'الحسابات والصلاحيات' },
          { value: 'employees', label: 'الموظفون' },
          { value: 'sales', label: 'المبيعات' },
          { value: 'reports', label: 'التقارير' },
          { value: 'duplicate-cleanup', label: 'دمج المكررات' }]}
        placeholder="كل الوحدات" searchPlaceholder="ابحث أو اكتب في البحث العام" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="استثناءات التدقيق"
      period={`${data.from} إلى ${data.to} (${data.timeZoneId})`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note={data.basisLabelAr}
      columns={displayedColumns} rows={output.printRows}
      totals={<span>إجمالي كل النتيجة: {r9Number(data.totals.eventCount)} حدث · استثناءات {r9Number(data.totals.exceptionCount)} · مرفوض {r9Number(data.totals.deniedCount)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل استثناءات التدقيق" message="راجع الفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R16Basis text={data.basisLabelAr} />
        <R9Kpis items={[
          { label: 'أحداث مطابقة (كل النتيجة)', value: r9Number(data.totals.eventCount) },
          { label: 'استثناءات', value: r9Number(data.totals.exceptionCount),
            hint: `حساسة ${r9Number(data.totals.sensitiveCount)}` },
          { label: 'مرفوض / تعارض / فشل', value: `${r9Number(data.totals.deniedCount)} / ${r9Number(data.totals.conflictCount)} / ${r9Number(data.totals.failedCount)}` },
          { label: 'فاعلين / غير مسجل', value: `${r9Number(data.totals.actorCount)} / ${r9Number(data.totals.unassignedCount)}` },
        ]} />
        <Card><CardContent className="space-y-2 p-4">
          <h2 className="text-sm font-bold">ملخص كامل النتيجة المفلترة</h2>
          <p className="text-xs text-muted-foreground">
            بالفاعل: {data.byActor.map(x => `${x.labelAr}: ${r9Number(x.count)}`).join(' · ') || '—'}<br />
            بالعملية: {data.byAction.map(x => `${x.labelAr}: ${r9Number(x.count)}`).join(' · ') || '—'}<br />
            بالوحدة: {data.byModule.map(x => `${x.labelAr}: ${r9Number(x.count)}`).join(' · ') || '—'}<br />
            بالنتيجة: {data.byResult.map(x => `${x.labelAr}: ${r9Number(x.count)}`).join(' · ') || '—'}
          </p>
        </CardContent></Card>
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">الأحداث</h2>
              <p className="mt-1 text-xs text-muted-foreground">الأحدث أولًا افتراضيًا. دوس على تفاصيل السجل يفتح المستند أو كل أحداثه.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'occurred', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.id} emptyTitle="مفيش أحداث مطابقة" />
            : <EmptyState title="مفيش أحداث مطابقة" description="غيّر الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل استثناءات التدقيق…" description="بنراجع أحداث التدقيق في الفترة." />}
  </ReportWorkspace>
}
