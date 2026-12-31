import { useState } from 'react'
import { Link } from 'react-router-dom'
import { ArrowUpRight } from 'lucide-react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { usePurchaseOrdersReport } from '../hooks/use-reports'
import type { PurchaseOrderReportRow } from '../types/suppliers-r11.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { R11PartyFilters, r11Masked, r11Percent, r11ShiftDate } from '../components/SuppliersR11Shared'

export function PurchaseOrdersReportPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'created' })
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
  const report = usePurchaseOrdersReport(request, Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canSupplier = permissions.includes('suppliers.view')
  const canBalance = permissions.includes('purchases.financial.view')
  const canCost = permissions.includes('reports.cost.view') || canBalance
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<PurchaseOrderReportRow>(request, {
    csv: reportsApi.exportPurchaseOrdersReport, excel: reportsApi.exportPurchaseOrdersReportExcel, pdf: reportsApi.exportPurchaseOrdersReportPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.purchaseOrdersReport({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId
  const totals = data?.totals

  const columns: ColumnDef<PurchaseOrderReportRow>[] = [
    { id: 'order', header: 'رقم الطلبية', width: '150px', cell: ({ row }) =>
      <Link to={`/purchase-orders/${row.id}`} className="inline-flex items-center gap-1 font-semibold text-primary hover:underline">{row.orderNumber}<ArrowUpRight className="size-3.5" /></Link> },
    { id: 'supplier', header: 'المورد', sortable: true, width: '180px', cell: ({ row }) =>
      row.supplierId
        ? <Link to={`/reports/supplier-statement?supplierId=${row.supplierId}`} className="font-medium text-primary hover:underline">{row.supplierNameAr}</Link>
        : row.supplierNameAr },
    { id: 'store', header: 'المخزن', width: '120px', cell: ({ row }) => row.storeNameAr },
    { id: 'status', header: 'الحالة', width: '130px', cell: ({ row }) => row.statusLabelAr },
    { id: 'created', header: 'اتعملت', sortable: true, width: '150px', cell: ({ row }) => r9DateTime(row.createdAtUtc, tz) },
    { id: 'age', header: 'العمر بالأيام', sortable: true, align: 'end', width: '100px', cell: ({ row }) => r9Number(row.ageDays) },
    { id: 'lines', header: 'السطور', align: 'end', width: '110px', cell: ({ row }) =>
      `${r9Number(row.completedLineCount)} / ${r9Number(row.lineCount)} اكتملت` },
    ...(canCost ? [
      { id: 'expectedValue', header: 'القيمة المتوقعة المعروفة', sortable: true, align: 'end' as const, width: '175px', cell: ({ row }: { row: PurchaseOrderReportRow }) =>
        <span>{r9Money(row.expectedValueKnownText)}{row.expectedUnknownLines > 0
          ? <span className="block text-[11px] text-muted-foreground">+ {r9Number(row.expectedUnknownLines)} سطر متوقعه غير محسوم</span> : null}</span> },
      { id: 'receivedExpectedValue', header: 'قيمة المستلم المتوقعة', align: 'end' as const, width: '160px', cell: ({ row }: { row: PurchaseOrderReportRow }) => r9Money(row.receivedExpectedValueKnownText) },
      { id: 'remainingExpectedValue', header: 'قيمة المتبقي المتوقعة', align: 'end' as const, width: '160px', cell: ({ row }: { row: PurchaseOrderReportRow }) => r9Money(row.remainingExpectedValueKnownText) },
      { id: 'fulfillment', header: 'نسبة التنفيذ بالقيمة المتوقعة %', sortable: true, align: 'end' as const, width: '200px', cell: ({ row }: { row: PurchaseOrderReportRow }) => r11Percent(row.fulfillmentPercentText) },
    ] : []),
    { id: 'lineDetails', header: 'السطور بالوحدة', width: '420px', cell: ({ row }) =>
      <span className="space-y-0.5 text-xs">{row.lines.map(line =>
        <span key={line.id} className="block">{line.productNameAr}: مطلوب {line.orderedText} {line.unitNameAr} · محجوز {line.reservedText} · مستلم {line.receivedText} · متبقي {line.remainingText}
          {canCost && line.expectedValueText != null ? ` · متوقع ${line.expectedValueText} ج.م` : ''}</span>)}</span> },
    { id: 'closeReason', header: 'سبب الإلغاء/القفل الناقص', width: '180px', cell: ({ row }) => row.closeReason ?? '—' },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="purchases.orders" title="طلبيات الشراء وتنفيذ الموردين"
    purpose="طلبيات الفترة بتاريخ إنشائها: مفتوحة وجزئية ومكتملة وملغية ومقفلة ناقصة، بمطلوب ومحجوز ومستلم ومتبقي لكل سطر بوحدته. القيمة المتوقعة من سعر الجمهور والخصم المتوقعين، والسطر اللي ناقصه أي واحد فيهم قيمته غير محسومة ومش صفر."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R11PartyFilters idPrefix="purchase-orders" filters={filters} update={update}
        canViewSuppliers={canSupplier} canViewEmployees={false} />
      <Combobox id="purchase-orders-status" className="w-48" label="حالة الطلبية" value={filters.status ?? null}
        onChange={value => update({ status: value ?? undefined })}
        options={[{ value: '', label: 'كل الحالات' }, { value: 'Draft', label: 'مسودة' },
          { value: 'Open', label: 'مفتوحة' }, { value: 'PartiallyReceived', label: 'استلمت جزئيًا' },
          { value: 'Completed', label: 'اكتملت' }, { value: 'Cancelled', label: 'ملغية' },
          { value: 'ClosedShort', label: 'اتقفلت ناقصة' }]}
        placeholder="كل الحالات" searchPlaceholder="ابحث عن حالة" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="طلبيات الشراء وتنفيذ الموردين"
      period={`${request.from} — ${request.to} بتاريخ إنشاء الطلبية`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="القيمة المتوقعة من سعر الجمهور والخصم المتوقعين؛ السطر الناقص أيًا منهما غير محسوم ومش صفر. الكميات بالوحدة."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>{r9Number(totals!.orderCount)} طلبية · المتوقع المعروف {r9Money(totals!.expectedValueKnownText)} · نسبة التنفيذ {r11Percent(totals!.fulfillmentPercentText)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل تقرير طلبيات الشراء" message="راجع الفترة والفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : totals && data ? <>
        <R9Kpis items={[
          { label: 'طلبيات الفترة', value: r9Number(totals.orderCount), hint: `مسودة ${r9Number(totals.draftCount)} · كامل النتائج المطابقة` },
          { label: 'مفتوحة / جزئية', value: `${r9Number(totals.openCount)} / ${r9Number(totals.partialCount)}`, hint: 'لسه مستنية استلام' },
          { label: 'مكتملة / ملغية / اتقفلت ناقصة', value: `${r9Number(totals.completedCount)} / ${r9Number(totals.cancelledCount)} / ${r9Number(totals.closedShortCount)}`, hint: 'حالات نهائية في الفترة' },
          { label: 'القيمة المتوقعة المعروفة', value: r9Money(totals.expectedValueKnownText), hint: totals.expectedUnknownLines > 0 ? `+ ${r9Number(totals.expectedUnknownLines)} سطر متوقعه غير محسوم` : 'كل السطور محسومة' },
          { label: 'قيمة المستلم المتوقعة', value: r9Money(totals.receivedExpectedValueKnownText), hint: 'بنفس أسعار الطلبية المتوقعة' },
          { label: 'قيمة المتبقي المتوقعة', value: r9Money(totals.remainingExpectedValueKnownText), hint: 'مطلوب ناقص محجوز ومستلم' },
          { label: 'نسبة التنفيذ بالقيمة المتوقعة', value: r11Percent(totals.fulfillmentPercentText), hint: canCost ? 'المستلم المتوقع على المتوقع المعروف' : r11Masked },
          { label: 'موردين في النتائج', value: r9Number(data.bySupplier.length), hint: 'تنفيذ كل مورد تحت' },
        ]} />
        {data.bySupplier.length > 0 && <Card><CardContent className="space-y-2 p-4">
          <h2 className="text-sm font-bold">تنفيذ كل مورد في النتائج المطابقة</h2>
          <div className="flex flex-wrap gap-1.5">{data.bySupplier.map(entry =>
            <span key={entry.supplierId ?? entry.supplierNameAr} className="rounded-md bg-muted/60 px-2 py-1 text-xs tabular-nums">
              {entry.supplierId
                ? <Link to={`/reports/supplier-statement?supplierId=${entry.supplierId}`} className="font-medium text-primary hover:underline">{entry.supplierNameAr}</Link>
                : entry.supplierNameAr}
              {` · ${r9Number(entry.orderCount)} طلبية · تنفيذ ${r11Percent(entry.fulfillmentPercentText)} · متوقع ${entry.expectedValueKnownText ?? r11Masked} ج.م`}
            </span>)}</div>
        </CardContent></Card>}
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">الطلبيات</h2>
              <p className="mt-1 text-xs text-muted-foreground">الإجماليات فوق لكامل النتائج المطابقة، مش الصفحة الحالية. دوس على رقم الطلبية يفتحها.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'created', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.id} emptyTitle="مفيش طلبيات مطابقة" />
            : <EmptyState title="مفيش طلبيات مطابقة" description="غيّر الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل طلبيات الشراء…" description="بنحسب المطلوب والمستلم والمتبقي." />}
  </ReportWorkspace>
}
