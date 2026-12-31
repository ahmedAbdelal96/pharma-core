import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Button, Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useSalesDiscountLines, useSalesDiscounts } from '../hooks/use-reports'
import type { SalesDiscountGroup, SalesDiscountLine } from '../types/sales-r9.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, R9PartyFilters, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'

const shiftDate = (date: string, delta: number) => { const value = new Date(`${date}T00:00:00Z`); value.setUTCDate(value.getUTCDate() + delta); return value.toISOString().slice(0, 10) }
const GROUP_LABELS: Record<string, string> = { actor: 'المستخدم', product: 'الصنف', customer: 'العميل', invoice: 'الفاتورة' }

export function SalesDiscountOverridesPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'discount', groupBy: 'actor' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const businessDate = pharmacyTime.data?.businessDate ?? ''
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const [drill, setDrill] = useState<{ key: string; label: string; page: number; pageSize: number } | null>(null)
  const groupBy = filters.groupBy ?? 'actor'
  const request: ReportFilters = {
    ...filters, groupBy,
    from: filters.from ?? (businessDate ? shiftDate(businessDate, -29) : undefined),
    to: filters.to ?? (businessDate || undefined),
    search: deferredSearch || undefined,
  }
  const report = useSalesDiscounts(request, Boolean(request.from && request.to))
  const linesRequest: ReportFilters = { ...request, groupKey: drill?.key, page: drill?.page ?? 1, pageSize: drill?.pageSize ?? 25, sortBy: 'postedAtUtc', sortDirection: 'desc' }
  const lines = useSalesDiscountLines(linesRequest, Boolean(drill && request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canViewCustomers = permissions.includes('customers.view')
  const canViewEmployees = permissions.includes('employees.list.view') || permissions.includes('reports.employee.view')
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<SalesDiscountGroup>(request, {
    csv: reportsApi.exportSalesDiscounts, excel: reportsApi.exportSalesDiscountsExcel, pdf: reportsApi.exportSalesDiscountsPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.salesDiscounts({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const totals = data?.totals
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<SalesDiscountGroup>[] = [
    { id: 'label', header: GROUP_LABELS[groupBy] ?? 'المجموعة', sortable: true, width: '190px',
      cell: ({ row }) => groupBy === 'invoice'
        ? <Link to={`/sales/invoices/${row.key}`} className="font-semibold text-primary hover:underline"><BidiText>{row.label}</BidiText></Link>
        : <span className="font-semibold">{row.label}</span> },
    { id: 'invoices', header: 'الفواتير المتأثرة', sortable: true, align: 'end', width: '120px', cell: ({ row }) => r9Number(row.invoiceCount) },
    { id: 'lines', header: 'سطور البيع', align: 'end', width: '95px', cell: ({ row }) => r9Number(row.saleLineCount) },
    { id: 'gross', header: 'قيمة الأصناف قبل الخصم', sortable: true, align: 'end', width: '150px', cell: ({ row }) => r9Money(row.grossProductValueText) },
    { id: 'lineDiscount', header: 'خصم سطور', align: 'end', width: '110px', cell: ({ row }) => r9Money(row.lineDiscountText) },
    { id: 'invoiceDiscount', header: 'خصم فاتورة موزع', align: 'end', width: '130px', cell: ({ row }) => r9Money(row.invoiceDiscountText) },
    { id: 'discount', header: 'إجمالي الخصم المسجل', sortable: true, align: 'end', width: '145px', cell: ({ row }) => r9Money(row.discountTotalText) },
    { id: 'overrideCount', header: 'تجاوزات السعر', align: 'end', width: '115px', cell: ({ row }) => r9Number(row.priceOverrideCount) },
    { id: 'overrideDelta', header: 'فرق السعر عن الأصلي', sortable: true, align: 'end', width: '145px', cell: ({ row }) => r9Money(row.priceOverrideDeltaText) },
    ...(groupBy === 'actor' || groupBy === 'invoice' ? [{ id: 'maxPercent', header: 'أعلى نسبة خصم فاتورة', align: 'end' as const, width: '145px',
      cell: ({ row }: { row: SalesDiscountGroup }) => row.maxInvoiceDiscountPercentText == null ? '—' : `${row.maxInvoiceDiscountPercentText}%` }] : []),
    ...(groupBy === 'actor' ? [
      { id: 'currentLimit', header: 'حد المستخدم الحالي', width: '170px', cell: ({ row }: { row: SalesDiscountGroup }) =>
        row.currentLimitPercentText == null && row.currentLimitAmountText == null ? 'بدون حد'
          : [row.currentLimitPercentText && `${row.currentLimitPercentText}%`, row.currentLimitAmountText && `${row.currentLimitAmountText} ج.م`].filter(Boolean).join(' · ') },
      { id: 'overLimit', header: 'فواتير فوق الحد الحالي', align: 'end' as const, width: '145px',
        cell: ({ row }: { row: SalesDiscountGroup }) => row.invoicesOverCurrentLimit == null ? '—' : r9Number(row.invoicesOverCurrentLimit) },
    ] : []),
    { id: 'drill', header: 'السطور', width: '95px', cell: ({ row }) => <Button type="button" size="sm" variant="outline"
      aria-expanded={drill?.key === row.key}
      onClick={() => setDrill(drill?.key === row.key ? null : { key: row.key, label: row.label, page: 1, pageSize: 25 })}>عرض</Button> },
  ]
  const columnOptions = columns.filter(column => column.id !== 'drill')
    .map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => column.id === 'drill' || selectedColumns.includes(column.id))

  const lineColumns: ColumnDef<SalesDiscountLine>[] = [
    { id: 'invoice', header: 'الفاتورة', width: '105px', cell: ({ row }) => <Link to={`/sales/invoices/${row.saleId}`} className="font-semibold text-primary hover:underline"><BidiText>{row.invoiceNumber}</BidiText></Link> },
    { id: 'postedAtUtc', header: 'وقت الترحيل', width: '145px', cell: ({ row }) => r9DateTime(row.postedAtUtc, tz) },
    { id: 'product', header: 'الصنف', width: '190px', cell: ({ row }) => `${row.productNameAr} · ${row.quantityText} ${row.unitNameAr}` },
    ...(canViewCustomers ? [{ id: 'customer', header: 'العميل', width: '140px', cell: ({ row }: { row: SalesDiscountLine }) => row.customerNameAr ?? 'بدون عميل' }] : []),
    ...(canViewEmployees ? [{ id: 'employee', header: 'الموظف', width: '125px', cell: ({ row }: { row: SalesDiscountLine }) => row.employeeName ?? 'بدون تسجيل موظف' }] : []),
    { id: 'gross', header: 'قبل الخصم', align: 'end', width: '105px', cell: ({ row }) => r9Money(row.grossAmountText) },
    { id: 'lineDiscount', header: 'خصم سطر', align: 'end', width: '100px', cell: ({ row }) => r9Money(row.lineDiscountText) },
    { id: 'invoiceDiscount', header: 'خصم فاتورة موزع', align: 'end', width: '125px', cell: ({ row }) => r9Money(row.invoiceDiscountAllocatedText) },
    { id: 'discount', header: 'إجمالي خصم السطر', align: 'end', width: '130px', cell: ({ row }) => r9Money(row.discountTotalText) },
    { id: 'override', header: 'تجاوز سعر / فرقه', align: 'end', width: '140px', cell: ({ row }) => row.isPriceOverride ? r9Money(row.priceOverrideDeltaText) : 'لا' },
    { id: 'reason', header: 'السبب المسجل', width: '190px', cell: ({ row }) => [row.discountReason, row.priceOverrideReason].filter(Boolean).join(' · ') || 'غير مسجل' },
  ]

  return <ReportWorkspace reportId="sales.discounts-overrides" title="الخصومات وتجاوزات السعر"
    purpose="سطور البيع المرحلة اللي عليها خصم أو تجاوز سعر. إجمالي الخصم غير فرق تجاوز السعر عن الأصلي، وحد المستخدم المعروض هو حده الحالي مش لقطة وقت البيع."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R9PartyFilters idPrefix="sales-discounts" filters={filters} update={update} canViewCustomers={canViewCustomers} canViewEmployees={canViewEmployees} />
      <Combobox id="sales-discounts-group" className="w-48" label="تجميع النتائج" value={groupBy}
        onChange={value => { update({ groupBy: value ?? 'actor' }); setDrill(null) }}
        options={[
          ...(canViewEmployees ? [{ value: 'actor', label: 'حسب المستخدم' }] : []),
          { value: 'product', label: 'حسب الصنف' },
          ...(canViewCustomers ? [{ value: 'customer', label: 'حسب العميل' }] : []),
          { value: 'invoice', label: 'حسب الفاتورة' },
        ]}
        placeholder="تجميع النتائج" searchPlaceholder="ابحث عن تجميع" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="الخصومات وتجاوزات السعر"
      period={`${request.from} — ${request.to}`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="حد المستخدم هو الحد الحالي وقت إخراج التقرير، وليس لقطة محفوظة وقت البيع. فرق تجاوز السعر منفصل عن الخصم المسجل."
      columns={displayedColumns.filter(column => column.id !== 'drill')} rows={output.printRows}
      totals={<span>{r9Number(totals!.invoiceCount)} فاتورة · خصم مسجل {r9Money(totals!.discountTotalText)} · فرق تجاوز سعر {r9Money(totals!.priceOverrideDeltaText)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل تقرير الخصومات" message="راجع الفترة والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : totals ? <>
        <R9Kpis items={[
          { label: 'إجمالي الخصم المسجل', value: r9Money(totals.discountTotalText), hint: `${r9Number(totals.invoiceCount)} فاتورة · ${r9Number(totals.saleLineCount)} سطر` },
          { label: 'خصم سطور / خصم فاتورة موزع', value: <span>{r9Money(totals.lineDiscountText)} / {r9Money(totals.invoiceDiscountText)}</span>, hint: 'مجموعهما قد يختلف عن الإجمالي بكسور تقريب السطور' },
          { label: 'تجاوزات السعر', value: r9Number(totals.priceOverrideCount), hint: `فرق السعر عن الأصلي ${totals.priceOverrideDeltaText} ج.م` },
          { label: 'قيمة الأصناف قبل الخصم (السطور المتأثرة)', value: r9Money(totals.grossProductValueText), hint: 'للسطور اللي عليها خصم أو تجاوز فقط' },
        ]} />
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">الخصومات حسب {GROUP_LABELS[groupBy]}</h2>
              <p className="mt-1 text-xs text-muted-foreground">الإجماليات فوق لكامل النتائج المطابقة، مش الصفحة الحالية.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data!.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data!.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'discount', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.key} emptyTitle="مفيش خصومات أو تجاوزات مطابقة" />
            : <EmptyState title="مفيش خصومات أو تجاوزات سعر للفترة" description="بيظهر هنا سطر البيع لما يكون عليه خصم مسجل أو تجاوز سعر." />}
          <Pagination pageIndex={(data!.page ?? 1) - 1} pageSize={data!.pageSize} totalCount={data!.totalGroupCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
        {drill && <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">سطور {drill.label}</h2>
              <p className="mt-1 text-xs text-muted-foreground">
                {lines.data ? `${r9Number(lines.data.totalCount)} سطر · إجمالي خصم ${lines.data.discountTotalText} ج.م · فرق تجاوز ${lines.data.priceOverrideDeltaText} ج.م` : 'جاري تحميل السطور…'}</p></div>
            <Button type="button" size="sm" variant="ghost" onClick={() => setDrill(null)}>إغلاق السطور</Button>
          </div>
          {lines.isError ? <ErrorState title="تعذر تحميل السطور" message="حاول تاني." onRetry={() => void lines.refetch()} />
            : <DataTable columns={lineColumns} data={lines.data?.items ?? []} isLoading={lines.isLoading} error={null}
                getRowId={(row, index) => `${row.saleId}-${index}`} emptyTitle="مفيش سطور مطابقة" />}
          {lines.data && <Pagination pageIndex={lines.data.page - 1} pageSize={lines.data.pageSize} totalCount={lines.data.totalCount}
            onPageChange={page => setDrill(current => current && { ...current, page: page + 1 })}
            onPageSizeChange={pageSize => setDrill(current => current && { ...current, page: 1, pageSize })} />}
        </CardContent></Card>}
      </> : <EmptyState title="جاري تحميل تقرير الخصومات…" description="بنجهز الخصومات وتجاوزات السعر." />}
  </ReportWorkspace>
}
