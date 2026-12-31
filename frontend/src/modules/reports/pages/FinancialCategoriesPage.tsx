import { useEffect, useMemo, useState } from 'react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination } from '@/common/components'
import { MoneyDisplay } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { usePharmacyTime } from '@/modules/platform'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { ReportWorkspace, saveDownload, useUrlReportFilters } from '../components/ReportWorkspace'
import { useFinancialCategories, useReportAccounts, useReportStores } from '../hooks/use-reports'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import type { FinancialCategoryActivityItem } from '../types/reports.types'

const number = (value: number) => new Intl.NumberFormat('ar-EG-u-nu-latn').format(value)
const shiftDate = (value: string, days: number) => { const date = new Date(`${value}T00:00:00Z`); date.setUTCDate(date.getUTCDate() + days); return date.toISOString().slice(0, 10) }

export function FinancialCategoriesPage() {
  const pharmacyTime = usePharmacyTime()
  const today = pharmacyTime.data?.businessDate ?? ''
  const { filters, setFilters } = useUrlReportFilters()
  const [visibleColumns, setVisibleColumns] = useState(['kind', 'category', 'documentCount', 'reversedDocumentCount', 'originalAmount', 'reversalAmount', 'netAmount'])
  const [exporting, setExporting] = useState(false)
  const [error, setError] = useState('')
  const [printRows, setPrintRows] = useState<FinancialCategoryActivityItem[] | null>(null)
  const from = filters.from || (today ? shiftDate(today, -29) : '')
  const to = filters.to || today
  const request: ReportFilters = { ...filters, from: from || undefined, to: to || undefined, page: filters.page ?? 1, pageSize: filters.pageSize ?? 25, search: filters.search?.trim() || undefined }
  const enabled = Boolean(from && to)
  const report = useFinancialCategories(request, enabled)
  const stores = useReportStores()
  const accounts = useReportAccounts(enabled)
  const update = (changes: Partial<ReportFilters>) => setFilters(current => ({ ...current, ...changes, page: 1 }))
  const updateFilters = (next: ReportFilters) => setFilters(current => ({ ...current, ...next, page: 1 }))
  const labels = { kind: 'النوع', category: 'التصنيف', documentCount: 'عدد المستندات', reversedDocumentCount: 'المعكوسة', originalAmount: 'إجمالي الأصل', reversalAmount: 'إجمالي العكس', netAmount: 'الصافي بعد العكس' }
  const columns = useMemo(() => {
    const allColumns: ColumnDef<FinancialCategoryActivityItem>[] = [
      { id: 'kind', header: labels.kind, cell: ({ row }) => row.kind === 'Expense' ? 'مصروف' : 'إيراد آخر', width: '125px' },
      { id: 'category', header: labels.category, accessorKey: 'categoryNameAr', className: 'min-w-40' },
      { id: 'documentCount', header: labels.documentCount, accessorKey: 'documentCount', align: 'end', width: '120px' },
      { id: 'reversedDocumentCount', header: labels.reversedDocumentCount, accessorKey: 'reversedDocumentCount', align: 'end', width: '100px' },
      { id: 'originalAmount', header: labels.originalAmount, align: 'end', width: '135px', cell: ({ row }) => <MoneyDisplay value={row.originalAmountText} currency="EGP" /> },
      { id: 'reversalAmount', header: labels.reversalAmount, align: 'end', width: '135px', cell: ({ row }) => <MoneyDisplay value={row.reversalAmountText} currency="EGP" /> },
      { id: 'netAmount', header: labels.netAmount, align: 'end', width: '135px', cell: ({ row }) => <MoneyDisplay value={row.netAmountText} currency="EGP" /> },
    ]
    return allColumns.filter(column => visibleColumns.includes(column.id))
  }, [visibleColumns])

  const exportFile = async (excel: boolean) => {
    setExporting(true); setError('')
    try {
      const file = excel ? await reportsApi.exportFinancialCategoriesXlsx(request) : await reportsApi.exportFinancialCategories(request)
      saveDownload(file.blob, file.filename)
    } catch { setError('تعذر تجهيز التصدير. راجع الفترة والصلاحيات ثم حاول تاني.') }
    finally { setExporting(false) }
  }
  const print = async () => {
    setExporting(true); setError('')
    try {
      if ((report.data?.totalCategoryCount ?? 0) > 10_000) throw new Error('النتائج أكبر من حد الطباعة. ضيّق الفترة أو الفلاتر.')
      const rows: FinancialCategoryActivityItem[] = []
      for (let page = 1; rows.length < (report.data?.totalCategoryCount ?? 0); page++) rows.push(...(await reportsApi.financialCategories({ ...request, page, pageSize: 100 })).items)
      setPrintRows(rows); window.setTimeout(() => window.print(), 80)
    } catch (cause) { setError(cause instanceof Error ? cause.message : 'تعذر تجهيز التقرير للطباعة.') }
    finally { setExporting(false) }
  }
  useEffect(() => { const clear = () => setPrintRows(null); window.addEventListener('afterprint', clear); return () => window.removeEventListener('afterprint', clear) }, [])

  const result = report.data
  return <ReportWorkspace reportId="financial.categories" title="المصروفات والإيرادات حسب التصنيف" purpose="قارن المستندات المرحلة والعكس وصافي المصروف أو الإيراد الآخر. التحويلات ومتحصلات البيع ورأس مال المالك خارج التصنيفات التشغيلية." filters={{ ...filters, from: from || undefined, to: to || undefined }} onFiltersChange={updateFilters} search={filters.search ?? ''} onSearchChange={search => update({ search })} showPeriod actions={<ReportOutputMenu sensitive onCsv={() => void exportFile(false)} onExcel={() => void exportFile(true)} onPdf={() => void (async () => { try { const file = await reportsApi.exportFinancialCategoriesPdf(request); saveDownload(file.blob, file.filename) } catch { setError('تعذر تجهيز PDF. راجع الفترة والصلاحيات ثم حاول تاني.') } })()} onPrint={() => void print()} disabled={exporting || !result} />}
    columnOptions={Object.entries(labels).map(([id, label]) => ({ id, label }))} visibleColumns={visibleColumns} onVisibleColumnsChange={setVisibleColumns}
    toolbarFilters={<div className="flex min-w-0 flex-wrap items-end gap-2">
      <Combobox id="financial-categories-kind" label="نوع المستند" className="w-44" value={filters.kind ?? null} onChange={kind => update({ kind: kind ?? undefined })} options={[{ value: '', label: 'الكل' }, { value: 'Expense', label: 'مصروفات' }, { value: 'OtherIncome', label: 'إيراد آخر' }]} placeholder="الكل" />
      <Combobox id="financial-categories-store" label="المخزن" className="w-52" value={filters.storeId ?? null} onChange={storeId => update({ storeId: storeId ?? undefined, accountId: undefined })} options={[{ value: '', label: 'كل المخازن' }, ...(stores.data ?? []).map(store => ({ value: store.id, label: store.nameAr }))]} placeholder="كل المخازن" searchPlaceholder="ابحث عن مخزن" />
      <Combobox id="financial-categories-account" label="الحساب" className="w-52" value={filters.accountId ?? null} onChange={accountId => update({ accountId: accountId ?? undefined })} options={[{ value: '', label: 'كل الحسابات' }, ...(accounts.data ?? []).map(account => ({ value: account.accountId, label: account.name }))]} placeholder="كل الحسابات" searchPlaceholder="ابحث عن حساب" />
    </div>}
    printDocument={printRows && result ? <ReportPrintDocument title="المصروفات والإيرادات حسب التصنيف" period={<span dir="rtl">من <bdi dir="ltr">{from}</bdi> إلى <bdi dir="ltr">{to}</bdi></span>} filters={`${filters.kind === 'Expense' ? 'مصروفات' : filters.kind === 'OtherIncome' ? 'إيراد آخر' : 'مصروفات وإيرادات أخرى'} · ${filters.storeId ? 'مخزن محدد' : 'كل المخازن'}`} generatedAt={new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'short', timeZone: pharmacyTime.data?.timeZoneId ?? 'Africa/Cairo' }).format(new Date())} note="الصافي يطرح المستندات المعكوسة من أصل المستندات المرحلة؛ لا يمثل التقرير قائمة دخل أو حسابات ضريبية." columns={columns} rows={printRows} totals={<span>{number(result.documentCount)} مستند · أصل {result.originalAmountText} ج.م · عكس {result.reversalAmountText} ج.م · صافي {result.netAmountText} ج.م</span>} /> : null}>
    {result && <section className="grid gap-2 sm:grid-cols-2 xl:grid-cols-4" aria-label="ملخص التصنيفات المالية">
      {[['المستندات', number(result.documentCount)], ['إجمالي الأصل', result.originalAmountText], ['إجمالي العكس', result.reversalAmountText], ['الصافي بعد العكس', result.netAmountText]].map(([label, value], index) => <Card key={label}><CardContent className="p-3"><p className="text-xs text-muted-foreground">{label}</p><p className="mt-1 text-lg font-bold tabular-nums" dir={index ? 'ltr' : 'rtl'}>{index ? <MoneyDisplay value={value} currency="EGP" /> : value}</p></CardContent></Card>)}
    </section>}
    {error && <p role="alert" className="text-sm font-semibold text-destructive">{error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل تقرير التصنيفات" message="راجع الفترة والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} /> : result?.items.length ? <>
      <div className="hidden sm:block"><DataTable columns={columns} data={result.items} /></div>
      <div className="grid gap-2 sm:hidden" aria-label="نتائج التصنيفات المالية">
        {result.items.map(item => <Card key={`${item.kind}-${item.categoryId}`}>
          <CardContent className="grid grid-cols-2 gap-x-4 gap-y-3 p-3 text-sm">
            <div className="col-span-2 flex items-center justify-between gap-3">
              <span className="font-semibold">{item.categoryNameAr}</span>
              <span className="shrink-0 rounded-full bg-muted px-2 py-1 text-xs">{item.kind === 'Expense' ? 'مصروف' : 'إيراد آخر'}</span>
            </div>
            <div><p className="text-xs text-muted-foreground">عدد المستندات</p><p className="mt-1 font-medium tabular-nums">{number(item.documentCount)}</p></div>
            <div><p className="text-xs text-muted-foreground">المعكوسة</p><p className="mt-1 font-medium tabular-nums">{number(item.reversedDocumentCount)}</p></div>
            <div><p className="text-xs text-muted-foreground">إجمالي الأصل</p><MoneyDisplay value={item.originalAmountText} currency="EGP" size="sm" /></div>
            <div><p className="text-xs text-muted-foreground">إجمالي العكس</p><MoneyDisplay value={item.reversalAmountText} currency="EGP" size="sm" /></div>
            <div className="col-span-2 border-t pt-2"><p className="text-xs text-muted-foreground">الصافي بعد العكس</p><MoneyDisplay value={item.netAmountText} currency="EGP" size="md" /></div>
          </CardContent>
        </Card>)}
      </div>
      <Pagination pageIndex={(filters.page ?? 1) - 1} pageSize={filters.pageSize ?? 25} totalCount={result.totalCategoryCount} onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} />
    </> : <EmptyState title={report.isLoading ? 'جاري تحميل التصنيفات…' : 'مفيش مستندات مالية مصنفة للفترة'} description="المسودات لا تظهر في التقرير. غيّر الفترة أو الفلاتر عشان تعرض مستندات تانية." />}
  </ReportWorkspace>
}
