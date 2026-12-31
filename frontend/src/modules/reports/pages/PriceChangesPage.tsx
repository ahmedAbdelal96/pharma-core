import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { usePriceChanges } from '../hooks/use-reports'
import type { PriceChangeRow } from '../types/products-r12.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { R11PartyFilters } from '../components/SuppliersR11Shared'
import { R12ProductPicker, r12Masked } from '../components/ProductsR12Shared'

export function PriceChangesPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'effective' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const businessDate = pharmacyTime.data?.businessDate ?? ''
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const request: ReportFilters = {
    ...filters,
    from: filters.from ?? (businessDate ? shift(businessDate, -89) : undefined),
    to: filters.to ?? (businessDate || undefined),
    search: deferredSearch || undefined,
  }
  const report = usePriceChanges(request, Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canEmployee = permissions.includes('employees.list.view') || permissions.includes('reports.employee.view')
  const canExport = permissions.includes('reports.export.standard')
  const output = useR9Output<PriceChangeRow>(request, {
    csv: reportsApi.exportPriceChanges, excel: reportsApi.exportPriceChangesExcel,
    pdf: reportsApi.exportPriceChangesPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.priceChanges({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<PriceChangeRow>[] = [
    { id: 'product', header: 'الصنف', sortable: true, width: '210px', cell: ({ row }) =>
      <Link to={`/reports/product-360?productId=${row.productId}`} className="font-medium text-primary hover:underline">{row.productNameAr}</Link> },
    { id: 'itemCode', header: 'كود الصنف', width: '100px', cell: ({ row }) =>
      row.itemCode ? <BidiText>{row.itemCode}</BidiText> : 'غير مسجل' },
    { id: 'unit', header: 'الوحدة', width: '100px', cell: ({ row }) => row.unitNameAr },
    { id: 'oldPrice', header: 'السعر القديم', align: 'end', width: '110px',
      cell: ({ row }) => row.oldPriceText == null ? 'أول سعر' : r9Money(row.oldPriceText) },
    { id: 'newPrice', header: 'السعر الجديد', sortable: true, align: 'end', width: '110px',
      cell: ({ row }) => r9Money(row.newPriceText) },
    { id: 'change', header: 'التغيير', sortable: true, align: 'end', width: '110px',
      cell: ({ row }) => row.changeText == null ? '—' : r9Money(row.changeText) },
    { id: 'changePercent', header: 'التغيير %', align: 'end', width: '100px',
      cell: ({ row }) => row.changePercentText == null ? '—' : `${row.changePercentText}%` },
    { id: 'kind', header: 'النوع', width: '190px', cell: ({ row }) => row.priceKindLabelAr },
    { id: 'exactPrice', header: 'السعر الدقيق للوحدة الصغيرة', width: '150px',
      cell: ({ row }) => row.exactPriceText ? <BidiText>{row.exactPriceText}</BidiText> : '—' },
    { id: 'examples', header: 'أمثلة الدفع', width: '170px',
      cell: ({ row }) => row.payableExamplesText ? <BidiText>{row.payableExamplesText}</BidiText> : '—' },
    { id: 'warning', header: 'تنبيه', width: '280px',
      cell: ({ row }) => row.warningAr ?? '—' },
    { id: 'status', header: 'الحالة', width: '90px', cell: ({ row }) => row.statusLabelAr },
    { id: 'effective', header: 'ساري من', sortable: true, width: '150px',
      cell: ({ row }) => r9DateTime(row.effectiveFromUtc, tz) },
    { id: 'actor', header: 'الموظف', width: '140px',
      cell: ({ row }) => row.actorName ?? (data?.includeEmployee ? 'غير مسجل' : r12Masked) },
    { id: 'source', header: 'المصدر', width: '170px', cell: ({ row }) =>
      row.bulkReason ? `${row.sourceLabelAr} · ${row.bulkReason}` : row.sourceLabelAr },
    { id: 'labels', header: 'الليبل (منتظر/اتطبع/اتلغى)', width: '170px',
      cell: ({ row }) => `${r9Number(row.pendingLabels)} / ${r9Number(row.printedLabels)} / ${r9Number(row.cancelledLabels)}` },
  ]
  const columnOptions = columns
    .filter(column => column.id !== 'actor' || canEmployee)
    .map(column => ({ id: column.id, label: String(column.header) }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="products.price-changes" title="تغيرات أسعار الجمهور"
    purpose="كل تغيير سعر جمهور: قديم وجديد وساري من ومين والمصدر. سعر الوحدة الصغيرة المحسوب تلقائيًا دقيق (100 على 3 شرايط = 33.33 / 66.67 / 100 عند الدفع)، والثابت يدويًا ما بيتغيرش مع سعر العلبة وبيظهر تنبيهه."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R12ProductPicker idPrefix="price-changes" filters={filters} update={update} />
      <R11PartyFilters idPrefix="price-changes" filters={filters} update={update}
        canViewSuppliers={false} canViewEmployees={false} showStore={false} showSupplier={false} showUnit />
      <Combobox id="price-changes-kind" className="w-52" label="نوع السعر"
        value={filters.kind ?? null} onChange={value => update({ kind: value ?? undefined })}
        options={[{ value: '', label: 'كل الأنواع' },
          { value: 'Base', label: 'سعر الوحدة الكاملة' },
          { value: 'Derived', label: 'محسوب تلقائيًا' },
          { value: 'ManualFixed', label: 'ثابت يدويًا' }]}
        placeholder="كل الأنواع" searchPlaceholder="ابحث" />
      <Combobox id="price-changes-source" className="w-52" label="المصدر"
        value={filters.source ?? null} onChange={value => update({ source: value ?? undefined })}
        options={[{ value: '', label: 'كل المصادر' },
          { value: 'BulkPrice', label: 'تحديث جماعي' },
          { value: 'SinglePrice', label: 'تعديل سعر فردي' },
          { value: 'Purchase', label: 'من فاتورة شراء' },
          { value: 'DerivedFromBase', label: 'محسوب من سعر الكاملة' },
          { value: 'Unknown', label: 'غير مسجل المصدر' }]}
        placeholder="كل المصادر" searchPlaceholder="ابحث" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="تغيرات أسعار الجمهور"
      period={`${request.from} — ${request.to}`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)}
      note="السعر المحسوب تلقائيًا دقيق، والتقريب عند دفع السطر بس. الثابت يدويًا لا يتغير مع سعر الوحدة الكاملة."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>{r9Number(data.totals.changeCount)} تغيير على {r9Number(data.totals.productCount)} صنف · جماعي {r9Number(data.totals.bulkCount)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل تغيرات الأسعار" message="راجع الفترة والفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R9Kpis items={[
          { label: 'تغيرات مطابقة', value: r9Number(data.totals.changeCount), hint: 'كامل النتائج المطابقة، مش الصفحة' },
          { label: 'أصناف اتغير سعرها', value: r9Number(data.totals.productCount) },
          { label: 'زيادة / نقص / أول سعر', value: `${r9Number(data.totals.increaseCount)} / ${r9Number(data.totals.decreaseCount)} / ${r9Number(data.totals.firstPriceCount)}` },
          { label: 'ليبل منتظر الطباعة', value: r9Number(data.totals.pendingLabels), hint: `اتطبع ${r9Number(data.totals.printedLabels)} · اتلغى ${r9Number(data.totals.cancelledLabels)}` },
        ]} />
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">التغيرات</h2>
              <p className="mt-1 text-xs text-muted-foreground">الأحدث الأول افتراضيًا. امسح باركود في أي وقت يفلتر بالصنف، ودوس على الصنف يفتح ملفه 360.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'effective', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.priceId} emptyTitle="مفيش تغيرات أسعار مطابقة" />
            : <EmptyState title="مفيش تغيرات أسعار مطابقة" description="غيّر الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل تغيرات الأسعار…" description="بنرتب القديم والجديد والمصدر والليبل." />}
  </ReportWorkspace>
}

function shift(date: string, delta: number) {
  const value = new Date(`${date}T00:00:00Z`)
  value.setUTCDate(value.getUTCDate() + delta)
  return value.toISOString().slice(0, 10)
}
