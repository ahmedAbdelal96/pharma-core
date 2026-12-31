import { useState } from 'react'
import { Link } from 'react-router-dom'
import { ArrowUpRight } from 'lucide-react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { usePurchaseReturnsReport } from '../hooks/use-reports'
import type { PurchaseReturnReportRow } from '../types/suppliers-r11.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { R11PartyFilters, r11Qty, r11ShiftDate } from '../components/SuppliersR11Shared'

export function PurchaseReturnsReportPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'posted' })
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
  const report = usePurchaseReturnsReport(request, Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canSupplier = permissions.includes('suppliers.view')
  const canEmployee = permissions.includes('employees.list.view') || permissions.includes('reports.employee.view')
  const canBalance = permissions.includes('purchases.financial.view')
  const canCost = permissions.includes('reports.cost.view') || canBalance
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<PurchaseReturnReportRow>(request, {
    csv: reportsApi.exportPurchaseReturnsReport, excel: reportsApi.exportPurchaseReturnsReportExcel, pdf: reportsApi.exportPurchaseReturnsReportPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.purchaseReturnsReport({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId
  const totals = data?.totals

  const columns: ColumnDef<PurchaseReturnReportRow>[] = [
    { id: 'invoice', header: 'فاتورة الشراء الأصلية', width: '170px', cell: ({ row }) =>
      <Link to={`/purchases/${row.purchaseId}`} className="inline-flex items-center gap-1 font-semibold text-primary hover:underline">فاتورة <BidiText>{row.invoiceNumber}</BidiText><ArrowUpRight className="size-3.5" /></Link> },
    { id: 'supplier', header: 'المورد', sortable: true, width: '180px', cell: ({ row }) =>
      row.supplierId
        ? <Link to={`/reports/supplier-statement?supplierId=${row.supplierId}`} className="font-medium text-primary hover:underline">{row.supplierNameAr}</Link>
        : row.supplierNameAr },
    { id: 'store', header: 'المخزن', width: '120px', cell: ({ row }) => row.storeNameAr },
    { id: 'status', header: 'الحالة', width: '110px', cell: ({ row }) => row.statusLabelAr },
    { id: 'financialStatus', header: 'الحالة المالية', width: '200px', cell: ({ row }) =>
      <span>{row.financialStatusLabelAr}{row.financialUnresolved
        ? <span className="block text-[11px] font-semibold text-destructive">ماليتها غير محسومة</span> : null}</span> },
    { id: 'posted', header: 'اترحل', sortable: true, width: '150px', cell: ({ row }) => r9DateTime(row.postedAtUtc ?? row.createdAtUtc, tz) },
    ...(canEmployee ? [{ id: 'employee', header: 'الموظف', width: '130px', cell: ({ row }: { row: PurchaseReturnReportRow }) => row.employeeName ?? '—' }] : []),
    { id: 'reason', header: 'سبب المرتجع', width: '180px', cell: ({ row }) => row.reason ?? '—' },
    { id: 'quantities', header: 'كمية المرتجع بالوحدة', width: '190px', cell: ({ row }) => r11Qty(row.quantities) },
    ...(canCost ? [{ id: 'costRelieved', header: 'تكلفة مخزون اتحررت معروفة', sortable: true, align: 'end' as const, width: '190px', cell: ({ row }: { row: PurchaseReturnReportRow }) =>
      <span>{r9Money(row.costRelievedKnownText)}{row.costUnknownLines > 0
        ? <span className="block text-[11px] text-muted-foreground">+ {r9Number(row.costUnknownLines)} سطر تكلفته غير محسومة</span> : null}</span> }] : []),
    ...(canBalance ? [
      { id: 'credit', header: 'رصيد دائن للمورد', sortable: true, align: 'end' as const, width: '150px', cell: ({ row }: { row: PurchaseReturnReportRow }) => r9Money(row.supplierCreditText) },
      { id: 'cashRefund', header: 'رد نقدي موزع على المرتجع FIFO', align: 'end' as const, width: '200px', cell: ({ row }: { row: PurchaseReturnReportRow }) => r9Money(row.attributedCashRefundText) },
    ] : []),
    { id: 'originalTerms', header: 'شروط الشراء الأصلية', width: '380px', cell: ({ row }) =>
      <span className="space-y-0.5 text-xs">{row.lines.map(line =>
        <span key={line.id} className="block">{line.productNameAr}: {line.quantityText} {line.unitNameAr}
          {canCost ? ` · جمهور ${line.originalPublicPriceText ?? 'غير محسوم'} · خصم ${line.originalDiscountPercentText ?? 'غير محسوم'}% · تكلفة وحدة ${line.originalUnitCostText ?? 'غير محسومة'} · بونص أصلي ${line.originalBonusQuantityText ?? '0'}` : ''}</span>)}</span> },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="purchases.returns" title="مرتجعات المشتريات"
    purpose="مرتجعات الفترة بتاريخ ترحيلها وبشروط الشراء الأصلية. تكلفة المخزون اللي اتحررت رقم، والرصيد الدائن للمورد رقم تاني، والرد النقدي الموزع على المرتجع بترتيب الأقدم FIFO رقم تالت — لأن الرد مش مربوط بمستند مرتجع بعينه. المرتجع اللي ماليته غير محسومة ظاهر بعلامته."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R11PartyFilters idPrefix="purchase-returns" filters={filters} update={update}
        canViewSuppliers={canSupplier} canViewEmployees={false} showProduct />
      <Combobox id="purchase-returns-status" className="w-48" label="حالة المرتجع" value={filters.status ?? null}
        onChange={value => update({ status: value ?? undefined })}
        options={[{ value: '', label: 'المرحلة بس (الافتراضي)' }, { value: 'Posted', label: 'مرحلة' },
          { value: 'all', label: 'كل الحالات' }]}
        placeholder="المرحلة بس" searchPlaceholder="ابحث عن حالة" />
      <Combobox id="purchase-returns-financial" className="w-56" label="الحالة المالية" value={filters.financialState ?? null}
        onChange={value => update({ financialState: value ?? undefined })}
        options={[{ value: '', label: 'كل الحالات المالية' }, { value: 'unresolved', label: 'ماليتها غير محسومة بس' },
          { value: 'resolved', label: 'رصيدها الدائن اترحل بس' }]}
        placeholder="كل الحالات المالية" searchPlaceholder="ابحث عن حالة مالية" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="مرتجعات المشتريات"
      period={`${request.from} — ${request.to} بتاريخ ترحيل المرتجع`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="تكلفة المخزون المتحررة غير الرصيد الدائن للمورد غير الرد النقدي الموزع FIFO. الشروط هي شروط الشراء الأصلية."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>{r9Number(totals!.returnCount)} مرتجع · رصيد دائن للمورد {r9Money(totals!.supplierCreditText)} · رد نقدي موزع FIFO {r9Money(totals!.attributedCashRefundText)} · تكلفة اتحررت معروفة {r9Money(totals!.costRelievedKnownText)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل مرتجعات المشتريات" message="راجع الفترة والفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : totals && data ? <>
        <R9Kpis items={[
          { label: 'مرتجعات الفترة', value: r9Number(totals.returnCount), hint: `منها مرحلة ${r9Number(totals.postedCount)} · كامل النتائج المطابقة` },
          { label: 'ماليتها غير محسومة', value: r9Number(totals.unresolvedCount), hint: 'رصيدها الدائن لسه ما اترحلش أو محتاج مراجعة' },
          { label: 'كمية المرتجع بالوحدة', value: r11Qty(totals.quantities), hint: 'مش بتتجمع عبر وحدات مختلفة' },
          { label: 'تكلفة مخزون اتحررت معروفة', value: r9Money(totals.costRelievedKnownText), hint: totals.costUnknownLines > 0 ? `+ ${r9Number(totals.costUnknownLines)} سطر تكلفته غير محسومة` : 'كل السطور محسومة' },
          { label: 'رصيد دائن للمورد', value: r9Money(totals.supplierCreditText), hint: 'بيقلل علينا أو يزود لنا عند المورد' },
          { label: 'رد نقدي موزع على المرتجعات FIFO', value: r9Money(totals.attributedCashRefundText), hint: 'الرد مش مربوط بمرتجع بعينه فبيتوزع الأقدم الأول' },
        ]} />
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">المرتجعات</h2>
              <p className="mt-1 text-xs text-muted-foreground">الإجماليات فوق لكامل النتائج المطابقة، مش الصفحة الحالية. دوس على الفاتورة الأصلية يفتحها.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'posted', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.id} emptyTitle="مفيش مرتجعات مطابقة" />
            : <EmptyState title="مفيش مرتجعات مطابقة" description="غيّر الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل مرتجعات المشتريات…" description="بنحسب الرصيد الدائن والتكلفة والردود." />}
  </ReportWorkspace>
}
