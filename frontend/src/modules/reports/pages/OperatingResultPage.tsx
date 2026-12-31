import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Card, CardContent, DataTable, EmptyState, ErrorState, Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useOperatingPeriod } from '../hooks/use-reports'
import type { OperatingCategoryRow, OperatingComponent } from '../types/profitability-r15.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { r11ShiftDate } from '../components/SuppliersR11Shared'
import { R14Actions, r14Masked } from '../components/FinanceR14Shared'

export function OperatingResultPage() {
  const { filters, replaceFilters, update, search, setSearch } = useR9Filters({ sortBy: 'amount' })
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const businessDate = pharmacyTime.data?.businessDate ?? ''
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const request: ReportFilters = {
    ...filters,
    from: filters.from ?? (businessDate ? `${businessDate.slice(0, 8)}01` : undefined),
    to: filters.to ?? (businessDate || undefined),
    search: deferredSearch || undefined,
  }
  const report = useOperatingPeriod(request, Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<OperatingCategoryRow>(request, {
    csv: reportsApi.exportOperatingPeriod, excel: reportsApi.exportOperatingPeriodExcel, pdf: reportsApi.exportOperatingPeriodPdf,
    fetchPage: (page, pageSize, signal) => reportsApi.operatingPeriod({ ...request, page, pageSize }, signal)
      .then(result => ({ items: result.categories, totalCount: result.totalCategoryCount })),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId
  const current = data?.current
  const previous = data?.previous
  const maskedOr = (value?: string | null, masked = false) => value == null
    ? <span className="text-muted-foreground">{masked ? r14Masked : 'غير محسوم'}</span> : r9Money(value)

  const componentColumns: ColumnDef<OperatingComponent>[] = [
    { id: 'component', header: 'البند', width: '240px', cell: ({ row }) =>
      <span>{row.labelAr}<span className="block text-[11px] text-muted-foreground">{row.basisLabelAr}</span>
        {row.unavailableReasonAr && <span className="block text-[11px] text-muted-foreground">{row.unavailableReasonAr}</span>}</span> },
    { id: 'amount', header: 'القيمة', align: 'end', width: '150px', cell: ({ row }) => maskedOr(row.amountText) },
    { id: 'classification', header: 'التصنيف', width: '130px', cell: ({ row }) => row.classification },
    { id: 'drill', header: 'التفاصيل', width: '120px', cell: ({ row }) => row.drillPath
      ? <Link className="font-medium text-primary hover:underline" to={row.drillPath}>افتح التفاصيل</Link> : '—' },
  ]
  const columns: ColumnDef<OperatingCategoryRow>[] = [
    { id: 'category', header: 'فئة المصروف / الدخل', sortable: true, width: '220px', cell: ({ row }) =>
      <span>{row.nameAr}<span className="block text-[11px] text-muted-foreground">{row.kindLabelAr} · {row.code}</span></span> },
    { id: 'kind', header: 'النوع', sortable: true, width: '120px', cell: ({ row }) => row.kindLabelAr },
    { id: 'amount', header: 'الصافي في الفترة', sortable: true, align: 'end', width: '150px', cell: ({ row }) => r9Money(row.netAmountText) },
    { id: 'documents', header: 'مستندات · قيود', sortable: true, align: 'end', width: '130px',
      cell: ({ row }) => <span className="tabular-nums">{r9Number(row.documentCount)} · {r9Number(row.entryCount)}</span> },
    { id: 'actions', header: 'إجراءات', width: '130px', cell: ({ row }) => <R14Actions actions={row.actions} /> },
  ]
  const columnOptions = columns.map(c => ({ id: c.id, label: typeof c.header === 'string' ? c.header : c.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(c => c.id)
  const displayedColumns = columns.filter(c => selectedColumns.includes(c.id))

  return <ReportWorkspace reportId="financial.operating-result" title="نتيجة تشغيل الفترة"
    purpose="نتيجة تشغيل يوم أو أسبوع أو فترة مخصصة أو شهر كامل بنفس التعريف: صافي الأصناف بعد مرتجعات فترة الحدوث + إيراد الخدمات المنفصل − صافي تكلفة البضاعة − المصروفات المصنفة − رسوم الدفع على الصيدلية مرة واحدة − المرتبات المستحقة للفترة − الهالك المعروف + الدخل التشغيلي الآخر. المرتب المدفوع نقدًا مش بيتحسب مصروف تاني، والعكوسات بتتحسب في فترة تاريخها. لو التكلفة أو المرتجع أو الهالك أو المرتب غير محسوم، النتيجة بتتحجب بسبب واضح بدل رقم ناقص. الشهر الكامل بيطابق تعريف نتيجة الشهر القديم."
    filters={{ ...filters, from: request.from, to: request.to }} onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    printDocument={output.printRows && data && current ? <ReportPrintDocument title="نتيجة تشغيل الفترة"
      period={`${request.from} — ${request.to} (${tz ?? 'Africa/Cairo'})`}
      filters={r9FilterSummary(filters, deferredSearch)} generatedAt={r9GeneratedAt(tz)}
      note="المرتب المستحق مصروف مرة واحدة والمدفوع نقدًا للمطابقة بس. النتيجة المحجوبة تعني بند غير محسوم، مش صفر."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>نتيجة التشغيل {current.operatingResultText ?? 'غير محسومة أو محجوبة'} EGP · {data.previousLabelAr}: {previous?.operatingResultText ?? 'غير محسومة'}</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل نتيجة التشغيل" message="راجع الفترة والفلاتر والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data && current ? <>
        <p className="rounded-md border border-border px-3 py-2 text-xs text-muted-foreground">
          {data.periodLabelAr} · المقارنة: {data.previousLabelAr}
          {previous ? ` (${previous.from} — ${previous.to})` : ''}
          {!data.includeCost && ` · التكلفة ومجمل الربح ونتيجة التشغيل ${r14Masked}`}
          {!data.includeSalaries && ` · تفاصيل المرتبات ${r14Masked}`}
        </p>
        <R9Kpis items={[
          { label: 'صافي الأصناف بعد المرتجعات', value: r9Money(current.productNetText),
            hint: `خدمات منفصلة ${current.serviceIncomeText} · مرتجع فترة الحدوث ${current.returnsCommercialText}` },
          { label: 'مجمل الربح', value: maskedOr(current.grossProfitText, !data.includeCost),
            hint: current.grossProfitText ? `هامش ${current.marginPercentText ?? '—'}% · تكلفة معروفة ${current.knownNetCogsText ?? '—'}`
              : current.incompleteReasonsAr.join(' · ') || 'غير محسوم' },
          { label: 'مصروفات ورسوم ومرتبات مستحقة', value: r9Money(current.totalExpensesText),
            hint: `مصروفات مصنفة ${current.classifiedExpensesText} · رسوم دفع ${current.pharmacyFeesText} · مرتبات مستحقة ${current.salaryAccruedText ?? r14Masked} · مدفوع نقدًا ${current.salaryPaidInPeriodText ?? r14Masked} مش مصروف تاني` },
          { label: 'نتيجة التشغيل', value: maskedOr(current.operatingResultText, !data.includeCost),
            hint: current.operatingResultText
              ? `${data.previousLabelAr}: ${previous?.operatingResultText ?? 'غير محسومة'}`
              : current.incompleteReasonsAr.join(' · ') || 'غير محسومة' },
        ]} />
        <Card><CardContent className="space-y-3 p-0">
          <div className="px-4 pt-4"><h2 className="text-sm font-bold">بنود نتيجة التشغيل وأساس كل بند</h2>
            <p className="mt-1 text-xs text-muted-foreground">كل بند من مصدره الأصلي في السيرفر، والرابط بيفتح التفاصيل اللي وراه. الهالك المعروف {current.knownLossesText ?? r14Masked} والدخل التشغيلي الآخر {current.otherOperatingIncomeText}.</p></div>
          <DataTable columns={componentColumns} data={data.components} isLoading={report.isLoading} error={null}
            getRowId={row => row.key} emptyTitle="مفيش بنود" />
        </CardContent></Card>
        <Card><CardContent className="space-y-3 p-0">
          <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
            <div><h2 className="text-sm font-bold">المصروفات والدخل حسب الفئة</h2>
              <p className="mt-1 text-xs text-muted-foreground">مرتبة ومصفحة من السيرفر، والإجماليات فوق لكامل الفترة. جرّب يوم واحد أو أسبوع من محدد الفترة فوق، والشهر الكامل بيطابق النتيجة الشهرية القديمة.</p></div>
            {report.isFetching && <span role="status" className="text-xs text-muted-foreground">تحديث النتائج…</span>}
          </div>
          {data.categories.length || report.isLoading
            ? <DataTable columns={displayedColumns} data={data.categories} isLoading={report.isLoading} error={null}
                sort={{ columnId: filters.sortBy ?? 'amount', direction: filters.sortDirection ?? 'desc' }}
                onSortChange={sort => update({ sortBy: sort.columnId, sortDirection: sort.direction })}
                getRowId={row => row.categoryId} emptyTitle="مفيش فئات مطابقة" />
            : <EmptyState title="مفيش فئات مطابقة" description="غيّر الفترة أو البحث." />}
          <Pagination pageIndex={(data.page ?? 1) - 1} pageSize={data.pageSize} totalCount={data.totalCategoryCount}
            onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
          <p className="px-4 pb-4 text-xs text-muted-foreground">ليه النتيجة غير النقدية؟ شوف{' '}
            <Link className="font-medium text-primary hover:underline"
              to={`/reports/profit-cash-bridge?from=${request.from}&to=${request.to}`}>جسر نتيجة التشغيل إلى النقدية</Link>
            {' '}لنفس الفترة. {businessDate && <>آخر يوم عمل معروف {businessDate}، وأسبوع من {r11ShiftDate(businessDate, -6)}.</>}</p>
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل نتيجة التشغيل…" description="بنحسب صافي الأصناف والخدمات والتكلفة والمصروفات والمرتبات المستحقة والهالك." />}
  </ReportWorkspace>
}
