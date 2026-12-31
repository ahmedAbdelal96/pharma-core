import { useState } from 'react'
import { Link } from 'react-router-dom'
import { ArrowUpRight } from 'lucide-react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useSupplierAging } from '../hooks/use-reports'
import type { SupplierAgingRow } from '../types/suppliers-r11.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { r11Masked } from '../components/SuppliersR11Shared'

export function SupplierAgingPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'oldestAge' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const businessDate = pharmacyTime.data?.businessDate ?? ''
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const request: ReportFilters = {
    ...filters,
    asOf: filters.asOf ?? (businessDate || undefined),
    search: deferredSearch || undefined,
  }
  const report = useSupplierAging(request, Boolean(request.asOf))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canBalance = permissions.includes('purchases.financial.view')
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<SupplierAgingRow>(request, {
    csv: reportsApi.exportSupplierAging, excel: reportsApi.exportSupplierAgingExcel, pdf: reportsApi.exportSupplierAgingPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.supplierAging({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId
  const bucketLabels = data?.buckets.map(bucket => bucket.labelAr) ?? ['0–30 يوم', '31–60 يوم', '61–90 يوم', '91–180 يوم', 'أكتر من 180 يوم']

  const columns: ColumnDef<SupplierAgingRow>[] = [
    { id: 'name', header: 'المورد', sortable: true, width: '200px', cell: ({ row }) => <span className="space-y-0.5">
      <Link to={`/reports/supplier-statement?supplierId=${row.id}`} className="inline-flex items-center gap-1 font-semibold text-primary hover:underline">{row.nameAr}<ArrowUpRight className="size-3.5" /></Link>
      <span className="block text-[11px] text-muted-foreground"><BidiText>{row.code}</BidiText></span></span> },
    { id: 'status', header: 'الحالة', width: '90px', cell: ({ row }) => row.lifecycleLabelAr },
    ...(canBalance ? [
      { id: 'direction', header: 'اتجاه الرصيد', width: '130px', cell: ({ row }: { row: SupplierAgingRow }) => row.directionLabelAr ?? r11Masked },
      { id: 'dueTo', header: 'علينا', sortable: true, align: 'end' as const, width: '110px', cell: ({ row }: { row: SupplierAgingRow }) => r9Money(row.dueToSupplierText) },
      { id: 'dueFrom', header: 'لنا عند المورد', sortable: true, align: 'end' as const, width: '125px', cell: ({ row }: { row: SupplierAgingRow }) => r9Money(row.dueFromSupplierText) },
      { id: 'balance', header: 'الصافي بإشارة', sortable: true, align: 'end' as const, width: '120px', cell: ({ row }: { row: SupplierAgingRow }) => r9Money(row.signedBalanceText) },
      { id: 'oldestAge', header: 'عمر أقدم رصيد', sortable: true, align: 'end' as const, width: '130px', cell: ({ row }: { row: SupplierAgingRow }) =>
        row.oldestBalanceAgeDays == null ? '—' : <span>{r9Number(row.oldestBalanceAgeDays)} يوم
          {row.oldestBalanceDate ? <span className="block text-[11px] text-muted-foreground">من {row.oldestBalanceDate}</span> : null}</span> },
      { id: 'buckets', header: 'علينا حسب العمر', width: '340px', cell: ({ row }: { row: SupplierAgingRow }) =>
        <span className="text-xs">{bucketLabels.map((label, index) =>
          `${label}: ${row.dueToBucketsText[index] ?? r11Masked}`).join(' · ')}</span> },
    ] : []),
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="suppliers.aging" title="أعمار أرصدة الموردين"
    purpose="علينا ولنا منفصلين حسب عمر الرصيد الصافي بعد مقاصة كل مورد، وإجمالياتها تطابق لوحة المالك وتقرير الموردين لنفس التاريخ. العمر من تاريخ فاتورة المورد أو ترحيل الرصيد، ومش تاريخ استحقاق ولا متأخرات."
    filters={filters}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod={false}
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <label className="grid gap-0.5 text-[11px] font-medium text-muted-foreground">كما في تاريخ
        <input aria-label="كما في تاريخ" type="date" className="h-9 max-w-36 rounded-md border border-input bg-background px-1.5 text-xs text-foreground"
          value={request.asOf ?? ''} max={businessDate || undefined}
          onChange={event => update({ asOf: event.target.value || undefined })} /></label>
      <Combobox id="supplier-aging-status" className="w-40" label="حالة المورد" value={filters.status ?? null}
        onChange={value => update({ status: value ?? undefined })}
        options={[{ value: '', label: 'كل الموردين' }, { value: 'active', label: 'نشط' }, { value: 'inactive', label: 'غير نشط' }, { value: 'blocked', label: 'محظور' }]}
        placeholder="كل الموردين" searchPlaceholder="ابحث عن حالة" />
      {canBalance && <Combobox id="supplier-aging-direction" className="w-48" label="اتجاه الرصيد" value={filters.direction ?? null}
        onChange={value => update({ direction: value ?? undefined })}
        options={[{ value: '', label: 'كل الاتجاهات' }, { value: 'dueTo', label: 'علينا للمورد' }, { value: 'dueFrom', label: 'لنا عند المورد' }, { value: 'settled', label: 'خالص' }, { value: 'withBalance', label: 'له رصيد أي اتجاه' }]}
        placeholder="كل الاتجاهات" searchPlaceholder="ابحث عن اتجاه" />}
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="أعمار أرصدة الموردين"
      period={`كما في ${data.asOf}`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="العمر من تاريخ الفاتورة/ترحيل الرصيد الصافي، مش تاريخ استحقاق. علينا ولنا منفصلين بعد مقاصة كل مورد."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>علينا {r9Money(data.dueToTotalText)} · لنا {r9Money(data.dueFromTotalText)} · الصافي {r9Money(data.netTotalText)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل أعمار أرصدة الموردين" message="راجع التاريخ والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R9Kpis items={[
          { label: `علينا كما في ${data.asOf}`, value: r9Money(data.dueToTotalText), hint: data.dueToSupplierCount == null ? r11Masked : `${r9Number(data.dueToSupplierCount)} مورد علينا له` },
          { label: 'لنا عند الموردين', value: r9Money(data.dueFromTotalText), hint: data.dueFromSupplierCount == null ? r11Masked : `${r9Number(data.dueFromSupplierCount)} مورد لنا عنده` },
          { label: 'الصافي (علينا − لنا)', value: r9Money(data.netTotalText), hint: 'الاتجاهين ظاهرين ومش بيخفوا بعض' },
          ...data.buckets.map(bucket => ({
            label: `علينا ${bucket.labelAr}`,
            value: r9Money(bucket.dueToAmountText),
            hint: bucket.dueToSupplierCount == null ? r11Masked : `${r9Number(bucket.dueToSupplierCount)} مورد · لنا في نفس العمر ${bucket.dueFromAmountText ?? r11Masked} ج.م`,
          })),
        ]} />
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">الموردون حسب عمر الرصيد</h2>
              <p className="mt-1 text-xs text-muted-foreground">الأقدم رصيدًا الأول افتراضيًا. دوس على المورد يفتح كشف حسابه.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'oldestAge', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.id} emptyTitle="مفيش موردين مطابقين" />
            : <EmptyState title="مفيش موردين مطابقين" description="غيّر التاريخ أو الفلاتر." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل أعمار الأرصدة…" description="بنحسب عمر الرصيد الصافي لكل مورد." />}
  </ReportWorkspace>
}
