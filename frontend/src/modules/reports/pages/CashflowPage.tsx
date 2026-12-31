import { useState } from 'react'
import { Card, CardContent, DataTable, EmptyState, ErrorState, Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useCashflow } from '../hooks/use-reports'
import type { CashflowRow } from '../types/finance-r14.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9FilterSummary, r9GeneratedAt, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { r11ShiftDate } from '../components/SuppliersR11Shared'
import { R12Chips, R12Section } from '../components/ProductsR12Shared'
import { R14AccountFilter, R14AccountTypeFilter, R14Actions, R14StoreFilter, r14Masked, r14Money } from '../components/FinanceR14Shared'

export function CashflowPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'net' })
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
  const report = useCashflow(request, Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<CashflowRow>(request, {
    csv: reportsApi.exportCashflow, excel: reportsApi.exportCashflowExcel, pdf: reportsApi.exportCashflowPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.cashflow({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId
  const egp = data?.totalsByCurrency.find(x => x.currency === 'EGP')

  const money = (id: string, header: string, pick: (row: CashflowRow) => string | null | undefined): ColumnDef<CashflowRow> =>
    ({ id, header, align: 'end', width: '140px', cell: ({ row }) => r14Money(pick(row), row.currency) })
  const columns: ColumnDef<CashflowRow>[] = [
    { id: 'account', header: 'الحساب', sortable: true, width: '190px', cell: ({ row }) =>
      <span>{row.accountName}<span className="block text-[11px] text-muted-foreground">{row.accountTypeLabelAr} · {row.storeNameAr} · {row.currency}{row.isActive ? '' : ' · موقوف'}</span></span> },
    money('saleTender', 'تسوية بيع فورية (مش مبيعات)', row => row.saleTenderText),
    money('collections', 'تحصيلات عملاء (مش مبيعات)', row => row.collectionsText),
    money('otherIncome', 'إيراد آخر', row => row.otherIncomeText),
    money('supplierRefunds', 'رد من موردين', row => row.supplierRefundsText),
    money('deposits', 'إيداعات نقدية', row => row.depositsText),
    money('refunds', 'مردودات لعملاء', row => row.refundsText),
    money('supplierPayments', 'دفعات لموردين (مش مشتريات)', row => row.supplierPaymentsText),
    money('expenses', data?.includeSalaries ? 'مصروفات (من غير مرتبات)' : 'مصروفات شاملة المرتبات', row => row.expensesText),
    ...(data?.includeSalaries ? [money('salariesPaid', 'مرتبات مدفوعة نقدًا', row => row.salariesPaidText)] : []),
    money('fees', 'رسوم دفع', row => row.paymentFeesText),
    money('withdrawals', 'سحوبات نقدية', row => row.withdrawalsText),
    { id: 'transfersNet', header: 'صافي التحويلات الداخلية', align: 'end', width: '160px', cell: ({ row }) =>
      <span>{r14Money(row.transfersNetText, row.currency)}
        <span className="block text-[11px] text-muted-foreground">داخل {row.transfersInText} · خارج {row.transfersOutText}</span></span> },
    ...(data?.includeOwnerCapital ? [money('ownerCapital', 'صافي رأس مال المالك', row => row.ownerCapitalNetText)] : []),
    { id: 'net', header: 'صافي التغير من غير رأس مال المالك', sortable: true, align: 'end', width: '180px', cell: ({ row }) =>
      <span className="font-bold">{r14Money(row.netExcludingOwnerCapitalText, row.currency)}</span> },
    { id: 'actions', header: 'إجراءات', width: '120px', cell: ({ row }) => <R14Actions actions={row.actions} /> },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="financial.cashflow" title="التدفق النقدي"
    purpose="نقدية دخلت وخرجت فعلًا في الفترة، كل بند صافي بعد عكسه المؤرخ في الفترة. التحصيل مش مبيعات، وتسوية البيع الفورية مش إيراد، والدفعة للمورد مش مشتريات ولا مصروف، والمرتب المدفوع نقدًا غير مصروف المرتبات اللي هو الاستحقاق المجهز. التحويلات الداخلية إجمالي وصافيها صفر مجمعة، ورأس مال المالك لوحده بره التشغيل."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R14StoreFilter idPrefix="cashflow" filters={filters} update={update} />
      <R14AccountFilter idPrefix="cashflow" filters={filters} update={update} />
      <R14AccountTypeFilter idPrefix="cashflow" filters={filters} update={update} />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="التدفق النقدي"
      period={`${request.from} — ${request.to} (${tz ?? 'Africa/Cairo'})`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="كل بند صافي بعد عكسه في الفترة. التحصيل مش مبيعات والدفعة للمورد مش مشتريات والتحويلات الداخلية صافيها صفر مجمعة."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>{data.totalsByCurrency.map(x => `${x.currency}: صافي من غير رأس مال المالك ${x.netExcludingOwnerCapitalText}`).join(' · ')}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل التدفق النقدي" message="راجع الفترة والفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R9Kpis items={[
          { label: 'تحصيلات عملاء في الفترة (EGP)', value: egp ? r14Money(egp.collectionsText) : '—', hint: egp ? `${r9Number(egp.collectionCount)} تحصيل · نفس رقم لوحة المالك · مش مبيعات` : undefined },
          { label: 'تسوية بيع فورية (EGP)', value: egp ? r14Money(egp.saleTenderText) : '—', hint: 'نقدي ودفع فوري اتسوى وقت البيع، مش قيمة المبيعات' },
          { label: 'دفعات لموردين (EGP)', value: egp ? r14Money(egp.supplierPaymentsText) : '—', hint: 'نقدية اتدفعت، مش قيمة المشتريات ولا مصروف' },
          { label: 'صافي التغير من غير رأس مال المالك (EGP)', value: egp ? r14Money(egp.netExcludingOwnerCapitalText) : '—',
            hint: egp ? `تحويلات داخلية إجمالي ${egp.transfersGrossText} وصافي ${egp.transfersNetText}` : undefined },
        ]} />
        {(!data.includeOwnerCapital || !data.includeSalaries) && <p className="rounded-md border border-border px-3 py-2 text-xs text-muted-foreground">
          {!data.includeOwnerCapital && <>صافي رأس مال المالك {r14Masked} ومش داخل في صافي التغير المعروض. </>}
          {!data.includeSalaries && <>تفصيل المرتبات المدفوعة {r14Masked}، والمصروفات المعروضة شاملة المرتبات.</>}
        </p>}
        {egp && egp.undatedCount > 0 && <p className="rounded-md border border-border px-3 py-2 text-xs text-muted-foreground">
          حركات بدون تاريخ عمل ومش داخلة في الفترة: {r9Number(egp.undatedCount)} حركة · داخل {egp.undatedInText} · خارج {egp.undatedOutText} · صافي {egp.undatedNetText} EGP
        </p>}
        <R12Section title="التدفق اليومي"
          hint="كل يوم عمل لوحده: داخل وخارج خارجي وصافي التحويلات وصافي التغير من غير رأس مال المالك، بكل عملة لوحدها.">
          <R12Chips items={data.daily.map(day =>
            <span key={`${day.businessDate}-${day.currency}`}>
              {day.businessDate} · {day.currency}: داخل {day.externalInText} − خارج {day.externalOutText}
              {` · تحويلات صافي ${day.transfersNetText} · صافي ${day.netExcludingOwnerCapitalText} (${r9Number(day.movementCount)} حركة)`}
            </span>)} />
        </R12Section>
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">التدفق حسب الحساب</h2>
              <p className="mt-1 text-xs text-muted-foreground">إجماليات كامل الفلتر فوق، والجدول صفحة منه. صافي التغير بيطابق فرق آخر الفترة وأولها في مركز النقدية لنفس الحسابات والفترة.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'net', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.accountId} emptyTitle="مفيش حسابات مطابقة" />
            : <EmptyState title="مفيش حسابات مطابقة" description="غيّر الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل التدفق النقدي…" description="بنصنف حركات الفترة: تحصيل وبيع فوري ودفعات ومصروفات وتحويلات." />}
  </ReportWorkspace>
}
