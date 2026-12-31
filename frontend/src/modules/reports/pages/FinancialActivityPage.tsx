import { useEffect, useMemo, useState } from 'react'
import { Card, CardContent, Combobox, DataTable, EmptyState, ErrorState, Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { MoneyDisplay } from '@/common/components'
import { usePharmacyTime } from '@/modules/platform'
import { ReportOutputMenu } from '../components/ReportOutputMenu'
import { ReportPrintDocument } from '../components/ReportPrintDocument'
import { ReportWorkspace, saveDownload, useUrlReportFilters } from '../components/ReportWorkspace'
import { useFinancialActivity, useReportAccounts, useReportStores } from '../hooks/use-reports'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import type { FinancialActivityItem, FinancialDailyFlow } from '../types/reports.types'

const movementLabels: Record<string, string> = {
  SaleTender: 'تحصيل مبيعات', CustomerCollection: 'تحصيل من عميل', CustomerCollectionsNet: 'تحصيلات عملاء صافي عكسها', SaleRefund: 'رد مبيعات', SupplierPayment: 'سداد مورد',
  SupplierRefund: 'رد مورد', SupplierPurchase: 'شراء', SupplierReturn: 'مرتجع مشتريات', CashDeposit: 'إيداع',
  CashWithdrawal: 'سحب', Expense: 'مصروف', OtherIncome: 'دخل تاني', InternalTransfer: 'تحويل بين حسابات',
  OpeningBalance: 'رصيد افتتاحي معتمد', Reversal: 'عكس حركة', PaymentProcessingFee: 'رسوم تحصيل', Adjustment: 'تسوية',
  OwnerContribution: 'مساهمة من المالك', OwnerWithdrawal: 'سحب للمالك',
}

const shiftDate = (date: string, days: number) => { const value = new Date(`${date}T00:00:00Z`); value.setUTCDate(value.getUTCDate() + days); return value.toISOString().slice(0, 10) }

interface FinancialActivityPageProps { presetMovementType?: string; reportId?: string; title?: string; purpose?: string }

export function FinancialActivityPage({ presetMovementType, reportId = 'financial.activity', title = 'حركة الحسابات المالية', purpose = 'المقبوضات والمدفوعات المسجلة على الحسابات خلال الفترة. رسوم معالجة الدفع تظهر كمصروف منفصل، والمبيعات تظل قيمة تجارية مستقلة.' }: FinancialActivityPageProps = {}) {
  const pharmacyTime = usePharmacyTime()
  const today = pharmacyTime.data?.businessDate ?? ''
  const { filters, setFilters } = useUrlReportFilters({}, presetMovementType ? { movementType: presetMovementType } : {})
  const [visibleColumns, setVisibleColumns] = useState(['businessDate', 'account', 'movementType', 'classification', 'amount', 'source', 'reason', 'actor'])
  const [exporting, setExporting] = useState(false)
  const [error, setError] = useState('')
  const [printRows, setPrintRows] = useState<FinancialActivityItem[] | null>(null)
  const from = filters.from || (today ? shiftDate(today, -29) : '')
  const to = filters.to || today
  const request = { ...filters, from: from || undefined, to: to || undefined, movementType: presetMovementType ?? filters.movementType, page: filters.page ?? 1, pageSize: filters.pageSize ?? 25, search: filters.search?.trim() || undefined }
  const report = useFinancialActivity(request, Boolean(from && to))
  const stores = useReportStores()
  const accounts = useReportAccounts(Boolean(from && to))
  const update = (changes: Partial<ReportFilters>) => setFilters(current => ({ ...current, ...changes, page: 1 }))
  const onFiltersChange = (next: ReportFilters) => setFilters(current => ({ ...current, ...next, movementType: presetMovementType ?? next.movementType, page: 1 }))
  const columnOptions = [
    { id: 'businessDate', label: 'التاريخ' }, { id: 'account', label: 'الحساب' }, { id: 'movementType', label: 'نوع الحركة' },
    { id: 'classification', label: 'التصنيف' }, { id: 'amount', label: 'المبلغ' }, { id: 'source', label: 'المصدر' },
    { id: 'reason', label: 'السبب' }, { id: 'actor', label: 'المستخدم' },
  ]
  const columns: ColumnDef<FinancialActivityItem>[] = useMemo(() => {
    const allColumns: ColumnDef<FinancialActivityItem>[] = [
      { id: 'businessDate', header: 'التاريخ', accessorKey: 'businessDate', width: '108px' },
      { id: 'account', header: 'الحساب', accessorKey: 'accountName', className: 'min-w-32' },
      { id: 'movementType', header: 'نوع الحركة', cell: ({ row }) => movementLabels[row.movementType] ?? row.movementType, width: '130px' },
      { id: 'classification', header: 'التصنيف', accessorKey: 'classificationCode', width: '140px' },
      { id: 'amount', header: 'المبلغ', align: 'end', cell: ({ row }) => <MoneyDisplay value={row.amountText} currency="EGP" />, width: '125px' },
      { id: 'source', header: 'المصدر والمستند', cell: ({ row }) => <span dir="ltr" className="text-xs">{row.sourceModule} · {row.sourceDocumentId}</span>, className: 'min-w-40' },
      { id: 'reason', header: 'السبب', accessorKey: 'reason', className: 'min-w-32 whitespace-normal' },
      { id: 'actor', header: 'المستخدم', accessorKey: 'actorDisplayName', width: '125px' },
    ]
    return allColumns.filter(column => visibleColumns.includes(column.id))
  }, [visibleColumns])
  const dailyColumns: ColumnDef<FinancialDailyFlow>[] = [
    { id: 'date', header: 'التاريخ', accessorKey: 'businessDate', width: '120px' },
    { id: 'incoming', header: 'داخل', align: 'end', cell: ({ row }) => <MoneyDisplay value={row.incomingText} currency="EGP" />, width: '130px' },
    { id: 'outgoing', header: 'خارج', align: 'end', cell: ({ row }) => <MoneyDisplay value={row.outgoingText} currency="EGP" />, width: '130px' },
    { id: 'expenses', header: 'مصروفات تشغيلية', align: 'end', cell: ({ row }) => <MoneyDisplay value={row.operatingExpenseText} currency="EGP" />, width: '155px' },
    { id: 'income', header: 'دخل تشغيلي تاني', align: 'end', cell: ({ row }) => <MoneyDisplay value={row.operatingIncomeText} currency="EGP" />, width: '155px' },
    { id: 'count', header: 'حركات', align: 'end', accessorKey: 'movementCount', width: '80px' },
  ]

  const exportFile = async (excel: boolean) => {
    setExporting(true); setError('')
    try {
      const file = excel ? await reportsApi.exportFinancialActivityXlsx(request) : await reportsApi.exportFinancialActivity(request)
      saveDownload(file.blob, file.filename)
    } catch { setError('تعذر تجهيز التصدير. راجع الفترة والصلاحيات ثم حاول تاني.') }
    finally { setExporting(false) }
  }
  const print = async () => {
    setExporting(true); setError('')
    try {
      if ((report.data?.totalCount ?? 0) > 10_000) throw new Error('النتائج أكبر من حد الطباعة 10,000 حركة. ضيّق الفترة أو الفلاتر.')
      const rows: FinancialActivityItem[] = []
      for (let page = 1; rows.length < (report.data?.totalCount ?? 0); page++) rows.push(...(await reportsApi.financialActivity({ ...request, page, pageSize: 100 })).items)
      setPrintRows(rows); window.setTimeout(() => window.print(), 80)
    } catch (cause) { setError(cause instanceof Error ? cause.message : 'تعذر تجهيز التقرير للطباعة.') }
    finally { setExporting(false) }
  }
  useEffect(() => { const clear = () => setPrintRows(null); window.addEventListener('afterprint', clear); return () => window.removeEventListener('afterprint', clear) }, [])

  const result = report.data
  return <ReportWorkspace reportId={reportId} title={title} purpose={purpose} filters={{ ...filters, movementType: presetMovementType ?? filters.movementType, from: from || undefined, to: to || undefined }} onFiltersChange={onFiltersChange} search={filters.search ?? ''} onSearchChange={value => update({ search: value })} showPeriod actions={<ReportOutputMenu sensitive onCsv={() => void exportFile(false)} onExcel={() => void exportFile(true)} onPdf={() => void (async () => { try { const file = await reportsApi.exportFinancialActivityPdf(request); saveDownload(file.blob, file.filename) } catch { setError('تعذر تجهيز PDF. راجع الفترة والصلاحيات ثم حاول تاني.') } })()} onPrint={() => void print()} disabled={exporting || !result} />}
    columnOptions={columnOptions} visibleColumns={visibleColumns} onVisibleColumnsChange={setVisibleColumns}
    toolbarFilters={<div className="flex min-w-0 flex-wrap items-end gap-2">
      <Combobox id="financial-activity-store" label="المخزن" className="w-52" value={filters.storeId ?? null} onChange={storeId => update({ storeId: storeId ?? undefined, accountId: undefined })} options={[{ value: '', label: 'كل المخازن' }, ...(stores.data ?? []).map(store => ({ value: store.id, label: store.nameAr }))]} placeholder="كل المخازن" searchPlaceholder="ابحث عن مخزن" />
      <Combobox id="financial-activity-account" label="الحساب" className="w-52" value={filters.accountId ?? null} onChange={accountId => update({ accountId: accountId ?? undefined })} options={[{ value: '', label: 'كل الحسابات' }, ...(accounts.data ?? []).map(account => ({ value: account.accountId, label: account.name }))]} placeholder="كل الحسابات" searchPlaceholder="ابحث عن حساب" />
      {!presetMovementType && <Combobox id="financial-activity-type" label="نوع الحركة" className="w-48" value={filters.movementType ?? null} onChange={movementType => update({ movementType: movementType ?? undefined })} options={[{ value: '', label: 'كل الحركات' }, ...Object.entries(movementLabels).map(([value, label]) => ({ value, label }))]} placeholder="كل الحركات" searchPlaceholder="ابحث عن نوع الحركة" />}
    </div>}
    printDocument={printRows && result ? <ReportPrintDocument title="حركة الحسابات المالية" period={<span dir="rtl">من <bdi dir="ltr">{from}</bdi> إلى <bdi dir="ltr">{to}</bdi></span>} filters={`${filters.storeId ? 'مخزن محدد' : 'كل المخازن'} · ${filters.accountId ? 'حساب محدد' : 'كل الحسابات'}`} generatedAt={new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'short', timeZone: pharmacyTime.data?.timeZoneId ?? 'Africa/Cairo' }).format(new Date())} note="تقرير حركة مالية؛ لا يمثل الإيراد التجاري أو صافي الربح." columns={columns} rows={printRows} totals={<span>{result.movementCount} حركة · داخل {result.incomingText} ج.م · خارج {result.outgoingText} ج.م</span>} /> : null}>
    {result && <section className="grid gap-2 sm:grid-cols-2 xl:grid-cols-5" aria-label="ملخص الحركة المالية">
      {[['داخل الحسابات', result.incomingText], ['خارج الحسابات', result.outgoingText], ['مصروفات تشغيلية', result.expenseText], ['دخل تشغيلي تاني', result.otherIncomeText], ['رسوم التحصيل', result.paymentFeeText], ['مساهمات المالك', result.ownerContributionsText], ['سحوبات المالك', result.ownerWithdrawalsText]].map(([label, value]) => <Card key={label}><CardContent className="p-3"><p className="text-xs text-muted-foreground">{label}</p><p className="mt-1 text-lg font-bold tabular-nums" dir="ltr"><MoneyDisplay value={value} currency="EGP" /></p></CardContent></Card>)}
    </section>}
    {result?.dailyFlows.length ? <section className="space-y-2" aria-label="ملخص التدفقات اليومية">
      <div><h2 className="text-base font-semibold">التدفقات اليومية</h2><p className="text-xs text-muted-foreground">المجاميع حسب تاريخ الحركة التجاري؛ لا تشمل الحركات التي لا تحمل تاريخًا مؤكدًا.</p></div>
      <DataTable columns={dailyColumns} data={result.dailyFlows} />
      {result.undatedMovementCount > 0 && <p className="rounded-md border border-border px-3 py-2 text-sm text-muted-foreground">حركات بدون تاريخ تجاري مؤكد: {result.undatedMovementCount} · داخل {result.undatedIncomingText} ج.م · خارج {result.undatedOutgoingText} ج.م</p>}
    </section> : null}
    {error && <p role="alert" className="text-sm font-semibold text-destructive">{error}</p>}
    {report.isError ? <ErrorState title="تعذر تحميل الحركة المالية" message="راجع الفترة والصلاحيات ثم حاول تاني." onRetry={() => void report.refetch()} /> : result?.items.length ? <><DataTable columns={columns} data={result.items} /><Pagination pageIndex={(filters.page ?? 1) - 1} pageSize={filters.pageSize ?? 25} totalCount={result.totalCount} onPageChange={page => update({ page: page + 1 })} onPageSizeChange={pageSize => update({ pageSize })} /></> : <EmptyState title={report.isLoading ? 'جاري تحميل الحركة المالية…' : 'مفيش حركات مالية للفترة'} description="غيّر الفترة أو الفلاتر عشان تعرض حركات تانية." />}
  </ReportWorkspace>
}
