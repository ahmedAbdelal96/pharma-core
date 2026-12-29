import { formatFullDateTime } from '@/common/utils/date-formatter'
import { useMemo, useState } from 'react'
import { Link } from 'react-router-dom'
import { AlertTriangle } from 'lucide-react'
import { Button, Card, CardContent, Combobox } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { usePharmacyTime } from '@/modules/platform'
import { GroupedReportTable } from '../components/GroupedReportTable'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { ReportWorkspace, saveDownload } from '../components/ReportWorkspace'
import { useOperatingResult } from '../hooks/use-reports'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import type { OperatingResultCategory, OperatingResultDetail } from '../types/reports.types'
import { formatDecimalDisplay } from '@/common/utils/decimal-parser'

const money = (value: string | null | undefined) => value === null || value === undefined ? 'غير مكتمل' : `${value} ج.م`
const monthNames = ['يناير', 'فبراير', 'مارس', 'أبريل', 'مايو', 'يونيو', 'يوليو', 'أغسطس', 'سبتمبر', 'أكتوبر', 'نوفمبر', 'ديسمبر']

export function OperatingResultPage() {
  const businessTime = usePharmacyTime()
  const user = useCurrentUser()
  const today = businessTime.data?.businessDate ?? ''
  const [filters, setFilters] = useState<ReportFilters>({ page: 1, pageSize: 25 })
  const [printRows, setPrintRows] = useState<OperatingResultCategory[] | null>(null)
  const [exporting, setExporting] = useState(false)
  const [error, setError] = useState('')
  const currentYear = today ? Number(today.slice(0, 4)) : 0
  const currentMonth = today ? Number(today.slice(5, 7)) : 1
  const year = filters.year ?? currentYear
  const month = filters.month ?? currentMonth
  const page = filters.page ?? 1
  const pageSize = filters.pageSize ?? 25
  const canManageSalary = user.data?.permissions.includes('employees.salary.manage') ?? false
  const report = useOperatingResult(year, month, page, pageSize, Boolean(today))
  const data = report.data
  const columns: ColumnDef<OperatingResultCategory>[] = useMemo(() => [
    { id: 'category', header: 'البند', accessorKey: 'label', className: 'min-w-40 whitespace-normal' },
    { id: 'kind', header: 'النوع', cell: ({ row }) => row.kind === 'Expense' ? 'مصروف تشغيلي' : 'دخل تشغيلي' },
    { id: 'amount', header: 'صافي المبلغ', align: 'end', width: '140px', cell: ({ row }) => formatDecimalDisplay(row.netAmountText) },
    { id: 'documents', header: 'المستندات', accessorKey: 'documentCount', align: 'end', width: '90px' },
  ], [])
  const detailColumns: ColumnDef<OperatingResultDetail>[] = useMemo(() => [
    { id: 'date', header: 'التاريخ', accessorKey: 'businessDate', width: '120px' },
    { id: 'document', header: 'المستند', accessorKey: 'documentNumber', width: '150px' },
    { id: 'kind', header: 'الحركة', cell: ({ row }) => row.entryKind === 'Reversal' ? 'عكس' : row.kind === 'Expense' ? 'مصروف' : 'دخل', width: '90px' },
    { id: 'amount', header: 'الأثر على النتيجة', align: 'end', width: '145px', cell: ({ row }) => formatDecimalDisplay(row.amountText) },
    { id: 'description', header: 'البيان', accessorKey: 'description', className: 'min-w-40 whitespace-normal' },
  ], [])
  const monthOptions = monthNames.map((label, index) => ({ value: String(index + 1), label }))
  const yearOptions = currentYear ? Array.from({ length: 6 }, (_, index) => currentYear - index).map(value => ({ value: String(value), label: String(value) })) : []
  const requestFilters: ReportFilters = { year, month, page, pageSize }
  const updatePeriod = (nextYear: number, nextMonth: number) => setFilters({ year: nextYear, month: nextMonth, page: 1, pageSize })
  const visibleColumns = filters.visibleColumns ?? ['category', 'kind', 'amount', 'documents']
  const selectedColumns = columns.filter(column => visibleColumns.includes(column.id))
  const print = async () => {
    if (!today) return
    try {
      const full = await reportsApi.operatingResult(year, month, 1, 100)
      setPrintRows(full.categories)
      window.setTimeout(() => window.print(), 50)
    } catch { setError('تعذر تجهيز نسخة الطباعة. حاول تاني.') }
  }
  const exportFile = async (xlsx: boolean) => {
    setError(''); setExporting(true)
    try {
      const result = xlsx ? await reportsApi.exportOperatingResultXlsx(year, month) : await reportsApi.exportOperatingResult(year, month)
      saveDownload(result.blob, result.filename)
    } catch { setError('تعذر تصدير نتيجة التشغيل. راجع الصلاحيات وحاول تاني.') }
    finally { setExporting(false) }
  }
  const period = data?.current
  const previous = data?.previous
  const printPeriod = period ? `${monthNames[month - 1]} ${year} · ${period.from} إلى ${period.to}` : ''

  return <ReportWorkspace reportId="financial.operating-result" title="نتيجة التشغيل الشهرية" purpose="المبيعات ناقص تكلفة البضاعة والمصروفات والمرتبات والهالك، مضافًا إليها الدخل التشغيلي الآخر. الأرقام التاريخية القديمة لا تُرحّل إلى النتيجة." showPeriod={false}
    filters={requestFilters} onFiltersChange={value => setFilters({ year: Number(value.year ?? year), month: Number(value.month ?? month), page: value.page ?? 1, pageSize: value.pageSize ?? pageSize })}
    columnOptions={[{ id: 'category', label: 'البند' }, { id: 'kind', label: 'النوع' }, { id: 'amount', label: 'المبلغ' }, { id: 'documents', label: 'المستندات' }]}
    visibleColumns={visibleColumns} onVisibleColumnsChange={value => setFilters(current => ({ ...current, visibleColumns: value }))} toolbarFilters={<div className="flex flex-wrap items-end gap-2">
      <Combobox id="operating-result-year" label="السنة" className="w-28" value={String(year)} options={yearOptions} onChange={value => value && updatePeriod(Number(value), month)} placeholder="السنة" searchPlaceholder="السنة"/>
      <Combobox id="operating-result-month" label="الشهر" className="w-36" value={String(month)} options={monthOptions} onChange={value => value && updatePeriod(year, Number(value))} placeholder="الشهر" searchPlaceholder="الشهر"/>
      {canManageSalary && <Link to="/employees/salaries" className="inline-flex h-9 items-center rounded-md border border-input px-3 text-sm font-medium hover:bg-muted">مراجعة استحقاقات الشهر</Link>}
    </div>}
    actions={<ReportOutputMenu onCsv={() => void exportFile(false)} onExcel={() => void exportFile(true)} onPrint={print} disabled={exporting || !data}/>}
    printDocument={printRows && period ? <ReportPrintDocument title="نتيجة التشغيل الشهرية" period={printPeriod} filters="كل الصيدلية · نشاط الشهر حسب يوم العمل" generatedAt={formatFullDateTime(new Date())} note="رسوم الدفع مدرجة مرة واحدة ضمن المصروفات التشغيلية. الراتب محسوب من استحقاق الشهر؛ الدفعات والمتبقي معلومات متابعة منفصلة. النتيجة النهائية تظهر فقط عند اكتمال تغطية التكلفة والمرتجعات والمرتبات والهالك." columns={selectedColumns} rows={printRows} totals={<span>صافي المبيعات {money(period.netSalesText)} · مجمل الربح {money(period.grossProfitText)} · نتيجة التشغيل {money(period.operatingResultText)}</span>}/> : null}>
    {period && <section className="grid gap-2 sm:grid-cols-2 xl:grid-cols-4" aria-label="ملخص نتيجة التشغيل">
      <Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">صافي المبيعات</p><p className="mt-1 text-lg font-bold tabular-nums" dir="ltr">{money(period.netSalesText)}</p><p className="mt-1 text-xs text-muted-foreground">بعد الخصومات المسجلة والمرتجعات</p></CardContent></Card>
      <Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">مجمل الربح</p><p className="mt-1 text-lg font-bold tabular-nums" dir="ltr">{money(period.grossProfitText)}</p><p className="mt-1 text-xs text-muted-foreground">الهامش {period.grossProfitMarginPercentText ? `${period.grossProfitMarginPercentText}%` : 'غير متاح'}</p></CardContent></Card>
      <Card><CardContent className="p-3"><p className="text-xs text-muted-foreground">المصروفات التشغيلية شامل الرسوم</p><p className="mt-1 text-lg font-bold tabular-nums" dir="ltr">{money(period.totalOperatingExpensesText)}</p><p className="mt-1 text-xs text-muted-foreground">رسوم دفع الصيدلية {money(period.pharmacyPaymentFeesText)}</p></CardContent></Card>
      <Card className={period.operatingResultComplete ? '' : 'border-amber-500/50'}><CardContent className="p-3"><p className="text-xs text-muted-foreground">نتيجة التشغيل</p><p className="mt-1 text-lg font-bold tabular-nums" dir="ltr">{money(period.operatingResultText)}</p><p className="mt-1 text-xs text-muted-foreground">{period.operatingResultComplete ? 'البيانات اللازمة مكتملة' : 'النتيجة محجوبة لوجود بيانات تحتاج استكمالًا'}</p></CardContent></Card>
    </section>}
    {period && <section className="grid gap-2 sm:grid-cols-2 xl:grid-cols-4">
      <Card><CardContent className="p-3 text-sm"><p className="font-semibold">تفصيل المبيعات</p><p className="mt-2">قبل الخصم: <bdi dir="ltr">{money(period.grossSalesText)}</bdi></p><p>الخصومات: <bdi dir="ltr">{money(period.salesDiscountsText)}</bdi></p><p>المرتجعات التجارية: <bdi dir="ltr">{money(period.commercialReturnsText)}</bdi></p></CardContent></Card>
      <Card><CardContent className="p-3 text-sm"><p className="font-semibold">التكلفة والهالك</p><p className="mt-2">{period.costCoverageComplete ? 'صافي تكلفة البيع' : 'الجزء المعروف من تكلفة البيع'}: <bdi dir="ltr">{money(period.knownNetCogsText)}</bdi></p>{!period.costCoverageComplete && <p className="text-xs text-amber-700">المبلغ لا يشمل التكلفة الجزئية أو غير المحسومة؛ مش إجمالي التكلفة.</p>}<p>تكلفة هالك مسجل: <bdi dir="ltr">{money(period.knownInventoryLossesText)}</bdi></p></CardContent></Card>
      <Card><CardContent className="p-3 text-sm"><p className="font-semibold">المرتبات</p><p className="mt-2">استحقاق الشهر: <bdi dir="ltr">{money(period.monthlySalaryObligationsText)}</bdi></p><p>المدفوع: <bdi dir="ltr">{money(period.salaryPaymentsText)}</bdi></p><p>المتبقي: <bdi dir="ltr">{money(period.unpaidSalaryText)}</bdi></p></CardContent></Card>
      <Card><CardContent className="p-3 text-sm"><p className="font-semibold">الدخل التشغيلي الآخر</p><p className="mt-2"><bdi dir="ltr">{money(period.otherOperatingIncomeText)}</bdi></p><p className="mt-1 text-xs text-muted-foreground">مساهمات المالك والتحويلات والتحصيلات وتسويات الموردين غير محسوبة كدخل أو مصروف.</p></CardContent></Card>
    </section>}
    {period && <Card><CardContent className="space-y-2 p-3">
      <div className="flex items-start gap-2"><AlertTriangle className="mt-0.5 size-4 text-amber-700"/><div className="text-xs text-muted-foreground"><p>{period.isCompleteCalendarMonth ? 'الفترة شهر تقويمي مكتمل.' : `الفترة حتى ${period.to}؛ الشهر الحالي لم يكتمل بعد، لذلك لا توجد مقارنة شهرية.`}</p><p className="mt-1">تكلفة غير مكتملة: {period.unknownOrPartialCostLineCount} سطر و{period.unresolvedCostMovementCount} حركة · مرتجعات غير محسومة: {period.unresolvedReturnCount} · هالك بلا تكلفة معروفة: {period.unknownLossCostCount} · راتب مجهول: {period.activeUnknownSalaryCount} · استحقاق غير مجهز: {period.unpreparedSalaryCount}</p></div></div>
      {previous && <p className="text-xs text-muted-foreground">الشهر السابق ({monthNames[previous.month - 1]} {previous.year}): نتيجة التشغيل {money(previous.operatingResultText)} · صافي المبيعات {money(previous.netSalesText)}.</p>}
      <p className="text-xs text-muted-foreground">أساس التاريخ: تاريخ يوم العمل التشغيلي، والمرتجعات والعكوسات بتاريخ حركتها. مشتريات البضاعة لا تخصم مرة ثانية؛ أثرها يظهر عبر تكلفة البضاعة المباعة.</p>
      <div className="flex flex-wrap gap-3 text-xs"><Link className="text-primary underline" to="/reports/cost-of-sales">تفاصيل تكلفة البيع</Link><Link className="text-primary underline" to="/reports/inventory-losses">تفاصيل الهالك</Link><Link className="text-primary underline" to="/reports/financial-categories">المصروفات حسب التصنيف</Link></div>
    </CardContent></Card>}
    {error && <p role="alert" className="rounded-md border border-destructive/30 bg-destructive-muted/20 px-3 py-2 text-sm text-destructive">{error}</p>}
    <GroupedReportTable title="المصروفات والإيرادات التشغيلية حسب التصنيف" groups={data?.categories ?? []} columns={selectedColumns} groupPage={data?.categoryPage ?? 1} groupPageSize={data?.categoryPageSize ?? pageSize} totalGroups={data?.totalCategoryCount ?? 0} onGroupPageChange={next => setFilters(value => ({ ...value, page: next }))} onGroupPageSizeChange={next => setFilters(value => ({ ...value, page: 1, pageSize: next }))} scopeKey={`${year}:${month}`} isLoading={report.isLoading || report.isFetching} error={report.error as Error | null} onRetry={() => void report.refetch()} detailColumns={detailColumns}
      loadDetails={(category, detailPage, size, signal) => reportsApi.operatingResultDetails(year, month, category.categoryId, detailPage, size, signal).then(result => ({ items: result.items, totalCount: result.totalCount }))}
      renderGroupMobile={(row, expanded, onToggle) => <article className="space-y-2 rounded-md border bg-background p-3"><div className="flex items-start justify-between gap-2"><div><p className="text-xs text-muted-foreground">{row.kind === 'Expense' ? 'مصروف تشغيلي' : 'دخل تشغيلي'}</p><p className="font-semibold">{row.label}</p></div><Button type="button" size="sm" variant="outline" aria-expanded={expanded} onClick={onToggle}>{expanded ? 'إخفاء' : 'المستندات'}</Button></div><div className="flex justify-between border-t pt-2 text-sm"><span>صافي المبلغ</span><bdi dir="ltr">{money(row.netAmountText)}</bdi></div></article>}
      emptyTitle="مفيش مصروفات أو إيرادات تشغيلية" emptyDescription="المرتبات ورسوم الدفع والهالك ظاهرة في ملخص البنود أعلاه."/>
    {data && <p className="text-xs text-muted-foreground">مقارنة الفترات: {data.comparisonAvailable ? 'متاحة بين أشهر تقويمية مكتملة' : 'تظهر بعد اكتمال الشهر المحدد'}.</p>}
  </ReportWorkspace>
}
