import { useState } from 'react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useInventoryLosses } from '../hooks/use-reports'
import type { InventoryLossItem } from '../types/reports.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { R11PartyFilters, r11ShiftDate } from '../components/SuppliersR11Shared'
import { R12ProductPicker, R12Chips, R12Section } from '../components/ProductsR12Shared'
import { R13Actions, r13Unknown } from '../components/InventoryR13Shared'
import { formatExactQuantity } from '../utils/exact-quantity-display'

const REASONS = [
  { value: 'ExpiryWriteOff', label: 'منتهي الصلاحية' }, { value: 'DamageWriteOff', label: 'تالف' },
  { value: 'DestructionWriteOff', label: 'إتلاف' }, { value: 'ShortageWriteOff', label: 'عجز' },
  { value: 'OtherAuthorizedLoss', label: 'هالك معتمد آخر' },
]

export function InventoryLossesPage() {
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
  const report = useInventoryLosses(request, Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<InventoryLossItem>(request, {
    csv: reportsApi.exportInventoryLosses, excel: reportsApi.exportInventoryLossesXlsx, pdf: reportsApi.exportInventoryLossesPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.inventoryLosses({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<InventoryLossItem>[] = [
    { id: 'occurred', header: 'وقت الحركة', sortable: true, width: '150px', cell: ({ row }) => r9DateTime(row.effectiveAtUtc, tz) },
    { id: 'product', header: 'الصنف', sortable: true, width: '210px', cell: ({ row }) => row.productNameAr },
    { id: 'store', header: 'المخزن', width: '130px', cell: ({ row }) => row.storeNameAr },
    { id: 'quantity', header: 'الكمية المسحوبة', align: 'end', width: '160px', cell: ({ row }) =>
      <span><BidiText>{formatExactQuantity(row.quantityNumerator, row.quantityDenominator) ?? `${row.quantityNumerator}/${row.quantityDenominator}`}</BidiText> {row.unitNameAr}</span> },
    { id: 'expiry', header: 'الصلاحية / التشغيلة', width: '150px', cell: ({ row }) =>
      <span>{row.expiryDate ?? 'غير مثبتة'}{row.batchReference ? <span className="block text-[11px] text-muted-foreground">تشغيلة <BidiText>{row.batchReference}</BidiText></span> : null}</span> },
    { id: 'reason', header: 'سبب الهالك', width: '150px', cell: ({ row }) => row.reasonLabelAr ?? row.reason },
    { id: 'costValue', header: 'قيمة تكلفة معروفة', sortable: true, align: 'end', width: '180px', cell: ({ row }) =>
      <span>{row.knownLossValueText == null ? r13Unknown : r9Money(row.knownLossValueText)}
        <span className="block text-[11px] text-muted-foreground">{row.costStatus === 'VerifiedZero' ? 'صفر تكلفة مؤكد' : row.costStatus === 'Partial' ? 'جزئية' : row.costStatus === 'Verified' ? 'معروفة' : 'غير محسومة'}</span></span> },
    ...(data?.includeEmployee ? [
      { id: 'actor', header: 'الموظف', width: '140px', cell: ({ row }: { row: InventoryLossItem }) => row.actorName ?? 'غير مسجل' },
    ] : []),
    { id: 'source', header: 'مرجع الحركة وإجراءات', width: '260px', cell: ({ row }) =>
      <span><BidiText>{row.sourceDocumentId}</BidiText>
        <span className="mt-1 block"><R13Actions actions={row.actions} /></span></span> },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="inventory.losses" title="هالك المخزون"
    purpose="حركات هالك مرحلة معتمدة بس حسب سببها، وقيمتها المعروفة من دليل التكلفة. تصحيحات الجرد منفصلة تمامًا ومش هالك، والتكلفة غير المحسومة مش بصفر."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R12ProductPicker idPrefix="inventory-losses" filters={filters} update={update} />
      <R11PartyFilters idPrefix="inventory-losses" filters={filters} update={update}
        canViewSuppliers={false} canViewEmployees={false} showSupplier={false} />
      <Combobox id="inventory-losses-reason" className="w-48" label="سبب الهالك"
        value={filters.reason ?? null} onChange={value => update({ reason: value ?? undefined })}
        options={[{ value: '', label: 'كل الأسباب' }, ...REASONS]}
        placeholder="كل الأسباب" searchPlaceholder="ابحث عن سبب" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="هالك المخزون"
      period={`${request.from} — ${request.to} (${tz ?? 'Africa/Cairo'})`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="تصحيحات الجرد منفصلة ومش هالك. التكلفة غير المحسومة لا تُحسب بصفر."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>{r9Number(data.totalCount)} حركة هالك · قيمة معروفة {data.knownLossValueText} ج.م · غير محسومة {r9Number(data.unknownCostCount)} · تصحيحات جرد منفصلة {r9Number(data.countCorrectionCount ?? 0)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل الهالك" message="راجع الفترة والفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R9Kpis items={[
          { label: 'حركات هالك مطابقة', value: r9Number(data.totalCount), hint: 'كامل الفلتر، مش الصفحة' },
          { label: 'قيمة تكلفة هالك معروفة', value: r9Money(data.knownLossValueText), hint: `معروفة ${r9Number(data.knownCostCount)} · غير محسومة ${r9Number(data.unknownCostCount)} ومش بصفر` },
          { label: 'تصحيحات جرد (مش هالك)', value: r9Number(data.countCorrectionCount ?? 0),
            hint: `قيمة معروفة ${data.countCorrectionKnownValueText ?? r13Unknown} ج.م · غير محسومة ${r9Number(data.countCorrectionUnknownCount ?? 0)}` },
          { label: 'أسباب الهالك', value: r9Number(data.byReason?.length ?? 0), hint: 'تفصيلها تحت بنفس أرقام التقرير' },
        ]} />
        <R12Section title="الهالك حسب السبب" hint="نفس تعريف حركات الهالك المرحلة، وتصحيحات الجرد بره الإجمالي.">
          <R12Chips items={(data.byReason ?? []).map(reason =>
            <span key={reason.reason}>{reason.reasonLabelAr}: {r9Number(reason.count)} حركة · قيمة معروفة {reason.knownLossValueText} ج.م · غير محسومة {r9Number(reason.unknownCostCount)}</span>)} />
        </R12Section>
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">حركات الهالك</h2>
              <p className="mt-1 text-xs text-muted-foreground">الأحدث الأول افتراضيًا.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'occurred', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId === 'costValue' ? 'value' : sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.movementId} emptyTitle="مفيش حركات هالك مطابقة" />
            : <EmptyState title="مفيش حركات هالك في الفترة" description="لما تسجل حركة هالك معتمدة هتظهر هنا بسببها ومرجعها." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل الهالك…" description="بنراجع حركات الهالك المرحلة حسب السبب." />}
  </ReportWorkspace>
}
