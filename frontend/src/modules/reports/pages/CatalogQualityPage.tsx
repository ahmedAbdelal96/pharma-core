import { useState } from 'react'
import { Link } from 'react-router-dom'
import { ArrowUpRight } from 'lucide-react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useCatalogQuality } from '../hooks/use-reports'
import type { CatalogQualityRow } from '../types/products-r12.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9FilterSummary, r9GeneratedAt, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { R12Chips } from '../components/ProductsR12Shared'

const ISSUES = [
  ['missing-barcode', 'بدون باركود قابل للمسح'], ['ambiguous-barcode', 'باركود ملتبس / مكرر'],
  ['missing-item-code', 'بدون كود صنف'], ['ambiguous-item-code', 'كود صنف ملتبس'],
  ['missing-name-ar', 'بدون اسم عربي'], ['missing-name-en', 'بدون اسم إنجليزي'],
  ['missing-price', 'بدون سعر جمهور ساري'], ['packaging-not-approved', 'عبوة غير معتمدة'],
  ['expiry-policy-conflict', 'تعارض سياسة الصلاحية'],
  ['alternatives-undocumented', 'بدائل غير موثقة'],
  ['retired-with-stock', 'موقوف ولسه عنده رصيد'], ['duplicate-candidate', 'مرشح تكرار'],
] as const

export function CatalogQualityPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'severity' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const request: ReportFilters = { ...filters, search: deferredSearch || undefined }
  const report = useCatalogQuality(request)
  const permissions = useCurrentUser().data?.permissions ?? []
  const canExport = permissions.includes('reports.export.standard')
  const output = useR9Output<CatalogQualityRow>(request, {
    csv: reportsApi.exportCatalogQuality, excel: reportsApi.exportCatalogQualityExcel,
    pdf: reportsApi.exportCatalogQualityPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.catalogQuality({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<CatalogQualityRow>[] = [
    { id: 'product', header: 'الصنف', sortable: true, width: '220px', cell: ({ row }) =>
      <Link to={`/reports/product-360?productId=${row.productId}`} className="font-medium text-primary hover:underline">
        {row.productNameAr}{row.productNameEn ? <span className="text-muted-foreground"> · {row.productNameEn}</span> : null}
      </Link> },
    { id: 'lifecycle', header: 'الحالة', width: '110px', cell: ({ row }) => row.lifecycleLabelAr },
    { id: 'itemCode', header: 'كود الصنف', width: '110px', cell: ({ row }) =>
      row.itemCode ? <BidiText>{row.itemCode}</BidiText> : 'غير مسجل' },
    { id: 'barcode', header: 'الباركود', width: '140px', cell: ({ row }) =>
      row.barcode ? <BidiText>{row.barcode}</BidiText> : 'غير مسجل/ملتبس' },
    { id: 'issue', header: 'المشكلة', sortable: true, width: '180px', cell: ({ row }) => row.issueLabelAr },
    { id: 'severity', header: 'الخطورة', sortable: true, width: '150px', cell: ({ row }) =>
      <span className={row.severity === 'critical' ? 'font-bold text-destructive' : undefined}>{row.severityLabelAr}</span> },
    { id: 'detail', header: 'التفاصيل', width: '300px', cell: ({ row }) => row.detailAr },
    { id: 'action', header: 'الإجراء', width: '160px', cell: ({ row }) =>
      <Link to={row.actionPath} className="inline-flex items-center gap-1 font-semibold text-primary hover:underline">
        {row.actionLabelAr}<ArrowUpRight className="size-3.5" /></Link> },
    { id: 'updated', header: 'آخر تحديث للصنف', sortable: true, width: '130px',
      cell: ({ row }) => row.productUpdatedAtUtc.slice(0, 10) },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: String(column.header) }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="products.catalog-quality" title="جودة بيانات الأصناف"
    purpose="مشاكل بيانات الأصناف مرتبة بالخطورة: الحرج الأول لأنه يوقف البيع أو المسح. كود الصنف مش الباركود، وكل مشكلة تفتح شاشة إصلاحها على طول."
    filters={filters} onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod={false}
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <Combobox id="catalog-quality-issue" className="w-56" label="المشكلة"
        value={filters.issue ?? null} onChange={value => update({ issue: value ?? undefined })}
        options={[{ value: '', label: 'كل المشاكل' }, ...ISSUES.map(([value, label]) => ({ value, label }))]}
        placeholder="كل المشاكل" searchPlaceholder="ابحث عن مشكلة" />
      <Combobox id="catalog-quality-severity" className="w-48" label="الخطورة"
        value={filters.severity ?? null} onChange={value => update({ severity: value ?? undefined })}
        options={[{ value: '', label: 'كل الدرجات' },
          { value: 'critical', label: 'حرج — يوقف الشغل' },
          { value: 'warning', label: 'يحتاج مراجعة' },
          { value: 'info', label: 'تحسين' }]}
        placeholder="كل الدرجات" searchPlaceholder="ابحث" />
      <Combobox id="catalog-quality-lifecycle" className="w-44" label="حالة الصنف"
        value={filters.lifecycle ?? null} onChange={value => update({ lifecycle: value ?? undefined })}
        options={[{ value: '', label: 'كل الحالات' },
          { value: 'Active', label: 'نشط' }, { value: 'Draft', label: 'مسودة' },
          { value: 'Retired', label: 'موقوف / متقاعد' }]}
        placeholder="كل الحالات" searchPlaceholder="ابحث" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="جودة بيانات الأصناف"
      period={`كما في ${data.businessDate}`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="كود الصنف مش الباركود. الترتيب الافتراضي بالخطورة ثم الأحدث تحديثًا."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>{r9Number(data.totals.issueCount)} مشكلة على {r9Number(data.totals.productCount)} صنف · حرج {r9Number(data.totals.criticalCount)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل جودة بيانات الأصناف" message="راجع الفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R9Kpis items={[
          { label: 'مشاكل مطابقة', value: r9Number(data.totals.issueCount), hint: 'كامل النتائج المطابقة، مش الصفحة' },
          { label: 'أصناف عندها مشاكل', value: r9Number(data.totals.productCount) },
          { label: 'حرج — يوقف الشغل', value: r9Number(data.totals.criticalCount), hint: 'باركود/سعر/عبوة/اسم عربي' },
          { label: 'يحتاج مراجعة / تحسين', value: `${r9Number(data.totals.warningCount)} / ${r9Number(data.totals.infoCount)}` },
        ]} />
        {data.totals.byIssue.length > 0 && <Card><CardContent className="space-y-2 p-4">
          <h2 className="text-sm font-bold">المشاكل حسب النوع</h2>
          <R12Chips items={data.totals.byIssue.map(issue =>
            <button key={issue.issue} type="button" className="hover:underline"
              onClick={() => update({ issue: issue.issue })}>
              {issue.issueLabelAr}: {r9Number(issue.count)}
            </button>)} />
        </CardContent></Card>}
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">المشاكل</h2>
              <p className="mt-1 text-xs text-muted-foreground">الحرج الأول افتراضيًا ثم الأحدث تحديثًا، وتقدر تغير الترتيب. دوس على الصنف يفتح ملفه 360، وعلى الإجراء يفتح شاشة الإصلاح.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'severity', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => `${row.productId}|${row.issue}`} emptyTitle="مفيش مشاكل مطابقة" />
            : <EmptyState title="مفيش مشاكل مطابقة" description="بيانات الأصناف سليمة على الفلاتر دي، أو غيّر الفلاتر." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري فحص بيانات الأصناف…" description="بنراجع الباركود والكود والسعر والعبوة والصلاحية." />}
  </ReportWorkspace>
}
