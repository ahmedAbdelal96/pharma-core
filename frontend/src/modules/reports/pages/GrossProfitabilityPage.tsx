import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Button, Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useProfitability, useProfitabilityLines } from '../hooks/use-reports'
import type { ProfitabilityLine, ProfitabilityRow } from '../types/profitability-r15.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { PAYMENT_METHOD_OPTIONS, R9Kpis, R9PartyFilters, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { r11ShiftDate } from '../components/SuppliersR11Shared'
import { R14Actions, r14Masked } from '../components/FinanceR14Shared'

const DIMENSION_OPTIONS = [
  { value: 'item', label: 'حسب الصنف والوحدة' }, { value: 'customer', label: 'حسب العميل' },
  { value: 'supplier', label: 'حسب مورد طبقة التكلفة' }, { value: 'employee', label: 'حسب الموظف' },
  { value: 'store', label: 'حسب المخزن' }, { value: 'batch', label: 'حسب التشغيلة والصلاحية' },
  { value: 'payment', label: 'حسب طريقة الدفع' }, { value: 'invoice', label: 'حسب الفاتورة' },
]
const BASIS_OPTIONS = [
  { value: 'event', label: 'أساس فترة الحدوث: بيع الفترة ومرتجعات وتكلفة حدثت في الفترة' },
  { value: 'cohort', label: 'أساس فترة البيع (كوhort): مرتجعات الفواتير دي حتى الآن مهما كان تاريخها' },
]

