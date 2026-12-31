import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useShortagesReport } from '../hooks/use-reports'
import type { ShortageReportRow } from '../types/inventory-r13.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { R11PartyFilters } from '../components/SuppliersR11Shared'
import { R12ProductPicker } from '../components/ProductsR12Shared'
import { R13Actions, r13Masked, r13Unknown } from '../components/InventoryR13Shared'

export function ShortagesReportPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'newest' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const request: ReportFilters = { ...filters, search: deferredSearch || undefined }
  const report = useShortagesReport(request)
  const permissions = useCurrentUser().data?.permissions ?? []
  const canSupplier = permissions.includes('suppliers.view')
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<ShortageReportRow>(request, {
    csv: reportsApi.exportShortages, excel: reportsApi.exportShortagesExcel, pdf: reportsApi.exportShortagesPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.shortagesReport({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<ShortageReportRow>[] = [
    { id: 'product', header: 'الصنف', sortable: true, width: '220px', cell: ({ row }) =>
      <span>{row.productNameAr}
        <span className="block text-[11px] text-muted-foreground">{row.categoryLabelAr}{row.itemCode ? <> · كود <BidiText>{row.itemCode}</BidiText></> : null} · {row.storeNameAr}</span></span> },
    { id: 'unit', header: 'الوحدة', width: '100px', cell: ({ row }) => row.unitNameAr },
    { id: 'sellable', header: 'قابل للبيع دلوقتي', align: 'end', width: '160px', cell: ({ row }) =>
      <span>{row.sellableText == null ? r13Unknown : <><BidiText>{row.sellableText}</BidiText> {row.unitNameAr}</>}
        <span className="block text-[11px] text-muted-foreground">{row.sellableStatusLabelAr}</span></span> },
    { id: 'minimum', header: 'حد أدنى / مستهدف', align: 'end', width: '150px', cell: ({ row }) =>
      row.minimumText == null && row.targetText == null ? 'مش متظبط'
        : <span><BidiText>{row.minimumText ?? '—'}</BidiText> / <BidiText>{row.targetText ?? '—'}</BidiText> {row.unitNameAr}</span> },
    { id: 'manual', header: 'يدوي: مطلوب / باقي', align: 'end', width: '170px', cell: ({ row }) =>
      row.manualRequestedText == null ? '—'
        : <span><BidiText>{row.manualRequestedText}</BidiText> / <BidiText>{row.manualRemainingText ?? r13Unknown}</BidiText> {row.unitNameAr}
          {row.manualSourceLabelAr ? <span className="block text-[11px] text-muted-foreground">{row.manualSourceLabelAr}</span> : null}</span> },
    { id: 'suggested', header: 'مقترح قبل الطلبيات', align: 'end', width: '170px', cell: ({ row }) =>
      <span>{row.suggestedText == null ? r13Unknown : <><BidiText>{row.suggestedText}</BidiText> {row.unitNameAr}</>}
        {row.suggestedBasisLabelAr ? <span className="block text-[11px] text-muted-foreground">{row.suggestedBasisLabelAr}</span> : null}</span> },
    { id: 'onOrder', header: 'بالطلبية: مطلوب/محجوز/مستلم/متبقي', align: 'end', width: '230px', cell: ({ row }) =>
      <span><BidiText>{row.onOrderOrderedText}</BidiText> / <BidiText>{row.onOrderReservedText}</BidiText> / <BidiText>{row.onOrderReceivedText}</BidiText> / <BidiText>{row.onOrderRemainingText}</BidiText> {row.unitNameAr}
        <span className="block text-[11px] text-muted-foreground">{r9Number(row.openOrderCount)} طلبية مفتوحة أو جزئية</span></span> },
    { id: 'suggestedAfterOnOrder', header: 'مقترح بعد خصم المتبقي بالطلبية', sortable: true, align: 'end', width: '210px', cell: ({ row }) =>
      row.suggestedAfterOnOrderText == null ? r13Unknown
        : <span className="font-semibold"><BidiText>{row.suggestedAfterOnOrderText}</BidiText> {row.unitNameAr}</span> },
    { id: 'lastSale', header: 'آخر بيع / آخر شراء مرحل', width: '200px', cell: ({ row }) =>
      <span>{row.lastSaleAtUtc ? r9DateTime(row.lastSaleAtUtc, tz) : 'مفيش بيع مرحل'}
        <span className="block text-[11px] text-muted-foreground">شراء: {row.lastPurchaseAtUtc ? r9DateTime(row.lastPurchaseAtUtc, tz) : 'مفيش شراء مرحل'}</span></span> },
    { id: 'demand', header: 'طلب يومي موثق / تغطية', align: 'end', width: '210px', cell: ({ row }) =>
      <span>{row.demandPerDayText == null ? r13Unknown : <><BidiText>{row.demandPerDayText}</BidiText> {row.unitNameAr}/يوم</>}
        <span className="block text-[11px] text-muted-foreground">
          تغطية {row.coverageDaysText == null ? r13Unknown : `${row.coverageDaysText} يوم`}
          {row.demandBasisLabelAr ? ` · ${row.demandBasisLabelAr}` : ''}</span></span> },
    ...(data?.includeSupplier ? [
      { id: 'supplier', header: 'المورد', width: '180px', cell: ({ row }: { row: ShortageReportRow }) =>
        row.supplierId
          ? <span><Link to={`/reports/supplier-statement?supplierId=${row.supplierId}`} className="font-medium text-primary hover:underline">{row.supplierNameAr}</Link>
            {row.supplierCode ? <span className="block text-[11px] text-muted-foreground">كود <BidiText>{row.supplierCode}</BidiText></span> : null}</span>
          : row.supplierNameAr ?? 'مش معروف' },
    ] : []),
    ...(data?.includeCost ? [
      { id: 'expectedValue', header: 'قيمة طلب متوقعة معروفة', align: 'end' as const, width: '210px', cell: ({ row }: { row: ShortageReportRow }) =>
        <span>{row.expectedOrderValueText == null ? r13Unknown : r9Money(row.expectedOrderValueText)}
          {row.expectedOrderValueStatusLabelAr ? <span className="block text-[11px] text-muted-foreground">{row.expectedOrderValueStatusLabelAr}</span> : null}</span> },
    ] : []),
    { id: 'category', header: 'إجراءات', width: '240px', cell: ({ row }) => <R13Actions actions={row.actions} /> },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="inventory.shortages" title="النواقص واقتراح الطلب"
    purpose="نواقص تلقائية من حد أدنى متظبط بس، ويدوية، وصفر مثبت من غير حد أدنى كاستثناء ظاهر من غير حد مخترع. المقترح بعد خصم المتبقي بالطلبيات المفتوحة عشان ما تطلبش نفس الكمية مرتين. الطلب اليومي متوسط بيع مرحل آخر 90 يوم بعبوة معتمدة بس ومش تنبؤ، وقيمة الطلب المتوقعة بآخر سعر شراء مسجل قبل الخصم والبونص أو غير محسومة ومش بصفر."
    filters={filters}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod={false}
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R12ProductPicker idPrefix="shortages" filters={filters} update={update} />
      <R11PartyFilters idPrefix="shortages" filters={filters} update={update}
        canViewSuppliers={canSupplier} canViewEmployees={false} />
      <Combobox id="shortages-category" className="w-56" label="فئة النقص"
        value={filters.category ?? null} onChange={value => update({ category: value ?? undefined })}
        options={[{ value: '', label: 'كل الفئات' }, { value: 'automatic', label: 'تلقائي تحت الحد الأدنى' },
          { value: 'manual', label: 'يدوي' }, { value: 'zero-without-minimum', label: 'صفر مثبت من غير حد أدنى' },
          { value: 'unknown', label: 'قابل للبيع غير محسوم' }]}
        placeholder="كل الفئات" searchPlaceholder="ابحث عن فئة" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="النواقص واقتراح الطلب"
      period={`كما في ${data.businessDate} (${tz ?? 'Africa/Cairo'})`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="المقترح بعد خصم المتبقي بالطلبيات المفتوحة. الصفر من غير حد أدنى استثناء ظاهر من غير حد مخترع."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>{r9Number(data.totals.rowCount)} صف نقص · قيمة طلب متوقعة معروفة {data.includeCost ? data.totals.knownExpectedOrderValueText ?? r13Unknown : r13Masked} · غير محسومة {r9Number(data.totals.unknownExpectedValueCount)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل النواقص" message="راجع الفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R9Kpis items={[
          { label: 'صفوف نواقص', value: r9Number(data.totals.rowCount), hint: `تلقائي ${r9Number(data.totals.automaticCount)} · يدوي ${r9Number(data.totals.manualCount)}` },
          { label: 'صفر مثبت من غير حد أدنى', value: r9Number(data.totals.zeroWithoutMinimumCount), hint: 'استثناء ظاهر، من غير حد مخترع ومش داخل عدد نواقص اللوحة' },
          { label: 'قابل للبيع غير محسوم / صفر', value: `${r9Number(data.totals.unknownStockCount)} / ${r9Number(data.totals.outOfStockCount)}`, hint: 'غير المحسوم فئة لوحده بره عدد نواقص اللوحة، ومش صفر ومقترحه مش بيتحسب' },
          { label: 'قيمة طلب متوقعة معروفة', value: data.includeCost ? (data.totals.knownExpectedOrderValueText == null ? r13Unknown : r9Money(data.totals.knownExpectedOrderValueText)) : r13Masked,
            hint: `معروفة ${r9Number(data.totals.knownExpectedValueCount)} · غير محسومة ${r9Number(data.totals.unknownExpectedValueCount)} ومش بصفر` },
        ]} />
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">النواقص والمقترح بعد الطلبيات</h2>
              <p className="mt-1 text-xs text-muted-foreground">ترتيب إداري افتراضي: غير المحسوم الأول ثم الصفر ثم الأقدم. «طلبية مجمعة» تفتح نفس تدفق الطلبية الموجود.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy === 'suggested' ? 'suggestedAfterOnOrder' : filters.sortBy ?? 'newest', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId === 'suggestedAfterOnOrder' ? 'suggested' : sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.rowKey} emptyTitle="مفيش نواقص مطابقة" />
            : <EmptyState title="مفيش نواقص مطابقة" description="غيّر الفلاتر أو امسح باركود الصنف." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل النواقص…" description="بنحسب القابل للبيع والمتبقي بالطلبيات." />}
  </ReportWorkspace>
}
