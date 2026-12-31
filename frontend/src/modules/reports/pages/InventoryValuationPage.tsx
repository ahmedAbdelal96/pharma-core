import { useState } from 'react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Input, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useInventoryValuation } from '../hooks/use-reports'
import type { InventoryValuationLayer } from '../types/reports.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { R12ProductPicker } from '../components/ProductsR12Shared'
import { R13Actions, R13StoreFilter, r13Unknown } from '../components/InventoryR13Shared'
import { formatExactQuantity } from '../utils/exact-quantity-display'
import { inventoryValuationSummary } from '../utils/inventory-valuation-state'

const COST_STATUSES = [
  { value: 'Verified', label: 'تكلفة معروفة' }, { value: 'VerifiedZero', label: 'صفر تكلفة مؤكد' },
  { value: 'Partial', label: 'تكلفة جزئية' }, { value: 'Unknown', label: 'تكلفة غير محسومة' },
  { value: 'Unavailable', label: 'التكلفة غير متاحة' },
]
const costLabel = (status: string) =>
  COST_STATUSES.find(x => x.value === status)?.label ?? 'غير معروفة'

export function InventoryValuationPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'effective' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const request: ReportFilters = { ...filters, search: deferredSearch || undefined }
  const report = useInventoryValuation(request)
  const permissions = useCurrentUser().data?.permissions ?? []
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<InventoryValuationLayer>(request, {
    csv: reportsApi.exportInventoryValuation, excel: reportsApi.exportInventoryValuationXlsx, pdf: reportsApi.exportInventoryValuationPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.inventoryValuation({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const summary = inventoryValuationSummary(data)
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId
  const isHistorical = Boolean(filters.asOfBusinessDate)

  const columns: ColumnDef<InventoryValuationLayer>[] = [
    { id: 'product', header: 'الصنف', sortable: true, width: '220px', cell: ({ row }) => row.productNameAr },
    { id: 'store', header: 'المخزن', width: '130px', cell: ({ row }) => row.storeNameAr },
    { id: 'quantity', header: 'الرصيد المتبقي', align: 'end', width: '170px', cell: ({ row }) =>
      <span><BidiText>{formatExactQuantity(row.remainingQuantityNumerator, row.remainingQuantityDenominator) ?? `${row.remainingQuantityNumerator}/${row.remainingQuantityDenominator}`}</BidiText> {row.unitNameAr}</span> },
    { id: 'expiry', header: 'الصلاحية / التشغيلة', sortable: true, width: '160px', cell: ({ row }) =>
      <span>{row.expiryDate ?? 'غير محددة'}{row.batchReference ? <span className="block text-[11px] text-muted-foreground">تشغيلة <BidiText>{row.batchReference}</BidiText></span> : null}</span> },
    { id: 'costStatus', header: 'حالة التكلفة', width: '150px', cell: ({ row }) => costLabel(row.costStatus) },
    { id: 'value', header: 'قيمة تكلفة متبقية معروفة', sortable: true, align: 'end', width: '200px', cell: ({ row }) =>
      row.remainingValueText == null ? r13Unknown : r9Money(row.remainingValueText) },
    { id: 'publicValue', header: 'قيمة بسعر الجمهور الحالي', align: 'end', width: '200px', cell: ({ row }) =>
      isHistorical ? 'غير منسوبة لتاريخ سابق'
        : row.publicPriceValueText == null ? r13Unknown : r9Money(row.publicPriceValueText) },
    { id: 'sellable', header: 'أهلية البيع', width: '170px', cell: ({ row }) =>
      row.sellable == null ? 'غير متاحة تاريخيًا' : row.sellable ? 'قابل للبيع حاليًا' : 'غير قابل للبيع حاليًا' },
    { id: 'source', header: 'مرجع الطبقة وإجراءات', width: '260px', cell: ({ row }) =>
      <span><BidiText>{row.sourceDocumentId}</BidiText>
        <span className="mt-1 block"><R13Actions actions={row.actions} /></span></span> },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="inventory.valuation"
    title={isHistorical ? 'تقييم المخزون بتاريخ سابق' : 'تقييم المخزون الحالي'}
    purpose="قيمة طبقات التكلفة المتبقية المعروفة، وقيمة القابل للبيع منها، وقيمة سعر الجمهور الحالي منفصلة تمامًا عن التكلفة. التكلفة أو السعر غير المحسوم مش بصفر، وسعر الجمهور الحالي ما بيتنسبش لتاريخ سابق."
    filters={filters}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod={false}
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R12ProductPicker idPrefix="inventory-valuation" filters={filters} update={update} />
      <R13StoreFilter idPrefix="inventory-valuation" filters={filters} update={update} />
      <Combobox id="inventory-valuation-status" className="w-48" label="حالة التكلفة"
        value={filters.costStatus ?? null} onChange={value => update({ costStatus: value ?? undefined })}
        options={[{ value: '', label: 'كل الحالات' }, ...COST_STATUSES]}
        placeholder="كل الحالات" searchPlaceholder="ابحث عن حالة" />
      <label className="grid w-44 gap-1 text-xs font-medium" htmlFor="valuation-as-of">تقييم حتى تاريخ
        <Input id="valuation-as-of" type="date" value={filters.asOfBusinessDate ?? ''}
          onChange={event => update({ asOfBusinessDate: event.target.value || undefined })} />
      </label>
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument
      title={isHistorical ? 'تقييم المخزون بتاريخ سابق' : 'تقييم المخزون الحالي'}
      period={`حتى ${data.asOfBusinessDate} (${tz ?? 'Africa/Cairo'})`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note={data.historicalValuationStatus}
      columns={displayedColumns} rows={output.printRows}
      totals={<span>قيمة تكلفة معروفة {data.knownValueText} ج.م · قابلة للبيع معروفة {data.knownSellableValueText ?? r13Unknown} · قيمة جمهور حالي معروفة {isHistorical ? 'غير منسوبة لتاريخ سابق' : data.knownPublicPriceValueText ?? r13Unknown}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل التقييم" message="راجع الفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R9Kpis items={[
          { label: 'قيمة تكلفة متبقية معروفة', value: r9Money(data.knownValueText),
            hint: `طبقات معروفة ${r9Number(data.knownLayerCount)} · جزئية/غير محسومة ${r9Number(data.unknownLayerCount)} ومش بصفر` },
          { label: 'قيمة تكلفة قابلة للبيع معروفة', value: data.knownSellableValueText == null ? r13Unknown : r9Money(data.knownSellableValueText),
            hint: 'جزء من قيمة التكلفة المعروفة بأهلية بيع حالية' },
          { label: 'قيمة بسعر الجمهور الحالي معروفة', value: isHistorical ? 'غير منسوبة لتاريخ سابق'
              : data.knownPublicPriceValueText == null ? r13Unknown : r9Money(data.knownPublicPriceValueText),
            hint: isHistorical ? 'سعر النهارده مش سعر التاريخ السابق'
              : `طبقات سعرها غير محسوم ${r9Number(data.unknownPublicPriceLayerCount ?? 0)} · أساس مختلف عن التكلفة` },
          { label: 'طبقات مطابقة', value: r9Number(data.totalCount), hint: `حتى ${data.asOfBusinessDate} بتاريخ عمل الصيدلية` },
        ]} />
        <p className="text-xs text-warning-foreground">{data.historicalValuationStatus}</p>
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">طبقات التكلفة المتبقية</h2>
              <p className="mt-1 text-xs text-muted-foreground">الأحدث الأول افتراضيًا. كل صف طبقة ووحدة وصلاحية محددة.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'effective', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.costLayerId}
                emptyTitle={isHistorical && summary?.available !== true ? 'التقييم غير متاح لهذا التاريخ' : 'مفيش طبقات تكلفة مطابقة'} />
            : <EmptyState title={isHistorical && summary?.available !== true ? 'التقييم غير متاح لهذا التاريخ' : 'مفيش طبقات تكلفة مطابقة'}
                description={isHistorical && summary?.available !== true ? data.historicalValuationStatus : 'غيّر الفلاتر أو امسح باركود الصنف.'} />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل التقييم…" description="بنراجع طبقات التكلفة المتبقية وقيمة سعر الجمهور." />}
  </ReportWorkspace>
}
