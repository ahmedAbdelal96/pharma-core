import { useState } from 'react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useEmployeeActivity } from '../hooks/use-reports'
import type { EmployeeActivityRow } from '../types/employees-audit-quality-r16.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, R9PartyFilters, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { R16Actions, R16Basis, maskedMoney, maskedNumber } from '../components/EmployeesAuditQualityR16Shared'

export function EmployeeActivityPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'lastActivity' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const request: ReportFilters = { ...filters, search: deferredSearch || undefined }
  const report = useEmployeeActivity(request)
  const permissions = useCurrentUser().data?.permissions ?? []
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const canIdentity = permissions.includes('employees.list.view') || permissions.includes('reports.employee.view')
  const output = useR9Output<EmployeeActivityRow>(request, {
    csv: reportsApi.exportEmployeeActivity, excel: reportsApi.exportEmployeeActivityExcel,
    pdf: reportsApi.exportEmployeeActivityPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.employeeActivity({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<EmployeeActivityRow>[] = [
    { id: 'employee', header: 'الموظف / الحساب', sortable: true, width: '200px', cell: ({ row }) =>
      <span>{row.displayName ?? 'محجوب بالصلاحية'}{row.username ? <span className="text-muted-foreground"> · {row.username}</span> : null}
      {row.employeeCode ? <span className="text-muted-foreground"> · كود {row.employeeCode}</span> : null}</span> },
    { id: 'link', header: 'الربط', width: '170px', cell: ({ row }) => row.linkStatusLabelAr },
    { id: 'lastActivity', header: 'آخر نشاط', sortable: true, width: '150px',
      cell: ({ row }) => row.lastActivityUtc ? r9DateTime(row.lastActivityUtc, tz) : '—' },
    { id: 'sales', header: 'بيع مرحل', sortable: true, width: '190px', cell: ({ row }) =>
      <span>{r9Number(row.salesInvoiceCount)} فاتورة · {r9Money(row.invoiceTotalText)}<br />
      <span className="text-muted-foreground">صافي منتجات {r9Money(row.productNetText)} · خدمات {r9Money(row.serviceIncomeText)}</span></span> },
    { id: 'returns', header: 'مرتجعات', sortable: true, width: '210px', cell: ({ row }) =>
      <span>{r9Number(row.returnCount)} مرتجع · تجاري معروف {r9Money(row.returnsCommercialKnownText)}<br />
      <span className="text-muted-foreground">مجهول {r9Number(row.returnsUnknownLineCount)} سطر · بيع غيره {r9Number(row.returnsOthersCount)} · من غير فاتورة {r9Number(row.returnsWithoutInvoiceCount)} · مسترد {maskedMoney(row.returnRefundText)}</span></span> },
    { id: 'discounts', header: 'خصم وتجاوز', sortable: true, width: '220px', cell: ({ row }) =>
      <span>خصم {r9Money(row.discountText)} في {r9Number(row.discountInvoiceCount)} فاتورة<br />
      <span className="text-muted-foreground">تجاوز سعر {r9Number(row.overrideLineCount)} سطر · فرق {r9Money(row.overrideDeltaText)} · أعلى خصم {row.maxInvoiceDiscountPercentText ?? 'غير معروف'}% · حد حالي {row.currentLimitPercentText ?? 'من غير حد'}% / {row.currentLimitAmountText ?? 'من غير حد'} · فوق الحد {maskedNumber(row.invoicesOverCurrentLimit)}</span></span> },
    { id: 'held', header: 'معلق بيع', width: '170px', cell: ({ row }) =>
      `اتعمل ${r9Number(row.heldSalesCreatedCount)} · لسه ${r9Number(row.heldSalesStillHeldCount)} · اكتمل ${r9Number(row.heldSalesCompletedCount)} · اتلغى ${r9Number(row.heldSalesCancelledCount)}` },
    { id: 'purchases', header: 'مشتريات', sortable: true, width: '210px', cell: ({ row }) =>
      <span>مرحل {r9Number(row.purchasePostedCount)} · {maskedMoney(row.purchasePostedValueText)}<br />
      <span className="text-muted-foreground">معلق دلوقتي {r9Number(row.purchaseHeldNowCount)} · {maskedMoney(row.purchaseHeldNowValueText)} · مرتجع {r9Number(row.purchaseReturnPostedCount)} (غير محسوم {r9Number(row.purchaseReturnUnresolvedCount)})</span></span> },
    { id: 'stocktake', header: 'جرد', sortable: true, width: '200px', cell: ({ row }) =>
      <span>{r9Number(row.stocktakeItemCount)} صنف · عجز {r9Number(row.stocktakeShortageCount)} · زيادة {r9Number(row.stocktakeOverageCount)} · مطابق {r9Number(row.stocktakeZeroCount)}<br />
      <span className="text-muted-foreground">قيمة فرق معروفة {maskedMoney(row.stocktakeKnownNetVarianceValueText)} · مجهول {maskedNumber(row.stocktakeUnknownValueCount)}</span></span> },
    { id: 'adjustments', header: 'تسويات وفقد', width: '190px', cell: ({ row }) =>
      <span>تسويات {r9Number(row.adjustmentMovementCount)} · فقد {r9Number(row.lossMovementCount)}<br />
      <span className="text-muted-foreground">قيمة فقد معروفة {maskedMoney(row.knownLossValueText)} · مجهول {maskedNumber(row.unknownLossCount)}</span></span> },
    { id: 'priceLabels', header: 'سعر وليبل', width: '190px', cell: ({ row }) =>
      `سعر ${r9Number(row.priceChangeCount)} · دفعات ${r9Number(row.priceBulkBatchCount)} · ليبل اتطلب ${r9Number(row.labelQueuedCount)} · اتطبع ${r9Number(row.labelPrintedCount)} (${r9Number(row.labelPrintedQuantity)})` },
    { id: 'collections', header: 'تحصيلات', sortable: true, width: '160px', cell: ({ row }) =>
      <span>{r9Number(row.collectionsCount)} · صافي {maskedMoney(row.collectionsNetText)}</span> },
    { id: 'payments', header: 'دفعات موردين', width: '160px', cell: ({ row }) =>
      <span>{r9Number(row.supplierPaymentsCount)} · صافي {maskedMoney(row.supplierPaymentsNetText)}</span> },
    { id: 'expenses', header: 'مصروفات وإيراد آخر', width: '200px', cell: ({ row }) =>
      <span>مصروف {r9Number(row.expensesPostedCount)} · {maskedMoney(row.expensesNetText)}<br />
      <span className="text-muted-foreground">إيراد آخر {r9Number(row.otherIncomePostedCount)} · {maskedMoney(row.otherIncomeNetText)}</span></span> },
    { id: 'salary', header: 'رواتب مدفوعة', width: '150px', cell: ({ row }) =>
      <span>{r9Number(row.salaryDocumentsCount)} مستند · {maskedMoney(row.salaryDocumentsText)}</span> },
    { id: 'shifts', header: 'ورديات', sortable: true, width: '220px', cell: ({ row }) =>
      <span>{r9Number(row.shiftCount)} وردية · بفرق {r9Number(row.shiftVarianceCount)} · صافي {maskedMoney(row.shiftVarianceNetText)}<br />
      <span className="text-muted-foreground">عجز {maskedMoney(row.shiftShortageText)} · زيادة {maskedMoney(row.shiftSurplusText)} · منسية {r9Number(row.forgottenShiftCount)} · من غير عد {r9Number(row.closedWithoutCountCount)}</span></span> },
    { id: 'merges', header: 'دمج مكررات', width: '110px', cell: ({ row }) => r9Number(row.duplicateMergeCount) },
    { id: 'denied', header: 'محاولات مرفوضة', sortable: true, width: '130px', cell: ({ row }) => r9Number(row.deniedCount) },
    { id: 'exceptions', header: 'استثناءات تدقيق', sortable: true, width: '140px', cell: ({ row }) => r9Number(row.auditExceptionCount) },
    { id: 'actions', header: 'تفاصيل', width: '260px', cell: ({ row }) => <R16Actions actions={row.actions} /> },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: String(column.header) }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="employees.activity" title="نشاط الموظفين والمستخدمين"
    purpose="مين عمل إيه في الفترة: بيع ومرتجع وخصم وشراء وجرد وفقد وسعر وليبل وتحصيل ودفع ومصروف ووردية ودمج ومحاولات مرفوضة. المربوط بموظف غير الحساب غير المربوط غير اللي مش مسجل، ومفيش استنتاج."
    filters={filters} onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch}
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R9PartyFilters idPrefix="employee-activity" filters={filters} update={update}
        canViewCustomers={false} canViewEmployees={canIdentity} />
      {canIdentity && <Combobox id="employee-activity-link" className="w-56" label="حالة الربط"
        value={filters.linkStatus ?? null} onChange={value => update({ linkStatus: value ?? undefined })}
        options={[{ value: '', label: 'الكل' },
          { value: 'linked', label: 'موظف مربوط بحساب' },
          { value: 'unlinked', label: 'حساب غير مربوط بموظف' },
          { value: 'unassigned', label: 'غير مسجل / بدون موظف' }]}
        placeholder="الكل" searchPlaceholder="ابحث" />}
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="نشاط الموظفين والمستخدمين"
      period={`${data.from} إلى ${data.to} (${data.timeZoneId})`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note={data.basisLabelAr}
      columns={displayedColumns} rows={output.printRows}
      totals={<span>إجمالي كل النتيجة: {r9Number(data.totals.salesInvoiceCount)} فاتورة · {r9Money(data.totals.invoiceTotalText)} · مرتجعات {r9Number(data.totals.returnCount)} · مرفوض {r9Number(data.totals.deniedCount)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل نشاط الموظفين" message="راجع الفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R16Basis text={data.basisLabelAr} />
        <R9Kpis items={[
          { label: 'فاعلين في النتيجة', value: r9Number(data.totals.actorCount),
            hint: `مربوط ${r9Number(data.totals.linkedCount)} · غير مربوط ${r9Number(data.totals.unlinkedCount)} · غير مسجل ${r9Number(data.totals.unassignedCount)}` },
          { label: 'بيع مرحل (كل النتيجة)', value: r9Money(data.totals.invoiceTotalText),
            hint: `${r9Number(data.totals.salesInvoiceCount)} فاتورة · صافي بعد مرتجع معروف ${r9Money(data.totals.netProductAfterReturnsKnownText)}` },
          { label: 'مرتجعات / خصومات', value: `${r9Number(data.totals.returnCount)} / ${r9Money(data.totals.discountText)}`,
            hint: `فوق حد الخصم الحالي: ${maskedNumber(data.totals.invoicesOverCurrentLimit)} فاتورة` },
          { label: 'مرفوض / استثناءات', value: `${r9Number(data.totals.deniedCount)} / ${r9Number(data.totals.auditExceptionCount)}`,
            hint: `ورديات منسية ${r9Number(data.totals.forgottenShiftCount)} · نقدية من غير تاريخ ${r9Number(data.totals.undatedCashMovementCount)} · عملة تانية ${r9Number(data.totals.otherCurrencyCashMovementCount)}` },
        ]} />
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">النشاط حسب الفاعل</h2>
              <p className="mt-1 text-xs text-muted-foreground">الأحدث نشاطًا افتراضيًا. إجمالي الصفحة: {r9Number(data.pageTotals.salesInvoiceCount)} فاتورة · {r9Money(data.pageTotals.invoiceTotalText)} — وإجمالي كل النتيجة المفلترة فوق، مش الصفحة بس.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy === 'name' ? 'employee' : filters.sortBy === 'discount' ? 'discounts' : filters.sortBy ?? 'lastActivity', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId === 'employee' ? 'name' : sort.columnId === 'discounts' ? 'discount' : sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.actorKey} emptyTitle="مفيش نشاط مطابق" />
            : <EmptyState title="مفيش نشاط مطابق" description="غيّر الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل نشاط الموظفين…" description="بنجمع نشاط كل فاعل من مستنداته الأصلية." />}
  </ReportWorkspace>
}
