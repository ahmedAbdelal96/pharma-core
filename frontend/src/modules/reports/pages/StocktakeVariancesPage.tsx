import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useStocktakeVariances } from '../hooks/use-reports'
import type { StocktakeVarianceRow } from '../types/inventory-r13.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9DateTime, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { R11PartyFilters, r11ShiftDate } from '../components/SuppliersR11Shared'
import { R12ProductPicker, R12Chips, R12Section } from '../components/ProductsR12Shared'
import { r13Masked, r13Unknown } from '../components/InventoryR13Shared'

export function StocktakeVariancesPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'counted' })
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
  const report = useStocktakeVariances(request, Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canEmployee = permissions.includes('employees.list.view') || permissions.includes('reports.employee.view')
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<StocktakeVarianceRow>(request, {
    csv: reportsApi.exportStocktakeVariances, excel: reportsApi.exportStocktakeVariancesExcel, pdf: reportsApi.exportStocktakeVariancesPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.stocktakeVariances({ ...request, page, pageSize }, signal),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId

  const columns: ColumnDef<StocktakeVarianceRow>[] = [
    { id: 'counted', header: 'وقت ترحيل الجرد', sortable: true, width: '150px', cell: ({ row }) => r9DateTime(row.countedAtUtc, tz) },
    { id: 'session', header: 'جلسة الجرد', width: '170px', cell: ({ row }) =>
      <span><Link to={row.sessionPath} className="font-medium text-primary hover:underline">{row.sessionKindLabelAr}</Link>
        <span className="block text-[11px] text-muted-foreground">{row.sessionStatusLabelAr} · {row.storeNameAr}</span></span> },
    { id: 'product', header: 'الصنف', sortable: true, width: '210px', cell: ({ row }) =>
      <span>{row.productNameAr}{row.itemCode ? <span className="block text-[11px] text-muted-foreground">كود <BidiText>{row.itemCode}</BidiText></span> : null}</span> },
    { id: 'unit', header: 'الوحدة المرجعية', width: '120px', cell: ({ row }) => row.referenceUnitNameAr },
    { id: 'expected', header: 'المتوقع قبل الجرد', align: 'end', width: '140px', cell: ({ row }) => <BidiText>{row.expectedText}</BidiText> },
    { id: 'countedQty', header: 'المعدود فعليًا', align: 'end', width: '140px', cell: ({ row }) => <BidiText>{row.countedText}</BidiText> },
    { id: 'variance', header: 'فرق الجرد', sortable: true, align: 'end', width: '170px', cell: ({ row }) =>
      <span><BidiText>{row.varianceText}</BidiText> {row.referenceUnitNameAr}
        <span className="block text-[11px] text-muted-foreground">
          {row.varianceKind === 'shortage' ? 'عجز جرد' : row.varianceKind === 'overage' ? 'زيادة جرد' : 'مطابق'}
          {' · بكل صلاحية: '}{row.lines.map(line =>
            `${line.afterExpiryDate ?? line.beforeExpiryDate ?? 'بدون صلاحية مثبتة'}: متوقع ${line.expectedText} ← معدود ${line.countedText}${line.componentsText ? ` (${line.componentsText})` : ''}`).join(' · ')}
        </span></span> },
    ...(data?.includeCost ? [
      { id: 'varianceValue', header: 'قيمة فرق معروفة', align: 'end' as const, width: '170px', cell: ({ row }: { row: StocktakeVarianceRow }) =>
        <span>{row.knownVarianceValueText == null ? r13Unknown : r9Money(row.knownVarianceValueText)}
          {row.varianceValueStatusLabelAr ? <span className="block text-[11px] text-muted-foreground">{row.varianceValueStatusLabelAr}</span> : null}</span> },
    ] : []),
    { id: 'salesDuringCount', header: 'مبيعات وقت الجرد (منفصلة)', width: '190px', cell: ({ row }) =>
      <span>{row.salesDuringCountText}
        <span className="block text-[11px] text-muted-foreground">{r9Number(row.salesDuringCountMovements)} حركة بيع مرحلة، مش داخلة في فرق الجرد</span></span> },
    ...(data?.includeEmployee ? [
      { id: 'employee', header: 'اللي جرد', width: '140px', cell: ({ row }: { row: StocktakeVarianceRow }) => row.countedByName ?? 'غير مسجل' },
    ] : []),
    { id: 'status', header: 'روابط', width: '150px', cell: ({ row }) =>
      <span className="flex flex-wrap gap-1">
        <Link to={row.sessionPath} className="rounded-md bg-muted/60 px-1.5 py-0.5 text-[11px] font-medium text-primary hover:underline">الجلسة</Link>
        <Link to={row.movementCardPath} className="rounded-md bg-muted/60 px-1.5 py-0.5 text-[11px] font-medium text-primary hover:underline">كارت الحركة</Link>
      </span> },
  ]
  const columnOptions = columns.map(column => ({ id: column.id, label: typeof column.header === 'string' ? column.header : column.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(column => column.id)
  const displayedColumns = columns.filter(column => selectedColumns.includes(column.id))

  return <ReportWorkspace reportId="inventory.stocktake-variances" title="فروق الجرد"
    purpose="المتوقع هو رصيد السيستم لحظة ترحيل الجرد، والمعدود هو اللي اتعد فعليًا بكل صلاحية وتشغيلة وبوحدات طبيعية زي علب وشرايط وأقراص. مبيعات وقت الجرد خصمت المتوقع أصلًا فبتظهر منفصلة ومش بتتحسب فرق جرد. قيمة الفرق من دليل تكلفة حركة الجرد بس، وغير المحسوم مش بصفر. الكميات الإجمالية بوحدة كل صنف المرجعية فهي للمراجعة مش جمع وحدات واحدة."
    filters={{ ...filters, from: request.from, to: request.to }}
    onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <R12ProductPicker idPrefix="stocktake-variances" filters={filters} update={update} />
      <R11PartyFilters idPrefix="stocktake-variances" filters={filters} update={update}
        canViewSuppliers={false} canViewEmployees={canEmployee} showSupplier={false} showEmployee />
      <Combobox id="stocktake-variances-variance" className="w-44" label="اتجاه الفرق"
        value={filters.variance ?? null} onChange={value => update({ variance: value ?? undefined })}
        options={[{ value: '', label: 'كل الفروق' }, { value: 'shortage', label: 'عجز بس' },
          { value: 'overage', label: 'زيادة بس' }, { value: 'zero', label: 'مطابق بس' }]}
        placeholder="كل الفروق" searchPlaceholder="ابحث عن اتجاه" />
      <Combobox id="stocktake-variances-status" className="w-48" label="حالة الجرد"
        value={filters.status ?? null} onChange={value => update({ status: value ?? undefined })}
        options={[{ value: 'posted', label: 'مرحل بس (الافتراضي)' }, { value: 'superseded', label: 'مستبدل بإعادة جرد' },
          { value: 'all', label: 'مرحل ومستبدل' }]}
        placeholder="مرحل بس" searchPlaceholder="ابحث عن حالة" />
    </div>}
    printDocument={output.printRows && data ? <ReportPrintDocument title="فروق الجرد"
      period={`${request.from} — ${request.to} (${tz ?? 'Africa/Cairo'})`} filters={r9FilterSummary(filters, deferredSearch)}
      generatedAt={r9GeneratedAt(tz)} note="مبيعات وقت الجرد منفصلة عن فرق الجرد. قيمة الفرق المعروفة من دليل تكلفة حركة الجرد فقط."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>عجز {r9Number(data.totals.shortageItemCount)} · زيادة {r9Number(data.totals.overageItemCount)} · مطابق {r9Number(data.totals.zeroVarianceItemCount)} · قيمة فرق صافية معروفة {data.includeCost ? data.totals.knownNetVarianceValueText ?? r13Unknown : r13Masked}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل فروق الجرد" message="راجع الفترة والفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        <R9Kpis items={[
          { label: 'أصناف اتجردت مطابقة للفلتر', value: r9Number(data.totals.itemCount), hint: `${r9Number(data.totals.productCount)} صنف · ${r9Number(data.totals.sessionCount)} جلسة` },
          { label: 'عجز / زيادة / مطابق', value: `${r9Number(data.totals.shortageItemCount)} / ${r9Number(data.totals.overageItemCount)} / ${r9Number(data.totals.zeroVarianceItemCount)}`,
            hint: `كمية عجز ${data.totals.shortageQuantityText} · زيادة ${data.totals.overageQuantityText} بوحدة كل صنف المرجعية` },
          { label: 'قيمة فرق صافية معروفة', value: data.includeCost ? (data.totals.knownNetVarianceValueText == null ? r13Unknown : r9Money(data.totals.knownNetVarianceValueText)) : r13Masked,
            hint: data.includeCost ? `عجز ${data.totals.knownShortageValueText ?? r13Unknown} · زيادة ${data.totals.knownOverageValueText ?? r13Unknown} · غير محسومة القيمة ${r9Number(data.totals.unknownValueItemCount ?? 0)}` : 'محتاجة صلاحية تكلفة' },
          { label: 'لسه ما اتجردش / جلسات مفتوحة', value: `${r9Number(data.totals.uncountedProductCount)} / ${r9Number(data.totals.openSessionCount)}`,
            hint: `مبيعات وقت الجرد منفصلة: ${data.totals.salesDuringCountText}` },
        ]} />
        <R12Section title="جلسات الجرد: النطاق والإنجاز والعمر"
          hint="اللي لسه ما اتجردش من نطاق الجرد الكامل، والجلسة المفتوحة بعمرها ونسبة إنجازها.">
          <R12Chips items={data.sessions.map(session =>
            <span key={session.sessionId}>
              <Link to={session.sessionPath} className="font-medium text-primary hover:underline">{session.sessionKindLabelAr}</Link>
              {` — ${session.storeNameAr} · ${session.sessionStatusLabelAr}${session.isOpen ? ` · مفتوحة من ${r9Number(session.ageDays)} يوم` : ''}`}
              {` · نطاق ${r9Number(session.scopeProductCount)} · اتجرد ${r9Number(session.countedProductCount)} · باقي ${r9Number(session.uncountedProductCount)}`}
              {session.completionPercentText ? ` · إنجاز ${session.completionPercentText}%` : ''}
            </span>)} />
        </R12Section>
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">فروق الأصناف بكل صلاحية</h2>
              <p className="mt-1 text-xs text-muted-foreground">الأحدث الأول افتراضيًا. المتوقع والمعدود بكل صلاحية ظاهرين في عمود الفرق مع مكونات العد الطبيعية.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.items.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.items} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'counted', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.itemId} emptyTitle="مفيش فروق جرد مطابقة" />
            : <EmptyState title="مفيش فروق جرد مطابقة" description="غيّر الفترة أو الفلاتر." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل فروق الجرد…" description="بنقارن المتوقع بالمعدود بكل صلاحية." />}
  </ReportWorkspace>
}
