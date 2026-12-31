import { useState } from 'react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useCashPosition } from '../hooks/use-reports'
import type { CashPositionRow } from '../types/finance-r14.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9FilterSummary, r9GeneratedAt, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { r11ShiftDate } from '../components/SuppliersR11Shared'
import { R12Chips, R12Section } from '../components/ProductsR12Shared'
import { R14AccountFilter, R14AccountTypeFilter, R14Actions, R14StoreFilter, r14Masked, r14Money } from '../components/FinanceR14Shared'

export function CashPositionPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'closing' })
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
  const report = useCashPosition(request, Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<CashPositionRow>(request, {
    csv: reportsApi.exportCashPosition, excel: reportsApi.exportCashPositionExcel, pdf: reportsApi.exportCashPositionPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.cashPosition({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId
  const egp = data?.totalsByCurrency.find(x => x.currency === 'EGP')

  const columns: ColumnDef<CashPositionRow>[] = [
    { id: 'account', header: 'الحساب', sortable: true, width: '200px', cell: ({ row }) =>
      <span>{row.accountName}{row.isDefault ? ' · الافتراضي' : ''}
        <span className="block text-[11px] text-muted-foreground">{row.accountTypeLabelAr} · {row.storeNameAr} · {row.currency}{row.isActive ? '' : ' · موقوف'}</span></span> },
    { id: 'opening', header: 'رصيد أول الفترة', sortable: true, align: 'end', width: '130px', cell: ({ row }) => r14Money(row.openingText, row.currency) },
    { id: 'externalIn', header: 'داخل خارجي (قبل العكس)', sortable: true, align: 'end', width: '150px', cell: ({ row }) => r14Money(row.externalInText, row.currency) },
    { id: 'externalOut', header: 'خارج خارجي (قبل العكس)', sortable: true, align: 'end', width: '150px', cell: ({ row }) => r14Money(row.externalOutText, row.currency) },
    { id: 'internalNet', header: 'صافي التحويلات الداخلية', align: 'end', width: '160px', cell: ({ row }) =>
      <span>{r14Money(row.internalNetText, row.currency)}
        <span className="block text-[11px] text-muted-foreground">داخل {row.internalInText} · خارج {row.internalOutText}</span></span> },
    { id: 'reversals', header: 'صافي العكس', align: 'end', width: '120px', cell: ({ row }) => r14Money(row.reversalsNetText, row.currency) },
    ...(data?.includeOwnerCapital ? [
      { id: 'ownerCapital', header: 'صافي رأس مال المالك', align: 'end' as const, width: '150px', cell: ({ row }: { row: CashPositionRow }) => r14Money(row.ownerCapitalNetText, row.currency) },
    ] : []),
    { id: 'closing', header: 'رصيد آخر الفترة', sortable: true, align: 'end', width: '140px', cell: ({ row }) =>
      <span className={row.isNegative ? 'font-bold text-destructive' : 'font-bold'}>{r14Money(row.closingText, row.currency)}</span> },
    { id: 'undated', header: 'بدون تاريخ عمل (صافي)', align: 'end', width: '150px', cell: ({ row }) =>
      row.undatedCount ? <span>{r14Money(row.undatedNetText, row.currency)}<span className="block text-[11px] text-muted-foreground">{r9Number(row.undatedCount)} حركة</span></span> : '—' },
    { id: 'current', header: 'الرصيد الحالي الدفتري', sortable: true, align: 'end', width: '150px', cell: ({ row }) => r14Money(row.currentBookText, row.currency) },
    { id: 'exceptions', header: 'استثناءات', width: '220px', cell: ({ row }) =>
      row.exceptionLabelsAr.length
        ? <span className="text-[11px] font-semibold text-destructive">{row.exceptionLabelsAr.join(' · ')}</span>
        : <span className="text-muted-foreground">—</span> },
    { id: 'actions', header: 'إجراءات', width: '120px', cell: ({ row }) => <R14Actions actions={row.actions} /> },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="financial.cash-position" title="مركز النقدية وتقفيل الحسابات"
    purpose="كل حساب بنوعه وعملته لوحده: أول الفترة + داخل خارجي − خارج خارجي + صافي التحويلات الداخلية + صافي العكس + صافي رأس مال المالك = آخر الفترة. التحويلات الداخلية صافيها صفر لما الحسابين ظاهرين، والعملات المختلفة ما بتتجمعش، والحركات بدون تاريخ عمل ظاهرة لوحدها ومش بتتوزع على أيام. الرصيد الحالي الدفتري هو نفس رقم لوحة المالك لنفس الحسابات."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R14StoreFilter idPrefix="cash-position" filters={filters} update={update} />
      <R14AccountFilter idPrefix="cash-position" filters={filters} update={update} />
      <R14AccountTypeFilter idPrefix="cash-position" filters={filters} update={update} />
      <Combobox id="cash-position-status" className="w-40" label="حالة الحساب"
        value={filters.status ?? null} onChange={value => update({ status: value ?? undefined })}
        options={[{ value: '', label: 'الكل' }, { value: 'active', label: 'نشط' }, { value: 'inactive', label: 'موقوف' }]}
        placeholder="الكل" searchPlaceholder="ابحث عن حالة" />
      <Combobox id="cash-position-currency" className="w-36" label="العملة"
        value={filters.currency ?? null} onChange={value => update({ currency: value ?? undefined })}
        options={[{ value: '', label: 'كل العملات' }, { value: 'EGP', label: 'جنيه مصري EGP' }]}
        placeholder="كل العملات" searchPlaceholder="ابحث عن عملة" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="مركز النقدية وتقفيل الحسابات"
      period={`${request.from} — ${request.to} (${tz ?? 'Africa/Cairo'})`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="أول الفترة + داخل − خارج + صافي التحويلات + صافي العكس + صافي رأس مال المالك = آخر الفترة لكل حساب وعملة. العملات لا تُجمع."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>{data.totalsByCurrency.map(x => `${x.currency}: آخر الفترة ${x.closingText} · الحالي ${x.currentBookText}`).join(' · ')}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل مركز النقدية" message="راجع الفترة والفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R9Kpis items={[
          { label: 'رصيد آخر الفترة (EGP)', value: egp ? r14Money(egp.closingText) : '—', hint: egp ? `أول الفترة ${egp.openingText} · ${r9Number(egp.accountCount)} حساب` : 'مفيش حسابات EGP مطابقة' },
          { label: 'الرصيد الحالي الدفتري (EGP)', value: egp ? r14Money(egp.currentBookText) : '—', hint: 'نفس رقم لوحة المالك لنفس الحسابات، شامل بدون تاريخ عمل وبعد الفترة' },
          { label: 'صافي التحويلات الداخلية (EGP)', value: egp ? r14Money(egp.internalNetText) : '—', hint: egp ? `داخل ${egp.internalInText} · خارج ${egp.internalOutText} · الصافي صفر لما الحسابين ظاهرين` : undefined },
          { label: 'استثناءات محتاجة مراجعة', value: egp ? r9Number(egp.negativeAccountCount + egp.inactiveWithBalanceCount + egp.undatedCount + egp.unreconciledCount) : '—',
            hint: egp ? `سالب ${r9Number(egp.negativeAccountCount)} · موقوف فيه رصيد ${r9Number(egp.inactiveWithBalanceCount)} · بدون تاريخ ${r9Number(egp.undatedCount)} · غير متطابق خارجيًا ${r9Number(egp.unreconciledCount)}` : undefined },
        ]} />
        {!data.includeOwnerCapital && <p className="rounded-md border border-border px-3 py-2 text-xs text-muted-foreground">صافي رأس مال المالك {r14Masked} — محتاج صلاحية إدارة رأس مال المالك، ومش داخل في الداخل والخارج الخارجي.</p>}
        <R12Section title="المركز حسب نوع الحساب والعملة والحالة"
          hint="نفس تقسيمة لوحة المالك: درج وخزنة وإنستاباي وفودافون كاش ومحفظة وبنك وبطاقات، والنشط والموقوف وكل عملة لوحدهم.">
          <R12Chips items={data.byType.map(slice =>
            <span key={`${slice.accountType}-${slice.currency}-${slice.isActive}`}>
              {slice.accountTypeLabelAr} · {slice.currency} · {slice.isActive ? 'نشط' : 'موقوف'} ({r9Number(slice.accountCount)} حساب)
              {`: آخر الفترة ${slice.closingText} · الحالي ${slice.currentBookText}`}
            </span>)} />
          {data.totalsByCurrency.filter(x => x.currency !== 'EGP').map(total =>
            <p key={total.currency} className="text-[11px] text-muted-foreground">
              عملة {total.currency} لوحدها ومش متجمعة مع الجنيه: آخر الفترة {total.closingText} · الحالي {total.currentBookText} · {r9Number(total.accountCount)} حساب
            </p>)}
        </R12Section>
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">الحسابات</h2>
              <p className="mt-1 text-xs text-muted-foreground">إجماليات كامل الفلتر فوق، والجدول صفحة منه. دوس «كشف الحساب» تشوف حركات أي حساب.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'closing', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.accountId} emptyTitle="مفيش حسابات مطابقة" />
            : <EmptyState title="مفيش حسابات مطابقة" description="غيّر الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل مركز النقدية…" description="بنقفل كل حساب: أول الفترة والحركات وآخر الفترة." />}
  </ReportWorkspace>
}
