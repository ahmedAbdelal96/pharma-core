import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useHeldSales } from '../hooks/use-reports'
import type { HeldSaleRow } from '../types/sales-r9.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, R9PartyFilters, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'

export function HeldSalesPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'createdAtUtc', status: 'held' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const request: ReportFilters = { ...filters, search: deferredSearch || undefined }
  const report = useHeldSales(request, true)
  const permissions = useCurrentUser().data?.permissions ?? []
  const canViewCustomers = permissions.includes('customers.view')
  const canViewEmployees = permissions.includes('employees.list.view') || permissions.includes('reports.employee.view')
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<HeldSaleRow>(request, {
    csv: reportsApi.exportHeldSales, excel: reportsApi.exportHeldSalesExcel, pdf: reportsApi.exportHeldSalesPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.heldSales({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const totals = data?.totals
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<HeldSaleRow>[] = [
    { id: 'createdAtUtc', header: 'وقت التعليق', sortable: true, width: '150px', cell: ({ row }) => r9DateTime(row.createdAtUtc, tz) },
    { id: 'status', header: 'الحالة', width: '115px', cell: ({ row }) => row.statusLabelAr },
    { id: 'age', header: 'العمر بالأيام', sortable: true, align: 'end', width: '105px', cell: ({ row }) => r9Number(row.ageDays) },
    { id: 'store', header: 'المخزن', accessorKey: 'storeNameAr', width: '120px' },
    ...(canViewCustomers ? [{ id: 'customer', header: 'العميل', sortable: true, width: '150px', cell: ({ row }: { row: HeldSaleRow }) => row.customerNameAr ?? 'بدون عميل' }] : []),
    ...(canViewEmployees ? [{ id: 'employee', header: 'الموظف', sortable: true, width: '130px', cell: ({ row }: { row: HeldSaleRow }) => row.employeeName ?? 'بدون تسجيل موظف' }] : []),
    { id: 'lines', header: 'السطور', align: 'end', width: '75px', cell: ({ row }) => r9Number(row.lineCount) },
    { id: 'paymentMethod', header: 'طريقة الدفع المخططة', width: '150px', cell: ({ row }) => row.paymentMethodLabelAr },
    { id: 'estimatedTotal', header: 'القيمة التقديرية', sortable: true, align: 'end', width: '135px',
      cell: ({ row }) => row.estimatedTotalText == null ? 'قيمة غير محسومة' : r9Money(row.estimatedTotalText) },
    { id: 'completedInvoice', header: 'فاتورة البيع المكتملة', width: '150px', cell: ({ row }) => row.completedSaleDocumentId && row.completedInvoiceNumber
      ? <Link to={`/sales/invoices/${row.completedSaleDocumentId}`} className="font-semibold text-primary hover:underline"><BidiText>{row.completedInvoiceNumber}</BidiText></Link>
      : row.cancelledAtUtc ? `اتلغت ${r9DateTime(row.cancelledAtUtc, tz)}` : '—' },
    { id: 'notes', header: 'ملاحظات', width: '180px', cell: ({ row }) => row.notes ?? '—' },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="sales.held" title="الفواتير المعلقة"
    purpose="الفواتير المعلقة لا تدخل المبيعات المرحلة ولا المخزون ولا الحسابات حتى تكتمل. القيمة تقديرية من الأسعار والخصومات المحفوظة عليها، وغير المحسومة تظهر بعددها ولا تتحول لصفر. اختار فترة إنشاء لعرض نسبة الاكتمال والإلغاء."
    filters={filters} onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod periodOptional
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R9PartyFilters idPrefix="held-sales" filters={filters} update={update} canViewCustomers={canViewCustomers} canViewEmployees={canViewEmployees} />
      <Combobox id="held-sales-status" className="w-44" label="الحالة" value={filters.status ?? 'held'}
        onChange={value => update({ status: value ?? 'held' })}
        options={[{ value: 'held', label: 'معلقة الآن' }, { value: 'completed', label: 'اكتملت بيعًا' }, { value: 'cancelled', label: 'اتلغت' }, { value: 'all', label: 'الكل' }]}
        placeholder="الحالة" searchPlaceholder="ابحث عن حالة" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="الفواتير المعلقة"
      period={request.from ? `إنشاء من ${request.from} إلى ${request.to}` : 'كل المعلقة الحالية'}
      filters={r9FilterSummary(filters, deferredSearch)} generatedAt={r9GeneratedAt(tz)}
      note="المعلقة لا تدخل المبيعات المرحلة. القيمة تقديرية وغير المحسومة بعددها."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>معلقة الآن {r9Number(totals!.heldCount)} · قيمة معروفة {r9Money(totals!.heldKnownValueText)} · قيمة غير محسومة {r9Number(totals!.heldUnknownValueCount)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل الفواتير المعلقة" message="راجع الفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : totals ? <>
        <R9Kpis items={[
          { label: 'فواتير معلقة الآن (لا تدخل المبيعات)', value: r9Number(totals.heldCount),
            hint: totals.oldestHeldAgeDays == null ? 'مفيش معلقة مطابقة' : `أقدم معلقة عمرها ${r9Number(totals.oldestHeldAgeDays)} يوم` },
          { label: 'قيمة المعلقة المعروفة تقديريًا', value: r9Money(totals.heldKnownValueText),
            hint: totals.heldUnknownValueCount ? `${r9Number(totals.heldUnknownValueCount)} معلقة قيمتها غير محسومة` : 'كل المعلقة قيمتها محسومة' },
          { label: 'أُنشئت في الفترة المختارة', value: r9Number(totals.createdInPeriodCount),
            hint: request.from ? 'حسب تاريخ إنشاء المعلقة' : 'بدون فترة إنشاء: كل المسجل' },
          { label: 'اكتملت بيعًا من فواتير الفترة', value: r9Number(totals.completedFromPeriodCount),
            hint: totals.conversionPercentText == null ? 'نسبة الاكتمال غير متاحة' : `نسبة الاكتمال ${totals.conversionPercentText}%` },
          { label: 'اتلغت من فواتير الفترة', value: r9Number(totals.cancelledFromPeriodCount), hint: `لسه معلقة منها ${r9Number(totals.stillHeldFromPeriodCount)}` },
        ]} />
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">الفواتير المعلقة والمكتملة والملغاة</h2>
              <p className="mt-1 text-xs text-muted-foreground">الإجماليات فوق لكامل النتائج المطابقة، مش الصفحة الحالية.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data!.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data!.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'createdAtUtc', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.id} emptyTitle="مفيش فواتير مطابقة" />
            : <EmptyState title="مفيش فواتير مطابقة" description="غيّر الحالة أو الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data!.page ?? 1) - 1} pageSize={data!.pageSize} totalCount={data!.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل الفواتير المعلقة…" description="بنجهز المعلقة وقيمها التقديرية." />}
  </ReportWorkspace>
}
