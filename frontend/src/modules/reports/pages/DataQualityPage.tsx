import { useState } from 'react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useDataQuality } from '../hooks/use-reports'
import type { DataQualityRow } from '../types/employees-audit-quality-r16.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { R16Actions, R16Basis } from '../components/EmployeesAuditQualityR16Shared'

export function DataQualityPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'occurred' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const request: ReportFilters = { ...filters, search: deferredSearch || undefined }
  const report = useDataQuality(request)
  const permissions = useCurrentUser().data?.permissions ?? []
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<DataQualityRow>(request, {
    csv: reportsApi.exportDataQuality, excel: reportsApi.exportDataQualityExcel,
    pdf: reportsApi.exportDataQualityPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.dataQuality({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<DataQualityRow>[] = [
    { id: 'section', header: 'القسم', width: '150px', cell: ({ row }) => row.sectionLabelAr },
    { id: 'entity', header: 'النوع', width: '150px', cell: ({ row }) => row.entityTypeLabelAr },
    { id: 'status', header: 'الحالة', width: '180px', cell: ({ row }) => row.statusLabelAr },
    { id: 'severity', header: 'الخطورة', sortable: true, width: '110px', cell: ({ row }) =>
      <span className={row.severity === 'critical' ? 'font-bold text-destructive' : undefined}>{row.severityLabelAr}</span> },
    { id: 'title', header: 'العنوان', sortable: true, width: '220px', cell: ({ row }) => row.titleAr },
    { id: 'detail', header: 'التفاصيل', width: '320px', cell: ({ row }) => row.detailAr },
    { id: 'left', header: 'السجل الأول', width: '200px', cell: ({ row }) =>
      row.leftName ? `${row.leftName}${row.leftCode ? ` · ${row.leftCode}` : ''}` : '—' },
    { id: 'right', header: 'السجل الثاني', width: '200px', cell: ({ row }) =>
      row.rightName ? `${row.rightName}${row.rightCode ? ` · ${row.rightCode}` : ''}` : '—' },
    { id: 'score', header: 'درجة التشابه', sortable: true, width: '120px',
      cell: ({ row }) => row.score == null ? '—' : r9Number(row.score) },
    { id: 'signals', header: 'إشارات', width: '220px', cell: ({ row }) => row.signalsAr.join('، ') || '—' },
    { id: 'count', header: 'العدد', sortable: true, width: '170px', cell: ({ row }) =>
      row.count == null ? '—' : `${r9Number(row.count)}${row.denominator != null ? ` من ${r9Number(row.denominator)}` : ''}` },
    { id: 'percent', header: 'النسبة %', width: '110px', cell: ({ row }) => row.percentText ?? 'غير معروف' },
    { id: 'occurred', header: 'الوقت', sortable: true, width: '150px',
      cell: ({ row }) => row.occurredAtUtc ? r9DateTime(row.occurredAtUtc, tz) : '—' },
    { id: 'actor', header: 'الفاعل', width: '160px', cell: ({ row }) => row.actorName ?? '—' },
    { id: 'actions', header: 'تفاصيل', width: '220px', cell: ({ row }) => <R16Actions actions={row.actions} /> },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: String(column.header) }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="quality.data" title="المكررات وجودة البيانات ومطابقة القديم"
    purpose="مرشحو مكررات وموقوف بسبب بيانات قديمة ومندمج في الفترة، وجودة أصناف بنفس أرقام تقريرها، ومطابقة أدلة النظام القديم منفصلة ومجهولها معلن."
    filters={filters} onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch}
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <Combobox id="data-quality-section" className="w-56" label="القسم"
        value={filters.section ?? null} onChange={value => update({ section: value ?? undefined })}
        options={[{ value: '', label: 'كل الأقسام' },
          { value: 'duplicates', label: 'مكررات' },
          { value: 'catalog', label: 'جودة الأصناف' },
          { value: 'migration', label: 'مطابقة البيانات القديمة' }]}
        placeholder="كل الأقسام" searchPlaceholder="ابحث" />
      <Combobox id="data-quality-entity" className="w-48" label="النوع"
        value={filters.entityType ?? null} onChange={value => update({ entityType: value ?? undefined })}
        options={[{ value: '', label: 'كل الأنواع' },
          { value: 'Product', label: 'صنف' },
          { value: 'Customer', label: 'عميل' },
          { value: 'Supplier', label: 'مورد' }]}
        placeholder="كل الأنواع" searchPlaceholder="ابحث" />
      <Combobox id="data-quality-status" className="w-60" label="الحالة"
        value={filters.status ?? null} onChange={value => update({ status: value ?? undefined })}
        options={[{ value: '', label: 'كل الحالات' },
          { value: 'candidate', label: 'مرشح للدمج' },
          { value: 'blocked-legacy', label: 'موقوف بسبب بيانات قديمة' },
          { value: 'merged', label: 'اندمج في الفترة' },
          { value: 'NeedsReview', label: 'محتاج مراجعة (قديم)' },
          { value: 'evidence', label: 'دليل قديم منفصل' }]}
        placeholder="كل الحالات" searchPlaceholder="ابحث" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="المكررات وجودة البيانات ومطابقة القديم"
      period={`${data.from} إلى ${data.to} (${data.timeZoneId})`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note={data.basisLabelAr}
      columns={displayedColumns} rows={output.printRows}
      totals={<span>إجمالي كل النتيجة: مرشح {r9Number(data.totals.duplicateCandidateCount)} · موقوف قديم {r9Number(data.totals.duplicateBlockedLegacyCount)} · اندمج {r9Number(data.totals.duplicateMergedCount)} · جودة أصناف {r9Number(data.totals.catalogIssueCount)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل جودة البيانات" message="راجع الفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R16Basis text={data.basisLabelAr} />
        <R9Kpis items={[
          { label: 'مرشحو مكررات / موقوف قديم', value: `${r9Number(data.totals.duplicateCandidateCount)} / ${r9Number(data.totals.duplicateBlockedLegacyCount)}`,
            hint: `اندمج في الفترة ${r9Number(data.totals.duplicateMergedCount)}` },
          { label: 'جودة أصناف (R12)', value: r9Number(data.totals.catalogIssueCount),
            hint: `حرج ${r9Number(data.totals.catalogCriticalCount)} · أصناف ${r9Number(data.totals.catalogProductCount)}` },
          { label: 'قديم محتاج مراجعة / مجهول', value: `${r9Number(data.totals.migrationNeedsReviewCount)} / ${r9Number(data.totals.migrationUnknownCount)}`,
            hint: data.includeMigration ? `أدلة ${r9Number(data.totals.migrationEvidenceCount)} · خط أساس ${data.totals.hasCurrentBaseline ? 'موجود' : 'غير موجود'}` : 'محجوب بالصلاحية' },
          { label: 'أدلة بيع / شراء / مالية قديمة', value: `${r9Number(data.totals.legacySalesEvidenceCount)} / ${r9Number(data.totals.legacyPurchaseEvidenceCount)} / ${r9Number(data.totals.legacyFinancialEvidenceCount)}`,
            hint: 'منفصلة عن أرقام التشغيل' },
        ]} />
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">بنود الجودة والمطابقة</h2>
              <p className="mt-1 text-xs text-muted-foreground">الأحدث أولًا افتراضيًا، وتقدر ترتب بالدرجة أو العدد أو الخطورة.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'occurred', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.rowKey} emptyTitle="مفيش بنود مطابقة" />
            : <EmptyState title="مفيش بنود مطابقة" description="غيّر الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل جودة البيانات…" description="بنراجع المكررات والأصناف والبيانات القديمة." />}
  </ReportWorkspace>
}
