import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Button, Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useSalesReturns } from '../hooks/use-reports'
import type { SalesReturnRow } from '../types/sales-r9.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { PAYMENT_METHOD_OPTIONS, R9Kpis, R9PartyFilters, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'

const shiftDate = (date: string, delta: number) => { const value = new Date(`${date}T00:00:00Z`); value.setUTCDate(value.getUTCDate() + delta); return value.toISOString().slice(0, 10) }

export function SalesReturnsPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'createdAtUtc' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const businessDate = pharmacyTime.data?.businessDate ?? ''
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const [expandedId, setExpandedId] = useState<string | null>(null)
  const request: ReportFilters = {
    ...filters,
    from: filters.from ?? (businessDate ? shiftDate(businessDate, -29) : undefined),
    to: filters.to ?? (businessDate || undefined),
    search: deferredSearch || undefined,
  }
  const report = useSalesReturns(request, Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canViewCustomers = permissions.includes('customers.view')
  const canViewEmployees = permissions.includes('employees.list.view') || permissions.includes('reports.employee.view')
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const canViewFinancial = permissions.includes('reports.financial.view')
  const canViewCost = permissions.includes('reports.cost.view')
  const output = useR9Output<SalesReturnRow>(request, {
    csv: reportsApi.exportSalesReturns, excel: reportsApi.exportSalesReturnsExcel, pdf: reportsApi.exportSalesReturnsPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.salesReturns({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const totals = data?.totals
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId
  const expanded = data?.items.find(row => row.id === expandedId)

  const columns: ColumnDef<SalesReturnRow>[] = [
    { id: 'number', header: 'رقم المرتجع', sortable: true, width: '105px', cell: ({ row }) => <BidiText>{row.documentNumber}</BidiText> },
    { id: 'createdAtUtc', header: 'وقت المرتجع', sortable: true, width: '150px', cell: ({ row }) => r9DateTime(row.createdAtUtc, tz) },
    { id: 'originalInvoice', header: 'الفاتورة الأصلية', width: '130px', cell: ({ row }) => row.originalSaleId && row.originalInvoiceNumber
      ? <Link to={`/sales/invoices/${row.originalSaleId}`} className="font-semibold text-primary hover:underline"><BidiText>{row.originalInvoiceNumber}</BidiText></Link>
      : 'بدون فاتورة أصلية' },
    { id: 'store', header: 'المخزن', width: '110px', cell: ({ row }) => row.storeNameAr ?? '—' },
    ...(canViewCustomers ? [{ id: 'customer', header: 'العميل', sortable: true, width: '145px', cell: ({ row }: { row: SalesReturnRow }) => row.customerNameAr ?? 'بدون عميل' }] : []),
    ...(canViewEmployees ? [{ id: 'employee', header: 'الموظف', sortable: true, width: '125px', cell: ({ row }: { row: SalesReturnRow }) => row.employeeName ?? 'بدون تسجيل موظف' }] : []),
    { id: 'reason', header: 'السبب', width: '160px', cell: ({ row }) => row.reason || 'غير مسجل' },
    ...(canViewFinancial ? [{ id: 'refundMethod', header: 'طريقة رد المبلغ', width: '145px', cell: ({ row }: { row: SalesReturnRow }) => row.refundMethodLabelAr ?? (data?.includeFinancial ? 'بدون رد مبلغ' : 'محجوب بالصلاحية') },
    { id: 'refund', header: 'إجمالي المردود', sortable: true, align: 'end' as const, width: '120px', cell: ({ row }: { row: SalesReturnRow }) => r9Money(row.refundAmountText) },
    { id: 'cashRefund', header: 'مردود نقدي', align: 'end' as const, width: '115px', cell: ({ row }: { row: SalesReturnRow }) => r9Money(row.cashRefundAmountText) },
    { id: 'customerCredit', header: 'رصيد دائن للعميل', align: 'end' as const, width: '135px', cell: ({ row }: { row: SalesReturnRow }) => r9Money(row.customerCreditAmountText) },
    ] : []),
    { id: 'commercial', header: 'القيمة التجارية للمرتجع', sortable: true, align: 'end', width: '150px',
      cell: ({ row }) => row.commercialValueText == null ? `غير محسومة (${r9Number(row.unknownCommercialLineCount)} سطر)` : r9Money(row.commercialValueText) },
    ...(canViewCost ? [{ id: 'costReversal', header: 'عكس التكلفة', align: 'end' as const, width: '125px',
      cell: ({ row }: { row: SalesReturnRow }) => !data?.includeCost ? 'محجوب بالصلاحية' : row.costReversalText == null ? `غير محسوم (${r9Number(row.unknownCostLineCount)} سطر)` : r9Money(row.costReversalText) },
    ] : []),
    { id: 'lines', header: 'السطور', width: '110px', cell: ({ row }) => <Button type="button" size="sm" variant="outline"
      aria-expanded={expandedId === row.id} onClick={() => setExpandedId(expandedId === row.id ? null : row.id)}>
      {r9Number(row.lines.length)} سطر</Button> },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="sales.returns" title="مرتجعات البيع"
    purpose="المرتجعات المرحلة بتاريخ حدوثها: القيمة التجارية من قيمة سطر البيع الأصلي بعد الخصم، والمردود النقدي والرصيد الدائن وعكس التكلفة أرقام منفصلة. المرتجع بدون فاتورة قيمته التجارية غير محسومة ولا تُخترع."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R9PartyFilters idPrefix="sales-returns" filters={filters} update={update} canViewCustomers={canViewCustomers} canViewEmployees={canViewEmployees} />
      <Combobox id="sales-returns-has-invoice" className="w-48" label="الفاتورة الأصلية"
        value={filters.hasInvoice === undefined ? null : String(filters.hasInvoice)}
        onChange={value => update({ hasInvoice: value == null || value === '' ? undefined : value === 'true' })}
        options={[{ value: '', label: 'الكل' }, { value: 'true', label: 'بفاتورة أصلية' }, { value: 'false', label: 'بدون فاتورة أصلية' }]}
        placeholder="الكل" searchPlaceholder="ابحث" />
      <Combobox id="sales-returns-disposition" className="w-48" label="حالة مخزون المرتجع" value={filters.disposition ?? null}
        onChange={value => update({ disposition: value ?? undefined })}
        options={[{ value: '', label: 'كل الحالات' }, { value: 'Available', label: 'رجع للمخزون القابل للبيع' }, { value: 'Quarantine', label: 'حجر / مراجعة' }, { value: 'Rejected', label: 'مرفوض من المخزون' }]}
        placeholder="كل الحالات" searchPlaceholder="ابحث عن حالة" />
      {canViewFinancial && <Combobox id="sales-returns-refund-method" className="w-48" label="طريقة رد المبلغ" value={filters.refundMethod ?? null}
        onChange={value => update({ refundMethod: value ?? undefined })}
        options={[{ value: '', label: 'كل الطرق' }, ...PAYMENT_METHOD_OPTIONS]}
        placeholder="كل الطرق" searchPlaceholder="ابحث عن طريقة" />}
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="مرتجعات البيع"
      period={`${request.from} — ${request.to}`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="القيمة التجارية غير المردود النقدي وغير عكس التكلفة. غير المحسوم يظهر بعدد سطوره ولا يتحول لصفر."
      columns={displayedColumns.filter(column => column.id !== 'lines')} rows={output.printRows}
      totals={<span>{r9Number(totals!.returnCount)} مرتجع · قيمة تجارية معروفة {r9Money(totals!.knownCommercialValueText)} · مردود {r9Money(totals!.refundAmountText)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل مرتجعات البيع" message="راجع الفترة والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : totals ? <>
        <R9Kpis items={[
          { label: 'مرتجعات تجارية مرحلة في الفترة (قيمة معروفة)', value: r9Money(totals.knownCommercialValueText),
            hint: totals.unknownCommercialLineCount ? `${r9Number(totals.unknownCommercialLineCount)} سطر قيمته التجارية غير محسومة` : 'كل السطور مربوطة بسطر البيع الأصلي' },
          { label: 'إجمالي المردود للعملاء', value: r9Money(totals.refundAmountText), hint: `${r9Number(totals.returnCount)} مرتجع · ${r9Number(totals.noRefundCount)} بدون رد مبلغ` },
          { label: 'مردود نقدي', value: r9Money(totals.cashRefundAmountText), hint: 'حسب طريقة الرد المسجلة' },
          { label: 'رصيد دائن / تخفيض آجل للعميل', value: r9Money(totals.customerCreditAmountText), hint: 'مش نقدية خرجت من الدرج' },
          { label: 'بفاتورة أصلية / بدون فاتورة', value: `${r9Number(totals.withInvoiceCount)} / ${r9Number(totals.withoutInvoiceCount)}`, hint: `${r9Number(totals.lineCount)} سطر مرتجع` },
          { label: 'عكس التكلفة المعروف', value: r9Money(totals.knownCostReversalText),
            hint: data!.includeCost ? `${r9Number(totals.unknownCostLineCount)} سطر تكلفته غير محسومة` : 'محجوب بصلاحية التكلفة' },
          { label: 'رجع للمخزون / حجر / مرفوض', value: `${r9Number(totals.availableLineCount)} / ${r9Number(totals.quarantineLineCount)} / ${r9Number(totals.rejectedLineCount)}`, hint: 'عدد سطور المرتجع حسب حالة المخزون' },
        ]} />
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">مستندات المرتجع</h2>
              <p className="mt-1 text-xs text-muted-foreground">الإجماليات فوق لكامل النتائج المطابقة. افتح سطور أي مرتجع لعرض الصنف والكمية وحالة المخزون.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data!.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data!.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'createdAtUtc', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.id} emptyTitle="مفيش مرتجعات مطابقة" />
            : <EmptyState title="مفيش مرتجعات مطابقة" description="غيّر الفترة أو الفلاتر." />}
          {expanded && <div className="mx-4 mb-3 rounded-md border border-border p-3">
            <h3 className="text-sm font-bold">سطور مرتجع <BidiText>{expanded.documentNumber}</BidiText></h3>
            <ul className="mt-2 space-y-1.5 text-xs">
              {expanded.lines.map(line => <li key={line.id} className="flex flex-wrap gap-x-3 gap-y-1 rounded bg-muted/50 px-2 py-1.5">
                <span className="font-semibold">{line.productNameAr ?? 'صنف غير مرتبط'}</span>
                <span className="tabular-nums">{line.quantityText} {line.unitNameAr ?? ''}</span>
                <span>{line.dispositionLabelAr}</span>
                <span>قيمة تجارية: {line.commercialValueText ?? 'غير محسومة'}</span>
                <span>مردود السطر: {line.noRefund ? 'بدون رد' : line.refundAmountText ?? '—'}</span>
                <span>عكس تكلفة: {data!.includeCost ? line.costReversalText ?? 'غير محسوم' : 'محجوب بالصلاحية'}</span>
              </li>)}
            </ul>
          </div>}
          <Pagination pageIndex={(data!.page ?? 1) - 1} pageSize={data!.pageSize} totalCount={data!.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل مرتجعات البيع…" description="بنجهز المرتجعات وقيمها التجارية والمردودة." />}
  </ReportWorkspace>
}