export function GrossProfitabilityPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'net', dimension: 'item', basis: 'event' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const businessDate = pharmacyTime.data?.businessDate ?? ''
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const [linesPage, setLinesPage] = useState(1)
  const request: ReportFilters = {
    ...filters, dimension: filters.dimension ?? 'item', basis: filters.basis ?? 'event',
    from: filters.from ?? (businessDate ? r11ShiftDate(businessDate, -29) : undefined),
    to: filters.to ?? (businessDate || undefined), search: deferredSearch || undefined,
  }
  const report = useProfitability(request, Boolean(request.from && request.to))
  const lines = useProfitabilityLines(
    { ...request, page: linesPage, pageSize: 25, sortBy: 'activity', sortDirection: 'desc' },
    Boolean(request.from && request.to && filters.groupKey))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<ProfitabilityRow>(request, {
    csv: reportsApi.exportProfitability, excel: reportsApi.exportProfitabilityExcel, pdf: reportsApi.exportProfitabilityPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.profitability({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId
  const includeCost = data?.includeCost ?? permissions.includes('reports.cost.view')
  const totals = data?.totals
  const maskedOr = (value?: string | null) => value == null
    ? <span className="text-muted-foreground">{includeCost ? 'غير محسوم' : r14Masked}</span> : r9Money(value)
  const percent = (value?: string | null) => value == null
    ? <span className="text-muted-foreground">{includeCost ? 'غير محسوم' : r14Masked}</span>
    : <span className="tabular-nums">{value}%</span>
  const money = (id: string, header: string, pick: (row: ProfitabilityRow) => string | null | undefined): ColumnDef<ProfitabilityRow> =>
    ({ id, header, sortable: true, align: 'end', width: '135px', cell: ({ row }) => maskedOr(pick(row)) })
  const columns: ColumnDef<ProfitabilityRow>[] = [
    { id: 'label', header: data?.dimensionLabelAr ?? 'التجميع', sortable: true, width: '220px', cell: ({ row }) =>
      <span>{row.label}{row.subLabel && <span className="block text-[11px] text-muted-foreground">{row.subLabel}</span>}
        {!row.profitComplete && row.incompleteReasonsAr.length > 0 &&
          <span className="block text-[11px] text-muted-foreground">{row.incompleteReasonsAr.join(' · ')}</span>}</span> },
    { id: 'invoices', header: 'فواتير · سطور', sortable: true, align: 'end', width: '110px',
      cell: ({ row }) => <span className="tabular-nums">{r9Number(row.invoiceCount)} · {r9Number(row.saleLineCount)}</span> },
    { id: 'gross', header: 'قيمة الأصناف قبل الخصم', sortable: true, align: 'end', width: '140px', cell: ({ row }) => r9Money(row.grossProductText) },
    { id: 'discount', header: 'الخصم المسجل', sortable: true, align: 'end', width: '120px', cell: ({ row }) => r9Money(row.discountText) },
    { id: 'net', header: 'صافي الأصناف بعد المرتجعات', sortable: true, align: 'end', width: '155px', cell: ({ row }) =>
      <span>{r9Money(row.productNetAfterReturnsText)}
        <span className="block text-[11px] text-muted-foreground">قبل المرتجع {row.productNetText} · مرتجع {row.returnsCommercialText}</span></span> },
    { id: 'service', header: 'إيراد خدمات منفصل', sortable: true, align: 'end', width: '130px', cell: ({ row }) =>
      row.serviceIncomeText == null ? <span className="text-muted-foreground">مش منسوب للتجميع ده</span> : r9Money(row.serviceIncomeText) },
    ...(includeCost ? [
      money('cogs', 'صافي تكلفة البضاعة المعروفة', row => row.netCogsKnownText),
      { id: 'coverage', header: 'تغطية التكلفة', sortable: true, align: 'end', width: '110px',
        cell: ({ row }: { row: ProfitabilityRow }) => percent(row.coveragePercentText) } as ColumnDef<ProfitabilityRow>,
      money('profit', 'مجمل الربح', row => row.grossProfitText),
      { id: 'margin', header: 'هامش مجمل الربح', sortable: true, align: 'end', width: '120px',
        cell: ({ row }: { row: ProfitabilityRow }) => percent(row.marginPercentText) } as ColumnDef<ProfitabilityRow>,
    ] : []),
    { id: 'activity', header: 'آخر نشاط', sortable: true, width: '125px', cell: ({ row }) => row.lastActivityUtc
      ? new Intl.DateTimeFormat('ar-EG', { dateStyle: 'short', timeZone: tz ?? 'Africa/Cairo' }).format(new Date(row.lastActivityUtc)) : '—' },
    { id: 'actions', header: 'إجراءات', width: '175px', cell: ({ row }) =>
      <span className="flex flex-wrap items-center gap-1">
        <Button type="button" variant="outline" size="sm" onClick={() => { setLinesPage(1); update({ groupKey: row.key }) }}>سطور البيع</Button>
        <R14Actions actions={row.actions} />
      </span> },
  ]
  const columnOptions = columns.map(c => ({ id: c.id, label: typeof c.header === 'string' ? c.header : c.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(c => c.id)
  const displayedColumns = columns.filter(c => selectedColumns.includes(c.id))
  const lineColumns: ColumnDef<ProfitabilityLine>[] = [
    { id: 'invoice', header: 'الفاتورة', width: '110px', cell: ({ row }) =>
      <span>{r9Number(row.invoiceNumber)}<span className="block text-[11px] text-muted-foreground">{row.businessDate}</span></span> },
    { id: 'product', header: 'الصنف', width: '205px', cell: ({ row }) =>
      <span>{row.productNameAr}<span className="block text-[11px] text-muted-foreground">{row.quantityText} {row.unitNameAr} · {row.storeNameAr}
        {row.customerNameAr ? ` · ${row.customerNameAr}` : ''}{row.employeeName ? ` · ${row.employeeName}` : ''}</span></span> },
    { id: 'gross', header: 'قبل الخصم', align: 'end', width: '110px', cell: ({ row }) => r9Money(row.grossText) },
    { id: 'discount', header: 'خصم السطر · خصم الفاتورة', align: 'end', width: '160px', cell: ({ row }) =>
      <span className="tabular-nums">{row.lineDiscountText} · {row.invoiceDiscountText}
        <span className="block text-[11px] text-muted-foreground">الإجمالي {row.discountText}</span></span> },
    { id: 'net', header: 'صافي الصنف', align: 'end', width: '120px', cell: ({ row }) =>
      <span>{r9Money(row.productNetText)}<span className="block text-[11px] text-muted-foreground">مرتجع {row.returnsCommercialText}</span></span> },
    ...(includeCost ? [
      { id: 'cogs', header: 'صافي التكلفة المعروفة', align: 'end', width: '140px',
        cell: ({ row }: { row: ProfitabilityLine }) => maskedOr(row.netCogsKnownText) } as ColumnDef<ProfitabilityLine>,
      { id: 'profit', header: 'مجمل الربح', align: 'end', width: '120px',
        cell: ({ row }: { row: ProfitabilityLine }) => maskedOr(row.grossProfitText) } as ColumnDef<ProfitabilityLine>,
    ] : []),
    { id: 'layer', header: 'مورد طبقة التكلفة · التشغيلة', width: '195px', cell: ({ row }) =>
      <span>{row.supplierNameAr ?? 'مورد غير معروف'}
        <span className="block text-[11px] text-muted-foreground">{row.batchReference ?? 'بدون تشغيلة مسجلة'}
          {row.expiryDate ? ` · صلاحية ${row.expiryDate}` : ''} · {row.costStatusLabelAr}</span></span> },
    { id: 'actions', header: 'إجراءات', width: '110px', cell: ({ row }) => <R14Actions actions={row.actions} /> },
  ]
  return <ReportWorkspace reportId="sales.profitability" title="الربحية"
    purpose="مجمل ربح الأصناف حسب الصنف والعميل ومورد طبقة التكلفة والموظف والمخزن والتشغيلة والصلاحية وطريقة الدفع والفاتورة. إيراد الخدمات (زي الحقن) منفصل ومش داخل صافي الأصناف ولا مجمل الربح، ومش بيتنسب للصنف أو المورد أو التشغيلة. الربح والهامش بيتحجبوا لو التكلفة أو المرتجع غير محسوم. أساس فترة الحدوث بيطابق نتيجة التشغيل ولوحة المالك لنفس الفترة، وأساس فترة البيع بيجيب مرتجعات فواتير الفترة حتى الآن مهما كان تاريخها."
    filters={{ ...filters, from: request.from, to: request.to }} onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <Combobox id="profitability-dimension" className="w-52" label="التجميع" value={String(request.dimension)}
        onChange={value => update({ dimension: (value ?? 'item') as ReportFilters['dimension'], groupKey: undefined })}
        options={DIMENSION_OPTIONS} placeholder="حسب الصنف والوحدة" searchPlaceholder="ابحث عن تجميع" />
      <Combobox id="profitability-basis" className="w-72" label="أساس الربحية" value={request.basis ?? 'event'}
        onChange={value => update({ basis: value === 'cohort' ? 'cohort' : 'event', groupKey: undefined })}
        options={BASIS_OPTIONS} placeholder="أساس فترة الحدوث" searchPlaceholder="ابحث عن أساس" />
      <R9PartyFilters idPrefix="profitability" filters={filters} update={update}
        canViewCustomers={permissions.includes('customers.view')}
        canViewEmployees={permissions.includes('employees.list.view') || permissions.includes('reports.employee.view')} />
      {permissions.includes('suppliers.view') && <Combobox id="profitability-supplier" className="w-52" label="مورد طبقة التكلفة"
        value={filters.supplierId ?? null} onChange={value => update({ supplierId: value ?? undefined })}
        asyncSearch={async term => (await reportsApi.supplierOptions(term, filters.supplierId)).map(s => ({ value: s.id, label: s.nameAr, description: s.code }))}
        placeholder="كل الموردين" searchPlaceholder="ابحث بالاسم أو الكود" emptyMessage="مفيش موردين مطابقين" />}
      <Combobox id="profitability-product" className="w-52" label="الصنف"
        value={filters.productId ?? null} onChange={value => update({ productId: value ?? undefined })}
        asyncSearch={async term => (await reportsApi.productOptions(term, filters.productId)).map(p => ({ value: p.id, label: p.nameAr, description: p.nameEn ?? undefined }))}
        placeholder="كل الأصناف" searchPlaceholder="ابحث عن صنف" emptyMessage="مفيش أصناف مطابقة" />
      <Combobox id="profitability-payment" className="w-48" label="طريقة الدفع"
        value={filters.paymentMethod ?? null} onChange={value => update({ paymentMethod: value ?? undefined })}
        options={[{ value: '', label: 'كل طرق الدفع' }, ...PAYMENT_METHOD_OPTIONS]}
        placeholder="كل طرق الدفع" searchPlaceholder="ابحث عن طريقة دفع" />
    </div>}
    printDocument={output.printRows && data && totals ? <ReportPrintDocument title={`الربحية — ${data.dimensionLabelAr}`}
      period={`${request.from} — ${request.to} (${tz ?? 'Africa/Cairo'})`}
      filters={`${data.basisLabelAr} · ${r9FilterSummary(filters, deferredSearch)}`} generatedAt={r9GeneratedAt(tz)}
      note="إيراد الخدمات منفصل عن صافي الأصناف ومجمل الربح. الربح المحجوب يعني تكلفة أو مرتجع غير محسوم، مش صفر."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>صافي أصناف بعد المرتجعات {totals.productNetAfterReturnsText} · خدمات {totals.serviceIncomeText}
        {includeCost && totals.grossProfitText ? ` · مجمل ربح ${totals.grossProfitText}` : ' · مجمل الربح غير محسوم أو محجوب'} EGP</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل الربحية" message="راجع الفترة والفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data && totals ? <>
        <p className="rounded-md border border-border px-3 py-2 text-xs text-muted-foreground">
          {data.basisLabelAr} · {data.dimensionLabelAr}
          {!totals.serviceAttributable && ' · إيراد الخدمات ظاهر في الإجمالي بس ومش منسوب للتجميع ده'}
          {!includeCost && ` · التكلفة والربح والهامش والتغطية ${r14Masked}`}
        </p>
        <R9Kpis items={[
          { label: 'صافي الأصناف بعد المرتجعات', value: r9Money(totals.productNetAfterReturnsText),
            hint: `قبل المرتجع ${totals.productNetText} · مرتجع تجاري ${totals.returnsCommercialText}` },
          { label: 'إيراد خدمات منفصل', value: r9Money(totals.serviceIncomeText), hint: 'زي الحقن؛ مش داخل صافي الأصناف ولا مجمل الربح' },
          { label: 'صافي مبيعات شامل الخدمات', value: r9Money(totals.netSalesIncludingServiceText),
            hint: 'نفس تعريف صافي مبيعات لوحة المالك وتفاصيل المبيعات لنفس الفترة' },
          { label: 'مجمل الربح', value: maskedOr(totals.grossProfitText),
            hint: totals.grossProfitText ? `هامش ${totals.marginPercentText ?? '—'}% · تغطية تكلفة ${totals.coveragePercentText ?? '—'}%`
              : totals.incompleteReasonsAr.join(' · ') || 'غير محسوم' },
        ]} />
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">الربحية {data.dimensionLabelAr}</h2>
              <p className="mt-1 text-xs text-muted-foreground">إجماليات كامل الفلتر فوق، والجدول صفحة منه مرتبة من السيرفر. «سطور البيع» بتوري الفواتير وخصم السطر وخصم الفاتورة ومورد طبقة التكلفة.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'net', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.key} emptyTitle="مفيش ربحية مطابقة" />
            : <EmptyState title="مفيش ربحية مطابقة" description="غيّر الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
        {filters.groupKey && <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">سطور البيع للمجموعة المختارة</h2>
              <p className="mt-1 text-xs text-muted-foreground">
                {lines.data ? `${lines.data.basisLabelAr} · صافي أصناف ${lines.data.productNetText} · مرتجع ${lines.data.returnsCommercialText}` : 'جاري تحميل السطور…'}</p></div>
            <Button type="button" variant="outline" size="sm" onClick={() => update({ groupKey: undefined })}>إغلاق التفاصيل</Button>
          </div>
          {lines.isError ? <ErrorState title="تعذر تحميل سطور البيع" message="راجع الفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void lines.refetch()} />
            : lines.data?.items.length
              ? <DataTable columns={lineColumns} data={lines.data.items} isLoading={lines.isLoading} error={null}
                  getRowId={row => `${row.saleId}-${row.productId}-${row.costLayerId ?? ''}`} emptyTitle="مفيش سطور" />
              : <EmptyState title="مفيش سطور للمجموعة دي" description="غيّر المجموعة أو الفلاتر." />}
          {lines.data && <Pagination pageIndex={(lines.data.page ?? 1) - 1} pageSize={lines.data.pageSize}
            totalCount={lines.data.totalCount} onPageChange={page => setLinesPage(page + 1)} onPageSizeChange={() => undefined} />}
          <p className="px-4 pb-4 text-xs text-muted-foreground">لمتابعة النقدية شوف{' '}
            <Link className="font-medium text-primary hover:underline" to="/reports/profit-cash-bridge">جسر نتيجة التشغيل إلى النقدية</Link>.</p>
        </CardContent></Card>}
      </> : <EmptyState title="جاري تحميل الربحية…" description="بنحسب صافي الأصناف والخدمات والتكلفة المعروفة والربح من غير ما نحوّل المجهول لصفر." />}
  </ReportWorkspace>
}
