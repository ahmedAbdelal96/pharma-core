import { useState } from 'react'
import { Link } from 'react-router-dom'
import { ArrowUpRight } from 'lucide-react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useSupplierStatement } from '../hooks/use-reports'
import type { SupplierStatementRow } from '../types/suppliers-r11.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { R11PartyFilters, r11Masked, r11ShiftDate } from '../components/SuppliersR11Shared'

export function SupplierStatementPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'occurred' })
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
  const report = useSupplierStatement(request, Boolean(request.from && request.to && filters.supplierId))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canBalance = permissions.includes('purchases.financial.view')
  const canAccount = permissions.includes('reports.financial.view') && permissions.includes('cash.summary.view')
  const canEmployee = permissions.includes('employees.list.view') || permissions.includes('reports.employee.view')
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<SupplierStatementRow>(request, {
    csv: reportsApi.exportSupplierStatement, excel: reportsApi.exportSupplierStatementExcel, pdf: reportsApi.exportSupplierStatementPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.supplierStatement({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<SupplierStatementRow>[] = [
    { id: 'occurred', header: 'وقت الحركة', sortable: true, width: '160px', cell: ({ row }) =>
      <span>{r9DateTime(row.occurredAtUtc, tz)}
        <span className="block text-[11px] text-muted-foreground">{row.isUndated
          ? 'بدون تاريخ عمل مثبت'
          : row.businessDate ? `يوم العمل ${row.businessDate}` : ''}</span></span> },
    { id: 'kind', header: 'نوع الحركة', width: '210px', cell: ({ row }) => row.labelAr },
    { id: 'document', header: 'المستند', width: '150px', cell: ({ row }) =>
      row.documentNumber == null ? '—'
        : (row.kind === 'purchase' || row.kind === 'adjustmentIncrease') && row.documentId
          ? <Link to={`/purchases/${row.documentId}`} className="inline-flex items-center gap-1 font-semibold text-primary hover:underline">فاتورة <BidiText>{row.documentNumber}</BidiText><ArrowUpRight className="size-3.5" /></Link>
          : <BidiText>{row.documentNumber}</BidiText> },
    ...(canBalance ? [
      { id: 'documentTotal', header: 'قيمة المستند', align: 'end' as const, width: '120px', cell: ({ row }: { row: SupplierStatementRow }) => r9Money(row.documentTotalText) },
      { id: 'effect', header: 'أثرها على علينا', sortable: true, align: 'end' as const, width: '130px', cell: ({ row }: { row: SupplierStatementRow }) => r9Money(row.effectText) },
      { id: 'runningBalance', header: 'الرصيد الجاري', sortable: true, align: 'end' as const, width: '160px', cell: ({ row }: { row: SupplierStatementRow }) =>
        <span>{r9Money(row.runningBalanceText)}<span className="block text-[11px] text-muted-foreground">{row.runningDirectionLabelAr}</span></span> },
    ] : []),
    { id: 'method', header: 'الطريقة', width: '130px', cell: ({ row }) => row.methodLabelAr ?? '—' },
    ...(canAccount ? [{ id: 'account', header: 'الحساب', width: '140px', cell: ({ row }: { row: SupplierStatementRow }) => row.accountName ?? '—' }] : []),
    ...(canEmployee ? [{ id: 'employee', header: 'الموظف', width: '140px', cell: ({ row }: { row: SupplierStatementRow }) => row.employeeName ?? '—' }] : []),
    ...(canBalance ? [{ id: 'detail', header: 'التفاصيل', width: '280px', cell: ({ row }: { row: SupplierStatementRow }) => row.detailAr ?? '—' }] : []),
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="suppliers.statement" title="كشف حساب مورد"
    purpose="رصيد أول الفترة وبعده كل حركة بترتيب وقت ترحيلها: شراء كاش وآجل وجزئي، دفعات، مرتجعات، ردود نقدية، تسويات وعكس. فاتورة الكاش بتظهر ودفعتها بعدها على طول، فلا زيادة صافية في علينا. الرصيد الجاري محسوب زمنيًا تصاعديًا مهما كان ترتيب العرض."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport && filters.supplierId ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R11PartyFilters idPrefix="supplier-statement" filters={filters} update={update}
        canViewSuppliers canViewEmployees={false} showStore={false} />
      <Combobox id="supplier-statement-kind" className="w-56" label="نوع الحركة" value={filters.kind ?? null}
        onChange={value => update({ kind: value ?? undefined })}
        options={[{ value: '', label: 'كل الحركات' }, { value: 'purchase', label: 'فواتير شراء' },
          { value: 'payment', label: 'دفعات للمورد' }, { value: 'returnCredit', label: 'مرتجعات — رصيد دائن' },
          { value: 'refund', label: 'ردود نقدية من المورد' }, { value: 'reversal', label: 'عكس دفعات وردود' },
          { value: 'opening', label: 'رصيد أول المدة المعتمد' },
          { value: 'adjustmentIncrease', label: 'تسويات زيادة بعد تعديل فاتورة' },
          { value: 'adjustmentDecrease', label: 'تسويات تخفيض' }, { value: 'otherPayable', label: 'مستحقات أخرى' }]}
        placeholder="كل الحركات" searchPlaceholder="ابحث عن نوع حركة" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title={`كشف حساب ${data.supplierNameAr}`}
      period={`${request.from} — ${request.to}`} filters={r9FilterSummary(filters, deferredSearch, `المورد: ${data.supplierNameAr} (${data.supplierCode})`)}
      generatedAt={r9GeneratedAt(tz)} note="الأثر الموجب يزود علينا والسالب ينقصه. فاتورة الكاش ودفعتها بلا زيادة صافية في علينا. الرصيد الجاري محسوب زمنيًا تصاعديًا."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>أول الفترة {r9Money(data.openingBalanceText)} · أثر حركات الفترة {r9Money(data.periodEffectText)} · آخر الفترة {r9Money(data.closingBalanceText)} ({data.closingDirectionLabelAr ?? r11Masked})</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {!filters.supplierId
      ? <EmptyState title="اختار مورد الأول" description="ابحث بالاسم أو الكود من فلتر المورد فوق، وهيظهر كشف حسابه كامل." />
      : report.isError ? <ErrorState title="تعذر تحميل كشف حساب المورد" message="راجع الفترة والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R9Kpis items={[
          { label: `رصيد أول الفترة — ${data.supplierNameAr}`, value: r9Money(data.openingBalanceText), hint: `${data.supplierCode} · ${data.lifecycleLabelAr}` },
          { label: 'زيادات الفترة على علينا', value: r9Money(data.periodIncreaseText), hint: 'فواتير وتسويات زيادة وردود وعكس دفعات' },
          { label: 'نقصان الفترة من علينا', value: r9Money(data.periodDecreaseText), hint: 'دفعات ومرتجعات وتسويات تخفيض وعكس ردود' },
          { label: 'رصيد آخر الفترة', value: r9Money(data.closingBalanceText), hint: data.closingDirectionLabelAr ?? r11Masked },
          { label: 'حركات الفترة', value: r9Number(data.periodEventCount), hint: 'قبل فلتر النوع والبحث' },
          { label: 'الحد الأقصى وحالته', value: data.maxPayableLimitText == null ? (canBalance ? 'بدون حد (مفتوح)' : '—') : r9Money(data.maxPayableLimitText), hint: data.limitStateLabelAr ?? r11Masked },
          { label: 'تواصل المورد', value: data.mobile ?? data.phone ?? '—', hint: canBalance ? 'من بيانات المورد' : r11Masked },
          { label: 'أثر حركات الفترة الصافي', value: r9Money(data.periodEffectText), hint: 'آخر الفترة ناقص أولها' },
        ]} />
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">حركات {data.supplierNameAr}</h2>
              <p className="mt-1 text-xs text-muted-foreground">الأحدث الأول افتراضيًا، والرصيد الجاري محسوب من الأقدم للأحدث. دوس على رقم الفاتورة يفتحها.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'occurred', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.id} emptyTitle="مفيش حركات مطابقة" />
            : <EmptyState title="مفيش حركات مطابقة" description="غيّر الفترة أو نوع الحركة." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل كشف الحساب…" description="بنرتب حركات المورد والرصيد الجاري." />}
  </ReportWorkspace>
}
