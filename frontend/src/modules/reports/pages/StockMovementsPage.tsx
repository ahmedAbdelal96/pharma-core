import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useStockMovements } from '../hooks/use-reports'
import type { StockMovementRow } from '../types/inventory-r13.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { R11PartyFilters, r11ShiftDate } from '../components/SuppliersR11Shared'
import { R12ProductPicker, R12Chips, R12Section } from '../components/ProductsR12Shared'
import { r13Masked, r13Unknown } from '../components/InventoryR13Shared'

const MOVEMENT_TYPES = [
  { value: 'Opening', label: 'رصيد افتتاحي' }, { value: 'Receipt', label: 'استلام شراء' },
  { value: 'Sale', label: 'بيع' }, { value: 'PurchaseReturn', label: 'مرتجع مشتريات' },
  { value: 'SalesReturn', label: 'مرتجع بيع' }, { value: 'Adjustment', label: 'تسوية / هالك / جرد' },
  { value: 'TransferOut', label: 'تحويل صادر' }, { value: 'TransferIn', label: 'تحويل وارد' },
]

export function StockMovementsPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'occurred' })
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
  const report = useStockMovements(request, Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<StockMovementRow>(request, {
    csv: reportsApi.exportStockMovements, excel: reportsApi.exportStockMovementsExcel, pdf: reportsApi.exportStockMovementsPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.stockMovements({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<StockMovementRow>[] = [
    { id: 'occurred', header: 'وقت الحركة', sortable: true, width: '150px', cell: ({ row }) => r9DateTime(row.effectiveAtUtc, tz) },
    { id: 'product', header: 'الصنف', sortable: true, width: '210px', cell: ({ row }) =>
      <span>{row.productNameAr}{row.itemCode ? <span className="block text-[11px] text-muted-foreground">كود <BidiText>{row.itemCode}</BidiText></span> : null}</span> },
    { id: 'store', header: 'المخزن', width: '130px', cell: ({ row }) => row.storeNameAr },
    { id: 'unit', header: 'وحدة الرصيد', width: '110px', cell: ({ row }) => row.unitNameAr },
    { id: 'expiry', header: 'الصلاحية / التشغيلة', width: '150px', cell: ({ row }) =>
      <span>{row.expiryDate ?? 'غير مثبتة'}{row.batchReference ? <span className="block text-[11px] text-muted-foreground">تشغيلة <BidiText>{row.batchReference}</BidiText></span> : null}</span> },
    { id: 'movementType', header: 'نوع الحركة', width: '170px', cell: ({ row }) =>
      <span>{row.movementTypeLabelAr}
        {row.isReversal ? <span className="ms-1 rounded bg-muted px-1 text-[11px] font-semibold">عكس</span> : null}
        {row.isCountCorrection ? <span className="ms-1 rounded bg-muted px-1 text-[11px] font-semibold">تصحيح جرد</span> : null}
        {row.lossReasonLabelAr ? <span className="block text-[11px] text-muted-foreground">{row.lossReasonLabelAr}</span> : null}</span> },
    { id: 'quantity', header: 'الكمية بوحدة الرصيد', sortable: true, align: 'end', width: '150px', cell: ({ row }) =>
      <span><BidiText>{row.quantityText}</BidiText> {row.unitNameAr}
        {row.requestedQuantityText && row.requestedUnitNameAr && row.requestedUnitId !== row.unitId
          ? <span className="block text-[11px] text-muted-foreground">طلبت <BidiText>{row.requestedQuantityText}</BidiText> {row.requestedUnitNameAr}</span> : null}
        {!row.affectsBalance && row.balanceEffectNoteAr
          ? <span className="block text-[11px] text-muted-foreground">{row.balanceEffectNoteAr}</span> : null}</span> },
    { id: 'runningBalance', header: 'الرصيد الجاري بعد الحركة', align: 'end', width: '170px', cell: ({ row }) =>
      row.runningBalanceText == null ? 'مش داخل الرصيد' : <span><BidiText>{row.runningBalanceText}</BidiText> {row.unitNameAr}</span> },
    ...(data?.includeEmployee ? [
      { id: 'actor', header: 'الموظف', width: '140px', cell: ({ row }: { row: StockMovementRow }) => row.actorName ?? 'غير مسجل' },
    ] : []),
    { id: 'source', header: 'المستند المصدر', width: '190px', cell: ({ row }) =>
      row.sourcePath
        ? <Link to={row.sourcePath} className="font-medium text-primary hover:underline">{row.sourceLabelAr ?? row.sourceDocumentId}</Link>
        : <span>{row.sourceLabelAr ?? row.sourceModule}<span className="block break-all text-[11px] text-muted-foreground"><BidiText>{row.sourceDocumentId}</BidiText></span></span> },
    ...(data?.includeCost ? [
      { id: 'costValue', header: 'قيمة تكلفة معروفة', align: 'end' as const, width: '160px', cell: ({ row }: { row: StockMovementRow }) =>
        <span>{row.knownCostValueText == null ? r13Unknown : r9Money(row.knownCostValueText)}
          {row.costStatusLabelAr ? <span className="block text-[11px] text-muted-foreground">{row.costStatusLabelAr}</span> : null}</span> },
    ] : []),
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="inventory.stock-movements" title="كارت حركة الصنف"
    purpose="حركات مرحلة بس بتاريخ عمل الصيدلية: رصيد أول الفترة + داخل − خارج ± تسوية وعكس = آخر الفترة، والرصيد الجاري محسوب زمنيًا لكل صنف ومخزن ووحدة وصلاحية وتشغيلة لوحده. الوحدات المختلفة ما بتتجمعش، والتحويل للوحدة المرجعية بعبوة معتمدة بس وللمراجعة. مرتجع مش داخل الرصيد القابل للبيع بيظهر بملحوظته ومش بيغير الرصيد الجاري."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R12ProductPicker idPrefix="stock-movements" filters={filters} update={update} />
      <R11PartyFilters idPrefix="stock-movements" filters={filters} update={update}
        canViewSuppliers={false} canViewEmployees={false} showSupplier={false} showUnit />
      <Combobox id="stock-movements-type" className="w-48" label="نوع الحركة"
        value={filters.movementType ?? null} onChange={value => update({ movementType: value ?? undefined })}
        options={[{ value: '', label: 'كل الأنواع' }, ...MOVEMENT_TYPES]}
        placeholder="كل الأنواع" searchPlaceholder="ابحث عن نوع" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="كارت حركة الصنف"
      period={`${request.from} — ${request.to} (${tz ?? 'Africa/Cairo'})`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="حركات مرحلة فقط. الرصيد الجاري لكل موضع ووحدة لوحده، والوحدات المختلفة لا تُجمع."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>{r9Number(data.totals.movementCount)} حركة · {r9Number(data.totals.identityCount)} موضع · صافي بالوحدة: {data.totals.netByUnit.map(x => `${x.quantityText} ${x.unitNameAr}`).join(' · ') || '—'}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل كارت الحركة" message="راجع الفترة والفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R9Kpis items={[
          { label: 'حركات مرحلة مطابقة', value: r9Number(data.totals.movementCount), hint: `${r9Number(data.totals.productCount)} صنف · ${r9Number(data.totals.identityCount)} موضع صلاحية وتشغيلة` },
          { label: 'عكس / تصحيح جرد', value: `${r9Number(data.totals.reversalCount)} / ${r9Number(data.totals.countCorrectionCount)}`, hint: 'العكس حركة جديدة، مش حذف للأصلية' },
          { label: 'مرتجعات مش داخلة الرصيد', value: r9Number(data.totals.nonBalanceReturnCount), hint: 'تظهر بملحوظتها ومش بتغير الرصيد الجاري' },
          { label: 'قيمة تكلفة معروفة للحركات', value: data.includeCost ? (data.totals.knownCostValueText == null ? r13Unknown : r9Money(data.totals.knownCostValueText)) : r13Masked,
            hint: data.includeCost ? `معروفة ${r9Number(data.totals.knownCostCount ?? 0)} · غير محسومة ${r9Number(data.totals.unknownCostCount ?? 0)} ومش بصفر` : 'محتاجة صلاحية تكلفة' },
        ]} />
        <R12Section title="مطابقة كل موضع: أول الفترة + الحركات = آخر الفترة"
          hint="كل موضع بوحدته وصلاحيته وتشغيلته. لو الفترة منتهية النهارده أو بعدها، آخر الفترة لازم يطابق الرصيد الحالي وإلا الفرق غير المفسر ظاهر.">
          <R12Chips items={data.identities.map(identity =>
            <span key={identity.stockIdentityId}>
              {identity.productNameAr} — {identity.storeNameAr} · {identity.unitNameAr}
              {identity.expiryDate ? ` · صلاحية ${identity.expiryDate}` : ' · صلاحية غير مثبتة'}
              {identity.batchReference ? ` · تشغيلة ${identity.batchReference}` : ''}
              {`: أول ${identity.openingText} + داخل ${identity.inText} − خارج ${identity.outText} ± تسوية ${identity.adjustmentNetText} ± عكس ${identity.reversalNetText} = آخر ${identity.closingText}`}
              {identity.currentBalanceText != null
                ? identity.reconcilesToCurrent ? ' · مطابق للحالي' : ` · الحالي ${identity.currentBalanceText} · فرق غير مفسر ${identity.unexplainedDifferenceText ?? r13Unknown}`
                : ''}
              {identity.referenceQuantityText && identity.referenceUnitNameAr
                ? ` · يعادل ${identity.referenceQuantityText} ${identity.referenceUnitNameAr} (${identity.referenceNoteAr ?? 'تحويل عبوة معتمدة للمراجعة'})` : ''}
            </span>)} />
          <p className="text-[11px] text-muted-foreground">داخل وخارج بالنوع: {data.totals.byType.map(x => `${x.movementTypeLabelAr}: داخل ${x.inQuantityText} / خارج ${x.outQuantityText} ${x.unitNameAr} (${r9Number(x.count)})`).join(' · ') || 'مفيش حركات'}</p>
        </R12Section>
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">الحركات</h2>
              <p className="mt-1 text-xs text-muted-foreground">الأحدث الأول افتراضيًا، والرصيد الجاري محسوب بالترتيب الزمني مهما كان ترتيب العرض. دوس على المستند المصدر يفتحه.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'occurred', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.movementId} emptyTitle="مفيش حركات مطابقة" />
            : <EmptyState title="مفيش حركات مطابقة" description="غيّر الفترة أو الفلاتر، أو امسح باركود الصنف." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل كارت الحركة…" description="بنحسب أول الفترة والرصيد الجاري لكل موضع." />}
  </ReportWorkspace>
}
