import { useState } from 'react'
import { Link } from 'react-router-dom'
import { ArrowUpRight } from 'lucide-react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useSuppliersReport } from '../hooks/use-reports'
import type { SupplierReportRow } from '../types/suppliers-r11.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { r11Masked, r11Percent, r11Qty, r11ShiftDate } from '../components/SuppliersR11Shared'

export function SuppliersReportPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'lastActivity' })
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
  const report = useSuppliersReport(request, Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canBalance = permissions.includes('purchases.financial.view')
  const canContact = canBalance
  const canCost = permissions.includes('reports.cost.view') || canBalance
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<SupplierReportRow>(request, {
    csv: reportsApi.exportSuppliersReport, excel: reportsApi.exportSuppliersReportExcel, pdf: reportsApi.exportSuppliersReportPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.suppliersReport({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId
  const when = (value?: string | null) => value ? r9DateTime(value, tz) : '—'

  const columns: ColumnDef<SupplierReportRow>[] = [
    { id: 'name', header: 'المورد', sortable: true, width: '200px', cell: ({ row }) => <span className="space-y-0.5">
      <Link to={`/reports/supplier-statement?supplierId=${row.id}`} className="inline-flex items-center gap-1 font-semibold text-primary hover:underline">{row.nameAr}<ArrowUpRight className="size-3.5" /></Link>
      <span className="block text-[11px] text-muted-foreground"><BidiText>{row.code}</BidiText></span></span> },
    { id: 'status', header: 'الحالة', width: '90px', cell: ({ row }) => row.lifecycleLabelAr },
    ...(canContact ? [{ id: 'contact', header: 'التواصل', width: '160px', cell: ({ row }: { row: SupplierReportRow }) =>
      <span><BidiText>{row.mobile ?? row.phone ?? row.telephone ?? '—'}</BidiText>{row.address ? <span className="block text-[11px] text-muted-foreground">{row.address}</span> : null}</span> }] : []),
    ...(canBalance ? [
      { id: 'dueTo', header: 'علينا للمورد', sortable: true, align: 'end' as const, width: '120px', cell: ({ row }: { row: SupplierReportRow }) => r9Money(row.dueToSupplierText) },
      { id: 'dueFrom', header: 'لنا عند المورد', sortable: true, align: 'end' as const, width: '125px', cell: ({ row }: { row: SupplierReportRow }) => r9Money(row.dueFromSupplierText) },
      { id: 'balance', header: 'الصافي واتجاهه', sortable: true, align: 'end' as const, width: '150px', cell: ({ row }: { row: SupplierReportRow }) =>
        <span>{r9Money(row.signedBalanceText)}<span className="block text-[11px] text-muted-foreground">{row.directionLabelAr}</span></span> },
      { id: 'limit', header: 'الحد الأقصى', align: 'end' as const, width: '120px', cell: ({ row }: { row: SupplierReportRow }) =>
        row.maxPayableLimitText == null ? 'بدون حد (مفتوح)' : r9Money(row.maxPayableLimitText) },
      { id: 'limitState', header: 'حالة الحد', width: '160px', cell: ({ row }: { row: SupplierReportRow }) => row.limitStateLabelAr ?? r11Masked },
      { id: 'utilization', header: 'استخدام الحد %', sortable: true, align: 'end' as const, width: '110px', cell: ({ row }: { row: SupplierReportRow }) =>
        <BidiText>{r11Percent(row.utilizationPercentText)}</BidiText> },
      { id: 'oldestAge', header: 'عمر أقدم رصيد', sortable: true, align: 'end' as const, width: '120px', cell: ({ row }: { row: SupplierReportRow }) =>
        row.oldestBalanceAgeDays == null ? '—' : `${r9Number(row.oldestBalanceAgeDays)} يوم` },
    ] : []),
    { id: 'lastPurchase', header: 'آخر شراء مرحل', width: '140px', cell: ({ row }) => when(row.lastPurchaseAtUtc) },
    ...(canBalance ? [
      { id: 'lastPayment', header: 'آخر دفعة', width: '140px', cell: ({ row }: { row: SupplierReportRow }) => when(row.lastPaymentAtUtc) },
      { id: 'lastRefund', header: 'آخر رد نقدي', width: '140px', cell: ({ row }: { row: SupplierReportRow }) => when(row.lastRefundAtUtc) },
    ] : []),
    { id: 'lastReturn', header: 'آخر مرتجع', width: '140px', cell: ({ row }) => when(row.lastReturnAtUtc) },
    { id: 'periodInvoices', header: 'فواتير الفترة', align: 'end', width: '100px', cell: ({ row }) => r9Number(row.periodInvoiceCount) },
    ...(canCost ? [
      { id: 'periodPurchases', header: 'مشتريات الفترة بتاريخ الفاتورة', sortable: true, align: 'end' as const, width: '170px', cell: ({ row }: { row: SupplierReportRow }) => r9Money(row.periodPurchasesValueText) },
      { id: 'periodReceivedValue', header: 'قيمة مستلم الفترة المعروفة', align: 'end' as const, width: '165px', cell: ({ row }: { row: SupplierReportRow }) =>
        <span>{r9Money(row.periodReceivedValueKnownText)}{row.periodReceivedUnknownLines > 0
          ? <span className="block text-[11px] text-muted-foreground">+ {r9Number(row.periodReceivedUnknownLines)} سطر تكلفته غير محسومة</span> : null}</span> },
    ] : []),
    { id: 'periodReceipts', header: 'استلامات الفترة', align: 'end', width: '110px', cell: ({ row }) => r9Number(row.periodReceiptCount) },
    ...(canBalance ? [
      { id: 'periodPaid', header: 'مدفوع على فواتير الفترة', align: 'end' as const, width: '150px', cell: ({ row }: { row: SupplierReportRow }) => r9Money(row.periodPaidOnInvoicesText) },
      { id: 'periodPayments', header: 'دفعات الفترة صافية بعد العكس', sortable: true, align: 'end' as const, width: '175px', cell: ({ row }: { row: SupplierReportRow }) =>
        <span>{r9Money(row.periodPaymentsNetText)}<span className="block text-[11px] text-muted-foreground">قبل العكس {row.periodPaymentsGrossText ?? r11Masked} · عكس {row.periodPaymentReversalsText ?? r11Masked}</span></span> },
      { id: 'periodRefunds', header: 'ردود نقدية في الفترة', align: 'end' as const, width: '145px', cell: ({ row }: { row: SupplierReportRow }) => r9Money(row.periodRefundsText) },
      { id: 'periodReturnCredit', header: 'رصيد دائن من مرتجعات الفترة', align: 'end' as const, width: '175px', cell: ({ row }: { row: SupplierReportRow }) => r9Money(row.periodReturnCreditText) },
    ] : []),
    { id: 'periodReturns', header: 'مرتجعات الفترة', align: 'end', width: '120px', cell: ({ row }) =>
      <span>{r9Number(row.periodReturnCount)}{row.periodUnresolvedReturns > 0
        ? <span className="block text-[11px] text-muted-foreground">منها {r9Number(row.periodUnresolvedReturns)} ماليتها غير محسومة</span> : null}</span> },
    { id: 'periodBonus', header: 'بونص مستلم في الفترة بالوحدة', width: '190px', cell: ({ row }) =>
      <span>{r11Qty(row.periodBonusQuantities)}
        {canCost && <span className="block text-[11px] text-muted-foreground">قيمته بالتكلفة الفعلية الموزعة {row.periodBonusValueKnownText ?? r11Masked} ج.م{row.periodBonusUnknownLines > 0 ? ` · + ${r9Number(row.periodBonusUnknownLines)} سطر غير محسوم` : ''}</span>}</span> },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))
  const totals = data?.totals

  return <ReportWorkspace reportId="suppliers.balances" title="الموردون وأرصدتهم"
    purpose="علينا ولنا بعد المقاصة داخل كل مورد لوحده كما في نهاية الفترة، فلا رصيد مورد يخفي دين مورد تاني — ونفس أرقام لوحة المالك. بدون حد يعني مفتوح، مش صفر ومش ممنوع. عمر الرصيد من تاريخ فاتورته أو ترحيله، مش تاريخ استحقاق."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <Combobox id="suppliers-status" className="w-40" label="حالة المورد" value={filters.status ?? null}
        onChange={value => update({ status: value ?? undefined })}
        options={[{ value: '', label: 'كل الموردين' }, { value: 'active', label: 'نشط' }, { value: 'inactive', label: 'غير نشط' }, { value: 'blocked', label: 'محظور' }]}
        placeholder="كل الموردين" searchPlaceholder="ابحث عن حالة" />
      {canBalance && <>
        <Combobox id="suppliers-direction" className="w-48" label="اتجاه الرصيد" value={filters.direction ?? null}
          onChange={value => update({ direction: value ?? undefined })}
          options={[{ value: '', label: 'كل الاتجاهات' }, { value: 'dueTo', label: 'علينا للمورد' }, { value: 'dueFrom', label: 'لنا عند المورد' }, { value: 'settled', label: 'خالص' }, { value: 'withBalance', label: 'له رصيد أي اتجاه' }]}
          placeholder="كل الاتجاهات" searchPlaceholder="ابحث عن اتجاه" />
        <Combobox id="suppliers-limit" className="w-48" label="حالة الحد" value={filters.limitState ?? null}
          onChange={value => update({ limitState: value ?? undefined })}
          options={[{ value: '', label: 'كل حالات الحد' }, { value: 'open', label: 'بدون حد (مفتوح)' }, { value: 'withLimit', label: 'له حد' }, { value: 'over', label: 'عدّى الحد' }, { value: 'near', label: 'قرب من الحد' }, { value: 'within', label: 'داخل الحد' }]}
          placeholder="كل حالات الحد" searchPlaceholder="ابحث عن حالة حد" />
      </>}
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="الموردون وأرصدتهم"
      period={`${request.from} — ${request.to} · الرصيد كما في نهاية ${data.balanceAsOf}`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="علينا ولنا بعد المقاصة داخل كل مورد. بدون حد يعني مفتوح. عمر الرصيد من تاريخ الفاتورة/الترحيل، مش استحقاق."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>{r9Number(totals!.supplierCount)} مورد · علينا {r9Money(totals!.dueToTotalText)} · لنا {r9Money(totals!.dueFromTotalText)} · الصافي {r9Money(totals!.netTotalText)} · مشتريات الفترة {r9Money(totals!.periodPurchasesValueText)}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل تقرير الموردين" message="راجع الفترة والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : totals ? <>
        <R9Kpis items={[
          { label: 'علينا للموردين (بعد مقاصة كل مورد)', value: r9Money(totals.dueToTotalText), hint: totals.dueToCount == null ? r11Masked : `${r9Number(totals.dueToCount)} مورد علينا له · كامل النتائج المطابقة` },
          { label: 'لنا عند الموردين', value: r9Money(totals.dueFromTotalText), hint: totals.dueFromCount == null ? r11Masked : `${r9Number(totals.dueFromCount)} مورد لنا عنده رصيد` },
          { label: 'الصافي (علينا − لنا)', value: r9Money(totals.netTotalText), hint: totals.settledCount == null ? r11Masked : `${r9Number(totals.settledCount)} مورد خالص` },
          { label: 'عدّى الحد / قرب من الحد', value: totals.overLimitCount == null ? '—' : `${r9Number(totals.overLimitCount)} / ${r9Number(totals.nearLimitCount ?? 0)}`, hint: totals.openLimitCount == null ? r11Masked : `${r9Number(totals.openLimitCount)} بدون حد مفتوح · ${r9Number(totals.withLimitCount ?? 0)} له حد` },
          { label: 'مشتريات الفترة بتاريخ الفاتورة', value: r9Money(totals.periodPurchasesValueText), hint: `${r9Number(totals.periodInvoiceCount)} فاتورة مرحلة · كل فاتورة مرة واحدة` },
          { label: 'دفعات الفترة صافية بعد العكس', value: r9Money(totals.periodPaymentsNetText), hint: `قبل العكس ${totals.periodPaymentsGrossText ?? r11Masked} · عكس ${totals.periodPaymentReversalsText ?? r11Masked}` },
          { label: 'مرتجعات الفترة ورصيدها الدائن', value: r9Money(totals.periodReturnCreditText), hint: `${r9Number(totals.periodReturnCount)} مرتجع · ${r9Number(totals.periodUnresolvedReturns)} ماليتها غير محسومة` },
          { label: 'بونص مستلم في الفترة', value: r11Qty(totals.periodBonusQuantities), hint: canCost ? `قيمته بالتكلفة الفعلية الموزعة ${totals.periodBonusValueKnownText ?? r11Masked} ج.م` : r11Masked },
        ]} />
        {totals.undatedPaymentCount > 0 && <p className="rounded-md border border-border bg-muted/40 px-3 py-2 text-xs">
          دفعات بدون تاريخ عمل مثبت في الفترة: {r9Number(totals.undatedPaymentCount)} بصافي {totals.undatedPaymentsNetText ?? r11Masked} ج.م — ظاهرة لوحدها ومش داخلة دفعات الفترة بتاريخ العمل.</p>}
        <section className="grid gap-2 lg:grid-cols-2">
          <Card><CardContent className="space-y-2 p-4"><h2 className="text-sm font-bold">أكبر علينا (من النتائج المطابقة)</h2>
            {data!.topCreditors?.length ? <div className="flex flex-wrap gap-1.5">{data!.topCreditors.map(entry =>
              <Link key={entry.id} to={`/reports/supplier-statement?supplierId=${entry.id}`} className="rounded-md bg-muted/60 px-2 py-1 text-xs tabular-nums hover:underline">{entry.nameAr} · {entry.amountText} ج.م</Link>)}</div>
              : <p className="text-xs text-muted-foreground">{canBalance ? 'مفيش علينا في النتائج.' : r11Masked}</p>}</CardContent></Card>
          <Card><CardContent className="space-y-2 p-4"><h2 className="text-sm font-bold">أكبر موردين في الفترة</h2>
            {data!.topSuppliers?.length ? <div className="flex flex-wrap gap-1.5">{data!.topSuppliers.map(entry =>
              <Link key={entry.id} to={`/reports/supplier-statement?supplierId=${entry.id}`} className="rounded-md bg-muted/60 px-2 py-1 text-xs tabular-nums hover:underline">{entry.nameAr} · {entry.amountText} ج.م</Link>)}</div>
              : <p className="text-xs text-muted-foreground">{canCost ? 'مفيش مشتريات في الفترة.' : r11Masked}</p>}</CardContent></Card>
        </section>
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">الموردون</h2>
              <p className="mt-1 text-xs text-muted-foreground">الإجماليات فوق لكامل النتائج المطابقة، مش الصفحة الحالية. دوس على المورد يفتح كشف حسابه.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data!.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data!.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'lastActivity', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.id} emptyTitle="مفيش موردين مطابقين" />
            : <EmptyState title="مفيش موردين مطابقين" description="غيّر الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data!.page ?? 1) - 1} pageSize={data!.pageSize} totalCount={data!.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل تقرير الموردين…" description="بنجهز الأرصدة ونشاط الفترة." />}
  </ReportWorkspace>
}
