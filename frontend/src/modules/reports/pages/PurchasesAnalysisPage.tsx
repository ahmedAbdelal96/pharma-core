import { useState } from 'react'
import { Link } from 'react-router-dom'
import { ArrowUpRight } from 'lucide-react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { usePurchasesAnalysis } from '../hooks/use-reports'
import type { PurchaseAnalysisRow } from '../types/suppliers-r11.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { R11PartyFilters, r11Masked, r11Percent, r11Qty, r11ShiftDate } from '../components/SuppliersR11Shared'

export function PurchasesAnalysisPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'invoiceDate' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const businessDate = pharmacyTime.data?.businessDate ?? ''
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const groupBy = filters.groupBy ?? 'invoice'
  const request: ReportFilters = {
    ...filters, groupBy,
    from: filters.from ?? (businessDate ? r11ShiftDate(businessDate, -29) : undefined),
    to: filters.to ?? (businessDate || undefined),
    search: deferredSearch || undefined,
  }
  const report = usePurchasesAnalysis(request, Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canSupplier = permissions.includes('suppliers.view')
  const canEmployee = permissions.includes('employees.list.view') || permissions.includes('reports.employee.view')
  const canBalance = permissions.includes('purchases.financial.view')
  const canCost = permissions.includes('reports.cost.view') || canBalance
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<PurchaseAnalysisRow>(request, {
    csv: reportsApi.exportPurchasesAnalysis, excel: reportsApi.exportPurchasesAnalysisExcel, pdf: reportsApi.exportPurchasesAnalysisPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.purchasesAnalysis({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId
  const totals = data?.totals

  const columns: ColumnDef<PurchaseAnalysisRow>[] = [
    { id: 'label', header: 'البيان', sortable: groupBy !== 'invoice', width: '220px', cell: ({ row }) =>
      row.purchaseId
        ? <Link to={`/purchases/${row.purchaseId}`} className="inline-flex items-center gap-1 font-semibold text-primary hover:underline">{row.labelAr}<ArrowUpRight className="size-3.5" /></Link>
        : row.labelAr },
    { id: 'invoice', header: 'فاتورة المورد', width: '130px', cell: ({ row }) =>
      row.supplierInvoiceNumber ? <BidiText>{row.supplierInvoiceNumber}</BidiText> : '—' },
    ...(canSupplier ? [{ id: 'supplier', header: 'المورد', width: '180px', cell: ({ row }: { row: PurchaseAnalysisRow }) =>
      row.supplierId
        ? <Link to={`/reports/supplier-statement?supplierId=${row.supplierId}`} className="font-medium text-primary hover:underline">{row.supplierNameAr}</Link>
        : row.supplierNameAr ?? '—' }] : []),
    { id: 'store', header: 'المخزن', width: '120px', cell: ({ row }) => row.storeNameAr ?? '—' },
    ...(canEmployee ? [{ id: 'employee', header: 'الموظف', width: '130px', cell: ({ row }: { row: PurchaseAnalysisRow }) => row.employeeName ?? '—' }] : []),
    { id: 'invoiceDate', header: 'تاريخ الفاتورة', sortable: true, width: '120px', cell: ({ row }) => row.invoiceDate ?? '—' },
    { id: 'status', header: 'الحالة', width: '110px', cell: ({ row }) =>
      <span>{row.statusLabelAr}{row.ageDays != null
        ? <span className="block text-[11px] text-muted-foreground">عمرها {r9Number(row.ageDays)} يوم</span> : null}</span> },
    { id: 'paymentMode', header: 'طريقة الشراء', width: '110px', cell: ({ row }) => row.paymentModeLabelAr ?? '—' },
    { id: 'invoiceCount', header: 'عدد الفواتير', sortable: true, align: 'end', width: '100px', cell: ({ row }) => r9Number(row.invoiceCount) },
    { id: 'lines', header: 'عدد السطور', align: 'end', width: '90px', cell: ({ row }) => r9Number(row.lineCount) },
    ...(canCost ? [
      { id: 'listValue', header: 'قيمة سعر الجمهور المعروفة', align: 'end' as const, width: '165px', cell: ({ row }: { row: PurchaseAnalysisRow }) =>
        <span>{r9Money(row.listValueKnownText)}{row.listUnknownLines > 0
          ? <span className="block text-[11px] text-muted-foreground">+ {r9Number(row.listUnknownLines)} سطر سعره غير محسوم</span> : null}</span> },
      { id: 'lineDiscount', header: 'خصم السطور المعروف', align: 'end' as const, width: '145px', cell: ({ row }: { row: PurchaseAnalysisRow }) => r9Money(row.lineDiscountKnownText) },
      { id: 'documentDiscount', header: 'خصم الفاتورة', align: 'end' as const, width: '120px', cell: ({ row }: { row: PurchaseAnalysisRow }) => r9Money(row.documentDiscountText) },
      { id: 'charges', header: 'مصاريف/شحن', align: 'end' as const, width: '110px', cell: ({ row }: { row: PurchaseAnalysisRow }) => r9Money(row.chargesText) },
      { id: 'value', header: 'القيمة', sortable: true, align: 'end' as const, width: '130px', cell: ({ row }: { row: PurchaseAnalysisRow }) => r9Money(row.valueText) },
    ] : []),
    ...(canBalance ? [
      { id: 'paid', header: 'مدفوع مسجل', sortable: true, align: 'end' as const, width: '120px', cell: ({ row }: { row: PurchaseAnalysisRow }) => r9Money(row.paidAmountText) },
      { id: 'payableRemaining', header: 'المتبقي الحالي على المستحقات', align: 'end' as const, width: '180px', cell: ({ row }: { row: PurchaseAnalysisRow }) => r9Money(row.payableRemainingText) },
    ] : []),
    { id: 'receipts', header: 'استلامات', align: 'end', width: '90px', cell: ({ row }) => r9Number(row.receiptCount) },
    ...(canCost ? [{ id: 'receivedValue', header: 'قيمة المستلم المعروفة', sortable: true, align: 'end' as const, width: '160px', cell: ({ row }: { row: PurchaseAnalysisRow }) =>
      <span>{r9Money(row.receivedValueKnownText)}{row.receivedUnknownLines > 0
        ? <span className="block text-[11px] text-muted-foreground">+ {r9Number(row.receivedUnknownLines)} سطر تكلفته غير محسومة</span> : null}</span> }] : []),
    { id: 'receivedQty', header: 'كمية مستلمة بالوحدة', width: '190px', cell: ({ row }) => r11Qty(row.receivedQuantities) },
    { id: 'bonusQty', header: 'بونص مستلم بالوحدة', width: '190px', cell: ({ row }) =>
      <span>{r11Qty(row.bonusQuantities)}
        {canCost && <span className="block text-[11px] text-muted-foreground">قيمته بالتكلفة الفعلية الموزعة {row.bonusValueKnownText ?? r11Masked} ج.م{row.bonusUnknownLines > 0 ? ` · + ${r9Number(row.bonusUnknownLines)} سطر غير محسوم` : ''}</span>}</span> },
    ...(canCost ? [{ id: 'bonusValue', header: 'قيمة البونص بالتكلفة الفعلية الموزعة', align: 'end' as const, width: '200px', cell: ({ row }: { row: PurchaseAnalysisRow }) => r9Money(row.bonusValueKnownText) }] : []),
    { id: 'age', header: 'العمر بالأيام', align: 'end', width: '100px', cell: ({ row }) => row.ageDays == null ? '—' : r9Number(row.ageDays) },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="purchases.analysis" title="تحليل المشتريات"
    purpose="فواتير الشراء بتاريخ فاتورة المورد، وكل فاتورة تتحسب مرة واحدة مهما اتستلمت على دفعات. المرحلة بس هي المشتريات؛ المعلقة وفاشلة الترحيل بره أرقامها وأرصدة الموردين وظاهرة لوحدها. تجميع الصنف بقيمة سطوره الموزعة بعد خصم ومصاريف الفاتورة، وده اسم مختلف عن قيمة الفاتورة."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <Combobox id="purchases-group" className="w-48" label="التجميع" value={groupBy}
        onChange={value => update({ groupBy: value ?? 'invoice', sortBy: value === 'invoice' || !value ? 'invoiceDate' : 'value' })}
        options={[{ value: 'invoice', label: 'كل فاتورة لوحدها' }, { value: 'supplier', label: 'حسب المورد' },
          { value: 'item', label: 'حسب الصنف والوحدة' }, { value: 'employee', label: 'حسب الموظف' },
          { value: 'store', label: 'حسب المخزن' }, { value: 'status', label: 'حسب الحالة' },
          { value: 'payment', label: 'حسب طريقة الشراء' }]}
        placeholder="كل فاتورة لوحدها" searchPlaceholder="ابحث عن تجميع" />
      <R11PartyFilters idPrefix="purchases-analysis" filters={filters} update={update}
        canViewSuppliers={canSupplier} canViewEmployees={canEmployee} showProduct showEmployee />
      <Combobox id="purchases-status" className="w-48" label="حالة الفاتورة" value={filters.status ?? null}
        onChange={value => update({ status: value ?? undefined })}
        options={[{ value: '', label: 'المرحلة بس (الافتراضي)' }, { value: 'Posted', label: 'مرحلة' },
          { value: 'Held', label: 'معلقة' }, { value: 'PostingFailed', label: 'فشل ترحيلها' },
          { value: 'all', label: 'كل الحالات — مش كلها مشتريات مرحلة' }]}
        placeholder="المرحلة بس" searchPlaceholder="ابحث عن حالة" />
      <Combobox id="purchases-payment" className="w-40" label="طريقة الشراء" value={filters.paymentMode ?? null}
        onChange={value => update({ paymentMode: value ?? undefined })}
        options={[{ value: '', label: 'كل الطرق' }, { value: 'Cash', label: 'كاش' },
          { value: 'Partial', label: 'جزئي' }, { value: 'Credit', label: 'آجل' }]}
        placeholder="كل الطرق" searchPlaceholder="ابحث عن طريقة" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="تحليل المشتريات"
      period={`${request.from} — ${request.to} بتاريخ فاتورة المورد`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note={`${data.valueLabelAr}. المعلقة وفاشلة الترحيل لا تدخل المشتريات المرحلة ولا أرصدة الموردين. الكميات بالوحدة ومش بتتجمع عبر وحدات مختلفة.`}
      columns={displayedColumns} rows={output.printRows}
      totals={<span>{r9Number(totals!.invoiceCount)} فاتورة · القيمة {r9Money(totals!.valueText)} · مدفوع مسجل {r9Money(totals!.paidAmountText)} · قيمة المستلم المعروفة {r9Money(totals!.receivedValueKnownText)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل تحليل المشتريات" message="راجع الفترة والفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : totals && data ? <>
        <R9Kpis items={[
          { label: data.valueLabelAr, value: r9Money(totals.valueText), hint: `${r9Number(totals.invoiceCount)} فاتورة · ${r9Number(totals.lineCount)} سطر · كامل النتائج المطابقة` },
          { label: 'خصم السطور المعروف ونسبته', value: r9Money(totals.lineDiscountKnownText), hint: `من سعر جمهور معروف ${totals.listValueKnownText ?? r11Masked} ج.م · النسبة ${r11Percent(totals.discountPercentKnownText)}${totals.listUnknownLines > 0 ? ` · + ${r9Number(totals.listUnknownLines)} سطر غير محسوم` : ''}` },
          { label: 'خصم فواتير ومصاريف/شحن', value: r9Money(totals.chargesText), hint: `خصم فواتير ${totals.documentDiscountText ?? r11Masked} ج.م` },
          { label: 'مدفوع مسجل والمتبقي الحالي', value: r9Money(totals.paidAmountText), hint: `المتبقي على المستحقات ${totals.payableRemainingText ?? r11Masked} ج.م` },
          { label: 'قيمة المستلم المعروفة', value: r9Money(totals.receivedValueKnownText), hint: `${r9Number(totals.receiptCount)} استلام مرحل${totals.receivedUnknownLines > 0 ? ` · + ${r9Number(totals.receivedUnknownLines)} سطر تكلفته غير محسومة` : ''}` },
          { label: 'كمية مستلمة وبونص بالوحدة', value: r11Qty(totals.receivedQuantities), hint: `بونص ${r11Qty(totals.bonusQuantities)} بقيمة فعلية موزعة ${totals.bonusValueKnownText ?? r11Masked} ج.م` },
          { label: 'كاش / جزئي / آجل', value: `${r9Number(totals.cashCount)} / ${r9Number(totals.partialCount)} / ${r9Number(totals.creditCount)}`, hint: `قيمهم ${totals.cashValueText ?? r11Masked} / ${totals.partialValueText ?? r11Masked} / ${totals.creditValueText ?? r11Masked} ج.م` },
          { label: 'معلقة وفاشلة ترحيل الآن', value: `${r9Number(data.held.heldCount)} / ${r9Number(data.held.postingFailedCount)}`, hint: `قيمة المعلقة ${data.held.heldValueText ?? r11Masked} ج.م · أقدم معلقة ${data.held.oldestHeldAgeDays == null ? '—' : `${r9Number(data.held.oldestHeldAgeDays)} يوم`} · بره المشتريات المرحلة` },
        ]} />
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">{groupBy === 'invoice' ? 'فواتير الشراء' : 'المجموعات'}</h2>
              <p className="mt-1 text-xs text-muted-foreground">الإجماليات فوق لكامل النتائج المطابقة، مش الصفحة الحالية.{filters.productId && groupBy !== 'item' ? ' فلتر الصنف بيختار الفواتير اللي فيها الصنف، وقيمتها قيمة الفاتورة كلها.' : ''}</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? (groupBy === 'invoice' ? 'invoiceDate' : 'value'), direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.key} emptyTitle="مفيش مشتريات مطابقة" />
            : <EmptyState title="مفيش مشتريات مطابقة" description="غيّر الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل تحليل المشتريات…" description="بنحسب قيم الفواتير والاستلام والبونص." />}
  </ReportWorkspace>
}
