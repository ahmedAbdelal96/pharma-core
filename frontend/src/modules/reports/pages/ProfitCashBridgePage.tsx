import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Card, CardContent, DataTable, EmptyState, ErrorState } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useProfitCashBridge } from '../hooks/use-reports'
import type { BridgeLine } from '../types/profitability-r15.types'
import { ReportWorkspace, useReportSearch } from '../components/ReportWorkspace'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { R9Kpis, r9FilterSummary, r9GeneratedAt, r9Money, r9Number, useR9Filters, useR9Output } from '../components/SalesR9Shared'
import { r11ShiftDate } from '../components/SuppliersR11Shared'
import { r14Masked } from '../components/FinanceR14Shared'

export function ProfitCashBridgePage() {
  const { filters, replaceFilters, search, setSearch } = useR9Filters()
  const deferredSearch = useReportSearch(search)
  const pharmacyTime = usePharmacyTime()
  const businessDate = pharmacyTime.data?.businessDate ?? ''
  const [visibleColumns, setVisibleColumns] = useState<string[] | null>(null)
  const request: ReportFilters = {
    ...filters,
    from: filters.from ?? (businessDate ? r11ShiftDate(businessDate, -29) : undefined),
    to: filters.to ?? (businessDate || undefined),
  }
  const report = useProfitCashBridge(request, Boolean(request.from && request.to))
  const permissions = useCurrentUser().data?.permissions ?? []
  const canExport = permissions.includes('reports.export.standard') && permissions.includes('reports.export.sensitive')
  const output = useR9Output<BridgeLine>(request, {
    csv: reportsApi.exportProfitCashBridge, excel: reportsApi.exportProfitCashBridgeExcel, pdf: reportsApi.exportProfitCashBridgePdf,
    fetchPage: (_page, _pageSize, signal) => reportsApi.profitCashBridge(request, signal)
      .then(result => ({ items: [...result.lines, ...result.cashFacts], totalCount: result.lines.length + result.cashFacts.length })),
  })
  const data = report.data
  const tz = data?.timeZoneId ?? pharmacyTime.data?.timeZoneId
  const value = (text?: string | null) => text == null
    ? <span className="text-muted-foreground">غير متاح</span> : r9Money(text)

  const columns: ColumnDef<BridgeLine>[] = [
    { id: 'line', header: 'البند', width: '250px', cell: ({ row }) =>
      <span>{row.labelAr}<span className="block text-[11px] text-muted-foreground">{row.explanationAr}</span></span> },
    { id: 'amount', header: 'الأثر على النقدية', align: 'end', width: '150px', cell: ({ row }) => value(row.amountText) },
    { id: 'classification', header: 'التصنيف', width: '150px', cell: ({ row }) => row.classificationLabelAr },
    { id: 'actions', header: 'التفاصيل', width: '120px', cell: ({ row }) => row.drillPath
      ? <Link className="font-medium text-primary hover:underline" to={row.drillPath}>افتح التفاصيل</Link> : '—' },
  ]
  const columnOptions = columns.map(c => ({ id: c.id, label: typeof c.header === 'string' ? c.header : c.id }))
  const selectedColumns = visibleColumns ?? columnOptions.map(c => c.id)
  const displayedColumns = columns.filter(c => selectedColumns.includes(c.id))

  return <ReportWorkspace reportId="financial.profit-cash-bridge" title="من نتيجة التشغيل إلى النقدية"
    purpose="جسر بيشرح الفرق بين نتيجة التشغيل وتغير النقدية الفعلي في نفس الفترة: تغير أرصدة العملاء والموردين والمخزون لو موثوق، وتوقيت المرتبات والرسوم، والإيداعات والسحوبات والأرصدة الافتتاحية ورأس مال المالك. كل بند متصنف حقيقة مسجلة أو مشتق من حقائق أو غير متاح، والفرق غير المفسر ظاهر دايمًا ومش بيتدفن ولا بيتصفر. تغير النقدية بيطابق التدفق النقدي ومركز النقدية لنفس الفترة، والتحصيل مش مبيعات والدفعة للمورد مش مصروف. النفقات الرأسمالية غير متاحة لأن النظام معندوش تصنيف موثوق ليها."
    filters={{ ...filters, from: request.from, to: request.to }} onFiltersChange={replaceFilters}
    search={search} onSearchChange={setSearch} showPeriod
    columnOptions={columnOptions} visibleColumns={selectedColumns} onVisibleColumnsChange={setVisibleColumns}
    actions={canExport ? <ReportOutputMenu sensitive onCsv={output.onCsv} onExcel={output.onExcel} onPdf={output.onPdf} onPrint={output.onPrint} disabled={output.busy || !data} /> : undefined}
    printDocument={output.printRows && data ? <ReportPrintDocument title="من نتيجة التشغيل إلى النقدية"
      period={`${request.from} — ${request.to} (${tz ?? 'Africa/Cairo'})`}
      filters={r9FilterSummary(filters, deferredSearch)} generatedAt={r9GeneratedAt(tz)}
      note="كل بند متصنف حقيقة أو مشتق أو غير متاح، والفرق غير المفسر ظاهر. التحصيل مش مبيعات والدفعة للمورد مش مصروف."
      columns={displayedColumns} rows={output.printRows}
      totals={<span>{data.cashChangeLabelAr} {data.cashChangeText} · مفسر {data.explainedChangeText ?? 'غير متاح'} · غير مفسر {data.unexplainedResidualText ?? 'غير متاح'} EGP</span>} /> : null}>
    {output.error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-xs text-destructive">{output.error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل جسر النقدية" message="راجع الفترة والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} />
      : data ? <>
        {(!data.includeOwnerCapital || !data.includeSalaries || !data.includeCost) &&
          <p className="rounded-md border border-border px-3 py-2 text-xs text-muted-foreground">
            {!data.includeCost && <>نتيجة التشغيل {r14Masked} من غير صلاحية التكلفة. </>}
            {!data.includeSalaries && <>توقيت المرتبات {r14Masked}. </>}
            {!data.includeOwnerCapital && <>رأس مال المالك {r14Masked} وتغير النقدية المعروض من غيره. </>}
            البنود المحجوبة بتفضل في الفرق غير المفسر ومش بتتحول لصفر.
          </p>}
        <R9Kpis items={[
          { label: 'نتيجة التشغيل', value: value(data.operatingResultText),
            hint: data.operatingResultComplete ? 'نفس نتيجة تشغيل الفترة' : data.incompleteReasonsAr.join(' · ') || 'غير محسومة' },
          { label: 'التغير المفسر', value: value(data.explainedChangeText), hint: 'مجموع بنود الجسر المتاحة بس' },
          { label: data.cashChangeLabelAr, value: r9Money(data.cashChangeText),
            hint: `افتتاحي ${data.cashOpeningText} · ختامي ${data.cashClosingText} · مركز النقدية ${data.positionMatchesCashflow ? 'بيطابق' : 'مش بيطابق'} التدفق` },
          { label: 'الفرق غير المفسر', value: value(data.unexplainedResidualText),
            hint: data.reconciles ? 'الجسر بيطابق النقدية بالكامل' : 'ظاهر دايمًا ومش بيتدفن؛ راجع البنود غير المتاحة وتوقيت المصروفات والدخل' },
        ]} />
        {data.undatedMovementCount > 0 && <p className="rounded-md border border-border px-3 py-2 text-xs text-muted-foreground">
          حركات بدون تاريخ عمل ومش داخلة في الفترة: {r9Number(data.undatedMovementCount)} حركة · صافي {data.undatedNetText} EGP
        </p>}
        <Card><CardContent className="space-y-3 p-0">
          <div className="px-4 pt-4"><h2 className="text-sm font-bold">بنود الجسر</h2>
            <p className="mt-1 text-xs text-muted-foreground">من نتيجة التشغيل لتغير النقدية، وكل بند بتصنيفه وسببه ورابط تفاصيله.</p></div>
          <DataTable columns={displayedColumns} data={data.lines} isLoading={report.isLoading} error={null}
            getRowId={row => row.key} emptyTitle="مفيش بنود جسر" />
        </CardContent></Card>
        <Card><CardContent className="space-y-3 p-0">
          <div className="px-4 pt-4"><h2 className="text-sm font-bold">حقائق نقدية للمطابقة</h2>
            <p className="mt-1 text-xs text-muted-foreground">تحصيلات ودفعات موردين وتسوية بيع وتحويلات داخلية من التدفق النقدي نفسه، للمراجعة مش للإضافة تاني على الجسر.</p></div>
          <DataTable columns={displayedColumns} data={data.cashFacts} isLoading={report.isLoading} error={null}
            getRowId={row => row.key} emptyTitle="مفيش حقائق نقدية" />
          <p className="px-4 pb-4 text-xs text-muted-foreground">راجع{' '}
            <Link className="font-medium text-primary hover:underline" to={`/reports/cashflow?from=${request.from}&to=${request.to}`}>التدفق النقدي</Link>
            {' '}و{' '}
            <Link className="font-medium text-primary hover:underline" to={`/reports/operating-result?from=${request.from}&to=${request.to}`}>نتيجة تشغيل الفترة</Link>
            {' '}لنفس الفترة، الأرقام من نفس المصدر.</p>
        </CardContent></Card>
      </> : <EmptyState title="جاري تحميل جسر النقدية…" description="بنطابق نتيجة التشغيل مع تغير النقدية ونظهر الفرق غير المفسر." />}
  </ReportWorkspace>
}
