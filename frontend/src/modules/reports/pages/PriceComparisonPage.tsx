import { useState } from 'react'
import { Link } from 'react-router-dom'
import { ArrowUpRight } from 'lucide-react'
import { Card, CardContent, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { usePriceComparison } from '../hooks/use-reports'
import type { PriceComparisonRow } from '../types/suppliers-r11.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { R11PartyFilters, r11Masked, r11Percent, r11ShiftDate } from '../components/SuppliersR11Shared'

export function PriceComparisonPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'invoiceDate' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const businessDate = pharmacyTime.data?.businessDate ?? ''
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const request: ReportFilters = {
    ...filters,
    from: filters.from ?? (businessDate ? r11ShiftDate(businessDate, -89) : undefined),
    to: filters.to ?? (businessDate || undefined),
    search: deferredSearch || undefined,
  }
  const report = usePriceComparison(request, Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canSupplier = permissions.includes('suppliers.view')
  const canBalance = permissions.includes('purchases.financial.view')
  const canCost = permissions.includes('reports.cost.view') || canBalance
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<PriceComparisonRow>(request, {
    csv: reportsApi.exportPriceComparison, excel: reportsApi.exportPriceComparisonExcel, pdf: reportsApi.exportPriceComparisonPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.priceComparison({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<PriceComparisonRow>[] = [
    { id: 'product', header: 'الصنف', sortable: true, width: '210px', cell: ({ row }) =>
      <span>{row.productNameAr}
        {row.isLastForGroup ? <span className="ms-1 rounded bg-muted px-1 text-[11px] font-semibold">آخر سعر</span> : null}
        {row.isBestForGroup ? <span className="ms-1 rounded bg-muted px-1 text-[11px] font-semibold">أحسن تكلفة فعلية</span> : null}</span> },
    { id: 'unit', header: 'الوحدة', width: '100px', cell: ({ row }) => row.unitNameAr },
    { id: 'packaging', header: 'إصدار العبوة', width: '120px', cell: ({ row }) =>
      row.packagingVersionNumber == null ? 'بدون عبوة موثقة' : `إصدار ${r9Number(row.packagingVersionNumber)}` },
    { id: 'supplier', header: 'المورد', sortable: true, width: '180px', cell: ({ row }) =>
      row.supplierId
        ? <Link to={`/reports/supplier-statement?supplierId=${row.supplierId}`} className="font-medium text-primary hover:underline">{row.supplierNameAr}</Link>
        : row.supplierNameAr },
    { id: 'invoice', header: 'الفاتورة', width: '140px', cell: ({ row }) =>
      <Link to={`/purchases/${row.purchaseId}`} className="inline-flex items-center gap-1 font-semibold text-primary hover:underline"><BidiText>{row.invoiceNumber}</BidiText><ArrowUpRight className="size-3.5" /></Link> },
    { id: 'invoiceDate', header: 'تاريخ الفاتورة', sortable: true, width: '120px', cell: ({ row }) => row.invoiceDate },
    { id: 'quantity', header: 'كمية مدفوعة', align: 'end', width: '110px', cell: ({ row }) => <BidiText>{row.quantityText}</BidiText> },
    { id: 'bonus', header: 'بونص', align: 'end', width: '110px', cell: ({ row }) =>
      <span><BidiText>{row.bonusQuantityText}</BidiText>
        {canCost && row.bonusPercentText != null
          ? <span className="block text-[11px] text-muted-foreground">{r11Percent(row.bonusPercentText)} من المدفوع</span> : null}</span> },
    ...(canCost ? [
      { id: 'publicPrice', header: 'سعر الجمهور', sortable: true, align: 'end' as const, width: '120px', cell: ({ row }: { row: PriceComparisonRow }) => r9Money(row.publicPriceText) },
      { id: 'discountPercent', header: 'خصم %', sortable: true, align: 'end' as const, width: '100px', cell: ({ row }: { row: PriceComparisonRow }) => r11Percent(row.discountPercentText) },
      { id: 'discountAmount', header: 'خصم الوحدة', align: 'end' as const, width: '110px', cell: ({ row }: { row: PriceComparisonRow }) => r9Money(row.discountAmountPerUnitText) },
      { id: 'netUnitCost', header: 'تكلفة الوحدة الصافية', align: 'end' as const, width: '150px', cell: ({ row }: { row: PriceComparisonRow }) => r9Money(row.netUnitCostText) },
      { id: 'effectiveCost', header: 'التكلفة الفعلية للوحدة شامل البونص والمصاريف', sortable: true, align: 'end' as const, width: '230px', cell: ({ row }: { row: PriceComparisonRow }) => r9Money(row.effectiveUnitCostText) },
      { id: 'bonusPercent', header: 'بونص % من المدفوع', align: 'end' as const, width: '140px', cell: ({ row }: { row: PriceComparisonRow }) => r11Percent(row.bonusPercentText) },
      { id: 'supplierLastTerms', header: 'آخر شروط مسجلة عند المورد', width: '240px', cell: ({ row }: { row: PriceComparisonRow }) =>
        <span className="text-xs">جمهور {row.supplierLastPublicPriceText ?? 'غير محسوم'} · خصم {r11Percent(row.supplierLastDiscountPercentText)} · شراء {row.supplierLastBuyPriceText ?? 'غير محسوم'}
          <span className="block text-[11px] text-muted-foreground">ذاكرة مورد وصنف من غير وحدة موثقة، مش مقارنة وحدة بوحدة</span></span> },
    ] : []),
    { id: 'lastBest', header: 'آخر/أحسن للمجموعة', width: '150px', cell: ({ row }) =>
      row.isLastForGroup && row.isBestForGroup ? 'آخر سعر وأحسن تكلفة'
        : row.isLastForGroup ? 'آخر سعر'
        : row.isBestForGroup ? 'أحسن تكلفة فعلية' : '—' },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="purchases.price-comparison" title="مقارنة أسعار وخصومات الموردين"
    purpose="سطور شراء مرحلة بتاريخ فاتورة المورد، والمقارنة داخل نفس الصنف والوحدة والعبوة بس — مفيش مقارنة علبة بشريط. التكلفة الفعلية للوحدة شاملة البونص وخصم ومصاريف الفاتورة الموزعة. آخر شروط عند المورد ذاكرة مورد وصنف من غير وحدة موثقة، فمش دليل سعر وحدة بعينها."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R11PartyFilters idPrefix="price-comparison" filters={filters} update={update}
        canViewSuppliers={canSupplier} canViewEmployees={false} showStore={false} showProduct showUnit />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="مقارنة أسعار وخصومات الموردين"
      period={`${request.from} — ${request.to} بتاريخ فاتورة المورد`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="المقارنة داخل نفس الصنف والوحدة والعبوة فقط. التكلفة الفعلية شاملة البونص وخصم ومصاريف الفاتورة الموزعة."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>{r9Number(data.groupCount)} مجموعة صنف ووحدة وعبوة · سطور سعرها غير محسوم {r9Number(data.unknownPriceLines)} · سطور خصمها غير محسوم {r9Number(data.unknownDiscountLines)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل مقارنة الأسعار" message="راجع الفترة والفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R9Kpis items={[
          { label: 'مجموعات صنف ووحدة وعبوة', value: r9Number(data.groupCount), hint: 'كل مجموعة مقارنة لوحدها' },
          { label: 'سطور شراء مطابقة', value: r9Number(data.totalCount), hint: 'كامل النتائج المطابقة، مش الصفحة' },
          { label: 'سطور سعر جمهورها غير محسوم', value: r9Number(data.unknownPriceLines), hint: 'مش صفر ومش بتتحسب في الخصم' },
          { label: 'سطور خصمها غير محسوم', value: r9Number(data.unknownDiscountLines), hint: 'مش صفر' },
        ]} />
        {data.groups.length > 0 && <Card><CardContent className="space-y-2 p-4">
          <h2 className="text-sm font-bold">آخر وأحسن تكلفة فعلية لكل مجموعة{data.groupCount > data.groups.length ? ` (أول ${r9Number(data.groups.length)} من ${r9Number(data.groupCount)} مجموعة — ضيّق بالصنف أو الوحدة لباقيهم)` : ''}</h2>
          <div className="flex flex-wrap gap-1.5">{data.groups.map(group =>
            <span key={`${group.productId}|${group.unitId}|${group.packagingDefinitionId ?? ''}|${group.packagingVersionNumber ?? ''}`}
              className="rounded-md bg-muted/60 px-2 py-1 text-xs tabular-nums">
              {group.productNameAr} — {group.unitNameAr}
              {group.packagingVersionNumber != null ? ` · عبوة إصدار ${r9Number(group.packagingVersionNumber)}` : ' · بدون عبوة موثقة'}
              {` · آخر ${group.lastEffectiveUnitCostText ?? r11Masked} ج.م${group.lastSupplierNameAr ? ` عند ${group.lastSupplierNameAr}` : ''} (${group.lastInvoiceDate ?? '—'})`}
              {` · أحسن ${group.bestEffectiveUnitCostText ?? r11Masked} ج.م${group.bestSupplierNameAr ? ` عند ${group.bestSupplierNameAr}` : ''} (${group.bestInvoiceDate ?? '—'})`}
              {` · ${r9Number(group.supplierCount)} مورد`}
            </span>)}</div>
        </CardContent></Card>}
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">سطور الشراء</h2>
              <p className="mt-1 text-xs text-muted-foreground">الأحدث الأول افتراضيًا. دوس على رقم الفاتورة يفتحها، وعلى المورد يفتح كشف حسابه.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'invoiceDate', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.purchaseLineId} emptyTitle="مفيش سطور شراء مطابقة" />
            : <EmptyState title="مفيش سطور شراء مطابقة" description="غيّر الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل مقارنة الأسعار…" description="بنرتب آخر وأحسن تكلفة فعلية لكل مجموعة." />}
  </ReportWorkspace>
}
