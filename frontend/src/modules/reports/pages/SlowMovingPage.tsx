import { useState } from 'react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useSlowMoving } from '../hooks/use-reports'
import type { SlowMovingItem } from '../types/reports.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { R12ProductPicker } from '../components/ProductsR12Shared'
import { R13Actions, R13StoreFilter, r13Masked, r13Unknown } from '../components/InventoryR13Shared'

const statusLabels: Record<string, string> = {
  NoVerifiedSalesHistory: 'مفيش بيع تشغيلي موثق', SlowMoving: 'مفيش بيع في الفترة', Moving: 'له حركة بيع',
}

export function SlowMovingPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'lastSale', periodDays: 90 })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const request: ReportFilters = { ...filters, periodDays: filters.periodDays ?? 90, search: deferredSearch || undefined }
  const report = useSlowMoving(request)
  const permissions = useCurrentUser().data?.permissions ?? []
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<SlowMovingItem>(request, {
    csv: reportsApi.exportSlowMoving, excel: reportsApi.exportSlowMovingExcel, pdf: reportsApi.exportSlowMovingPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.slowMoving({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<SlowMovingItem>[] = [
    { id: 'product', header: 'الصنف', sortable: true, width: '220px', cell: ({ row }) =>
      <span>{row.productNameAr}{row.itemCode ? <span className="block text-[11px] text-muted-foreground">كود <BidiText>{row.itemCode}</BidiText></span> : null}</span> },
    { id: 'store', header: 'المخزن', width: '130px', cell: ({ row }) => row.storeNameAr },
    { id: 'quantity', header: 'الرصيد القابل للبيع', sortable: true, align: 'end', width: '170px', cell: ({ row }) =>
      <span><BidiText>{row.quantityText ?? r13Unknown}</BidiText> {row.unitNameAr}</span> },
    { id: 'expiry', header: 'أقرب صلاحية', width: '130px', cell: ({ row }) => row.nearestExpiryDate ?? 'غير مثبتة' },
    { id: 'status', header: 'الحالة', width: '180px', cell: ({ row }) => statusLabels[row.activityStatus] ?? row.activityStatus },
    { id: 'lastSale', header: 'آخر بيع مرحل', sortable: true, width: '190px', cell: ({ row }) =>
      row.lastPostedSaleAtUtc
        ? <span>{r9DateTime(row.lastPostedSaleAtUtc, tz)}
            {row.daysSinceLastSale != null ? <span className="block text-[11px] text-muted-foreground">من {r9Number(row.daysSinceLastSale)} يوم</span> : null}</span>
        : 'مفيش بيع موثق' },
    { id: 'lifetimeSales', header: 'سطور بيع موثقة', align: 'end', width: '130px', cell: ({ row }) => r9Number(row.verifiedLifetimeSaleLines) },
    ...(data?.includeCost ? [
      { id: 'costValue', header: 'قيمة تكلفة معروفة', sortable: true, align: 'end' as const, width: '180px', cell: ({ row }: { row: SlowMovingItem }) =>
        <span>{row.knownCostValueText == null ? r13Unknown : r9Money(row.knownCostValueText)}
          {row.costStatusLabelAr ? <span className="block text-[11px] text-muted-foreground">{row.costStatusLabelAr}</span> : null}</span> },
    ] : []),
    { id: 'publicValue', header: 'قيمة بسعر الجمهور الحالي', align: 'end', width: '190px', cell: ({ row }) =>
      row.publicPriceValueText == null ? r13Unknown : r9Money(row.publicPriceValueText) },
    { id: 'actions', header: 'إجراءات', width: '240px', cell: ({ row }) => <R13Actions actions={row.actions} /> },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="inventory.slow-moving" title="الأصناف بطيئة الحركة (الرواكد)"
    purpose="رصيد قابل للبيع من غير بيع مرحل في فترة المراجعة، واللي مفيش له تاريخ بيع تشغيلي موثق منفصل عن الراكد. قيمة التكلفة المعروفة منفصلة عن قيمة سعر الجمهور الحالي، وغير المحسوم مش بصفر. سجلات البيع القديمة مش داخلة في إثبات الحركة."
    filters={filters}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod={false}
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <Combobox id="slow-moving-period" className="w-44" label="فترة المراجعة"
        value={String(request.periodDays)} onChange={value => update({ periodDays: Number(value ?? 90) })}
        options={[30, 60, 90, 180, 365].map(days => ({ value: String(days), label: `آخر ${days} يوم` }))}
        placeholder="آخر 90 يوم" searchPlaceholder="ابحث عن فترة" />
      <R12ProductPicker idPrefix="slow-moving" filters={filters} update={update} />
      <R13StoreFilter idPrefix="slow-moving" filters={filters} update={update} />
      <Combobox id="slow-moving-status" className="w-52" label="الحالة"
        value={filters.status ?? null} onChange={value => update({ status: value ?? undefined })}
        options={[{ value: '', label: 'راكد وبدون تاريخ بيع' },
          { value: 'SlowMoving', label: 'راكد في الفترة بس' },
          { value: 'NoVerifiedSalesHistory', label: 'بدون تاريخ بيع موثق بس' }]}
        placeholder="راكد وبدون تاريخ بيع" searchPlaceholder="ابحث عن حالة" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="الأصناف بطيئة الحركة (الرواكد)"
      period={`آخر ${request.periodDays} يوم حتى ${data.businessDate ?? ''} (${tz ?? 'Africa/Cairo'})`}
      filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="قيمة التكلفة منفصلة عن قيمة سعر الجمهور الحالي، وغير المحسوم لا يُحسب بصفر."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>{r9Number(data.totalCount)} موضع · راكد {r9Number(data.slowMovingCount ?? 0)} · بدون تاريخ بيع موثق {r9Number(data.noVerifiedHistoryCount ?? 0)} · قيمة تكلفة معروفة {data.includeCost ? data.knownCostValueText ?? r13Unknown : r13Masked} · قيمة جمهور معروفة {data.knownPublicPriceValueText ?? r13Unknown}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل الرواكد" message="راجع الفترة والفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R9Kpis items={[
          { label: 'مواضع راكدة أو بدون تاريخ بيع', value: r9Number(data.totalCount), hint: `راكد ${r9Number(data.slowMovingCount ?? 0)} · بدون تاريخ بيع موثق ${r9Number(data.noVerifiedHistoryCount ?? 0)}` },
          { label: 'قيمة تكلفة معروفة', value: data.includeCost ? (data.knownCostValueText == null ? r13Unknown : r9Money(data.knownCostValueText)) : r13Masked,
            hint: data.includeCost ? `مواضع تكلفتها غير محسومة ${r9Number(data.unknownCostCount ?? 0)} ومش بصفر` : 'محتاجة صلاحية تكلفة' },
          { label: 'قيمة بسعر الجمهور الحالي معروفة', value: data.knownPublicPriceValueText == null ? r13Unknown : r9Money(data.knownPublicPriceValueText),
            hint: `مواضع سعرها غير محسوم ${r9Number(data.unknownPublicPriceCount ?? 0)} · أساس مختلف عن التكلفة` },
          { label: 'فترة المراجعة', value: `آخر ${r9Number(data.periodDays)} يوم`, hint: `حتى ${data.businessDate ?? ''} بتاريخ عمل الصيدلية` },
        ]} />
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">أصناف تحتاج مراجعة</h2>
              <p className="mt-1 text-xs text-muted-foreground">الأقدم آخر بيع الأول افتراضيًا، وبدون تاريخ بيع موثق في الأول.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy === 'value' ? 'costValue' : filters.sortBy ?? 'lastSale', direction: filters.sortDirection ?? 'asc' }}
                onSortChange={sort => update({ sortBy: sort.columnId === 'costValue' ? 'value' : sort.columnId, sortDirection: sort.direction })}
                getRowId={row => `${row.productId}-${row.storeId}-${row.unitId}-${row.nearestExpiryDate ?? ''}`} emptyTitle="مفيش رواكد مطابقة" />
            : <EmptyState title="مفيش رواكد مطابقة" description="غيّر فترة المراجعة أو الفلاتر." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل الرواكد…" description="بنراجع آخر بيع مرحل لكل رصيد قابل للبيع." />}
  </ReportWorkspace>
}
