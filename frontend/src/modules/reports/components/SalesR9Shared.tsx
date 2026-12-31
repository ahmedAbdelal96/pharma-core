import { useCallback, useEffect, useState, type ReactNode } from 'react'
import { useSearchParams } from 'react-router-dom'
import { Card, CardContent, Combobox, MoneyDisplay } from '@/common/components'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useReportStores } from '../hooks/use-reports'
import { saveDownload } from './ReportWorkspace'
import { fetchAllReportPages } from '../utils/fetch-all-report-pages'

export const r9Number = (value: number) => new Intl.NumberFormat('ar-EG-u-nu-latn').format(value)
export const r9Money = (value?: string | null) =>
  value == null ? '—' : <MoneyDisplay value={value} currency="EGP" size="sm" />
export const r9DateTime = (value: string, timeZoneId?: string) =>
  new Intl.DateTimeFormat('ar-EG', { dateStyle: 'short', timeStyle: 'short', timeZone: timeZoneId ?? 'Africa/Cairo' }).format(new Date(value))

export const PAYMENT_METHOD_OPTIONS = [
  { value: 'CashDrawer', label: 'درج النقدية' },
  { value: 'Safe', label: 'الخزنة' },
  { value: 'InstaPay', label: 'إنستاباي' },
  { value: 'VodafoneCash', label: 'فودافون كاش' },
  { value: 'Wallet', label: 'محفظة إلكترونية' },
  { value: 'Credit', label: 'آجل على العميل' },
  { value: 'CustomerCredit', label: 'من رصيد العميل الدائن' },
]

const FILTER_KEYS = ['from', 'to', 'storeId', 'customerId', 'employeeUserId', 'accountId', 'settlement',
  'paymentMethod', 'method', 'disposition', 'refundMethod', 'hasInvoice', 'status', 'groupBy', 'productId',
  'direction', 'limitState', 'activity', 'kind', 'asOf', 'includeUndated', 'supplierId', 'unitId', 'paymentMode', 'financialState', 'issue', 'severity', 'lifecycle', 'source', 'movementType', 'reason', 'costStatus', 'asOfBusinessDate', 'periodDays', 'sessionId', 'variance', 'category', 'bucket', 'horizonDays', 'expiryFrom', 'expiryTo', 'includeZero', 'accountType', 'currency', 'categoryId', 'employeeId', 'recurrence', 'document', 'discrepanciesOnly', 'dimension', 'basis', 'groupKey', 'linkStatus', 'module', 'action', 'result', 'resourceType', 'exceptionsOnly', 'section', 'entityType'] as const

/** Filters live in the URL so back navigation and shared links restore the exact report. */
export function useR9Filters(defaults: Partial<ReportFilters> = {}) {
  const [searchParams, setSearchParams] = useSearchParams()
  const [filters, setFilters] = useState<ReportFilters>(() => {
    const initial: ReportFilters = {
      page: Math.max(1, Number(searchParams.get('page')) || 1),
      pageSize: [10, 25, 50, 100].includes(Number(searchParams.get('pageSize'))) ? Number(searchParams.get('pageSize')) : 25,
      sortBy: searchParams.get('sortBy') || defaults.sortBy,
      sortDirection: searchParams.get('sortDirection') === 'asc' ? 'asc' : 'desc',
      ...defaults,
    }
    for (const key of FILTER_KEYS) {
      const value = searchParams.get(key)
      if (value) Object.assign(initial, { [key]: key === 'hasInvoice' || key === 'includeUndated' || key === 'discrepanciesOnly' || key === 'exceptionsOnly' ? value === 'true' : value })
    }
    return initial
  })
  const [search, setSearch] = useState(() => searchParams.get('search') ?? '')
  useEffect(() => {
    const next = new URLSearchParams()
    for (const key of FILTER_KEYS) {
      const value = filters[key as keyof ReportFilters]
      if (value !== undefined && value !== null && value !== '') next.set(key, String(value))
    }
    if (search.trim()) next.set('search', search.trim())
    if (filters.sortBy && filters.sortBy !== defaults.sortBy) next.set('sortBy', filters.sortBy)
    if (filters.sortDirection && filters.sortDirection !== 'desc') next.set('sortDirection', filters.sortDirection)
    if ((filters.page ?? 1) > 1) next.set('page', String(filters.page))
    if ((filters.pageSize ?? 25) !== 25) next.set('pageSize', String(filters.pageSize))
    if (next.toString() !== searchParams.toString()) setSearchParams(next, { replace: true })
  }, [filters, search])
  const update = useCallback((changes: Partial<ReportFilters>) =>
    setFilters(current => ({ ...current, ...changes, page: changes.page ?? 1 })), [])
  // Workspace reset/saved-view/preset calls pass a complete filter object;
  // replacing (with this report's defaults) is what makes reset actually clear.
  const replaceFilters = useCallback((value: ReportFilters) =>
    setFilters({ page: 1, pageSize: value.pageSize ?? 25, sortDirection: 'desc', ...defaults, ...value }), [defaults])
  return { filters, setFilters, replaceFilters, update, search, setSearch }
}

export function R9Kpis({ items }: { items: { label: string; value: ReactNode; hint?: string }[] }) {
  return <section className="grid gap-2 sm:grid-cols-2 lg:grid-cols-4" aria-label="إجماليات كامل النتائج المطابقة">
    {items.map(item => <Card key={item.label}><CardContent className="p-3">
      <p className="text-xs text-muted-foreground">{item.label}</p>
      <p className="mt-1 text-lg font-bold tabular-nums">{item.value}</p>
      {item.hint && <p className="mt-1 text-[11px] text-muted-foreground">{item.hint}</p>}
    </CardContent></Card>)}
  </section>
}

export function R9PartyFilters({ idPrefix, filters, update, canViewCustomers, canViewEmployees, showStore = true }: {
  idPrefix: string; filters: ReportFilters; update: (changes: Partial<ReportFilters>) => void
  canViewCustomers: boolean; canViewEmployees: boolean; showStore?: boolean
}) {
  const stores = useReportStores()
  return <>
    {showStore && <Combobox id={`${idPrefix}-store`} className="w-48" label="المخزن"
      value={filters.storeId ?? null} onChange={value => update({ storeId: value ?? undefined })}
      options={[{ value: '', label: 'كل المخازن' }, ...(stores.data ?? []).map(store => ({ value: store.id, label: `${store.nameAr}${store.isPrimary ? ' · الرئيسي' : ''}` }))]}
      placeholder="كل المخازن" searchPlaceholder="ابحث عن مخزن" />}
    {canViewCustomers && <Combobox id={`${idPrefix}-customer`} className="w-52" label="العميل"
      value={filters.customerId ?? null} onChange={value => update({ customerId: value ?? undefined })}
      asyncSearch={async term => (await reportsApi.customers(term, filters.customerId)).map(customer => ({ value: customer.id, label: customer.nameAr, description: customer.code }))}
      placeholder="كل العملاء" searchPlaceholder="ابحث بالاسم أو الكود" emptyMessage="مفيش عملاء مطابقين" />}
    {canViewEmployees && <Combobox id={`${idPrefix}-employee`} className="w-52" label="الموظف"
      value={filters.employeeUserId ?? null} onChange={value => update({ employeeUserId: value ?? undefined })}
      asyncSearch={async term => (await reportsApi.employeeOptions(term, filters.employeeUserId)).map(employee => ({
        value: employee.userId, label: employee.name,
        description: employee.status === 'Active' ? employee.username : `${employee.username} · حساب غير نشط`,
      }))}
      placeholder="كل الموظفين" searchPlaceholder="ابحث بالاسم أو اسم المستخدم" emptyMessage="مفيش موظفين مطابقين" />}
  </>
}

/** Export/print always use the full filtered result; the backend rejects above 10,000. */
export function useR9Output<T>(request: ReportFilters, actions: {
  csv: (filters: ReportFilters) => Promise<{ blob: Blob; filename: string }>
  excel: (filters: ReportFilters) => Promise<{ blob: Blob; filename: string }>
  pdf: (filters: ReportFilters) => Promise<{ blob: Blob; filename: string }>
  fetchPage: (page: number, pageSize: number, signal: AbortSignal) => Promise<{ items: T[]; totalCount?: number; totalGroupCount?: number }>
}) {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const [printRows, setPrintRows] = useState<T[] | null>(null)
  const run = async (action: () => Promise<void>) => {
    setBusy(true); setError('')
    try { await action() } catch (cause) {
      setError(cause instanceof Error && cause.message ? cause.message : 'تعذر تجهيز المخرجات. ضيّق الفترة أو الفلاتر وجرب تاني.')
    } finally { setBusy(false) }
  }
  useEffect(() => {
    if (!printRows) return
    const frame = window.requestAnimationFrame(() => window.print())
    const afterPrint = () => setPrintRows(null)
    window.addEventListener('afterprint', afterPrint)
    return () => { window.cancelAnimationFrame(frame); window.removeEventListener('afterprint', afterPrint) }
  }, [printRows])
  return {
    busy, error, printRows,
    onCsv: () => void run(async () => { const file = await actions.csv(request); saveDownload(file.blob, file.filename) }),
    onExcel: () => void run(async () => { const file = await actions.excel(request); saveDownload(file.blob, file.filename) }),
    onPdf: () => void run(async () => { const file = await actions.pdf(request); saveDownload(file.blob, file.filename) }),
    onPrint: () => void run(async () => setPrintRows(await fetchAllReportPages(actions.fetchPage))),
  }
}

export function r9FilterSummary(filters: ReportFilters, search: string, extra?: string) {
  return [
    filters.storeId && 'مخزن محدد', filters.customerId && 'عميل محدد',
    filters.employeeUserId && 'موظف محدد', filters.accountId && 'حساب محدد',
    filters.settlement && `تسوية: ${filters.settlement}`,
    filters.paymentMethod && `طريقة دفع: ${filters.paymentMethod}`,
    filters.method && `طريقة دفع: ${filters.method}`,
    filters.disposition && `حالة مخزون: ${filters.disposition}`,
    filters.refundMethod && `طريقة رد: ${filters.refundMethod}`,
    filters.hasInvoice !== undefined && (filters.hasInvoice ? 'بفاتورة أصلية فقط' : 'بدون فاتورة أصلية فقط'),
    filters.status && `حالة: ${filters.status}`,
    filters.direction && `اتجاه الرصيد: ${filters.direction}`,
    filters.limitState && `حالة الحد: ${filters.limitState}`,
    filters.activity && `النشاط: ${filters.activity}`,
    filters.kind && `النوع: ${filters.kind}`,
    filters.asOf && `كما في: ${filters.asOf}`,
    filters.includeUndated && 'شامل بدون تاريخ عمل',
    filters.groupBy && `تجميع: ${filters.groupBy}`,
    filters.supplierId && 'مورد محدد', filters.productId && 'صنف محدد', filters.unitId && 'وحدة محددة',
    filters.dimension && `تجميع: ${filters.dimension}`, filters.basis && `أساس: ${filters.basis === 'cohort' ? 'فترة البيع' : 'فترة الحدوث'}`,
    filters.paymentMode && `طريقة شراء: ${filters.paymentMode}`,
    filters.financialState && `حالة مالية: ${filters.financialState}`,
    filters.issue && `مشكلة: ${filters.issue}`, filters.severity && `خطورة: ${filters.severity}`,
    filters.lifecycle && `حالة الصنف: ${filters.lifecycle}`, filters.source && `مصدر: ${filters.source}`,
    filters.movementType && `نوع الحركة: ${filters.movementType}`, filters.reason && `السبب: ${filters.reason}`,
    filters.costStatus && `حالة التكلفة: ${filters.costStatus}`, filters.linkStatus && `حالة الربط: ${filters.linkStatus}`, filters.module && `وحدة: ${filters.module}`, filters.action && `عملية: ${filters.action}`, filters.result && `نتيجة: ${filters.result}`, filters.resourceType && `نوع سجل: ${filters.resourceType}`, filters.exceptionsOnly !== undefined && (filters.exceptionsOnly ? 'استثناءات بس' : 'كل الأحداث'), filters.section && `قسم: ${filters.section}`, filters.entityType && `نوع: ${filters.entityType}`, filters.asOfBusinessDate && `تقييم حتى: ${filters.asOfBusinessDate}`,
    filters.periodDays && `فترة المراجعة: ${filters.periodDays} يوم`, filters.sessionId && 'جلسة جرد محددة',
    filters.variance && `اتجاه الفرق: ${filters.variance}`, filters.category && `الفئة: ${filters.category}`,
    filters.bucket && `حالة الصلاحية: ${filters.bucket}`, filters.horizonDays && `أفق الصلاحية: ${filters.horizonDays} يوم`,
    search.trim() && `بحث: ${search.trim()}`,
    `الترتيب: ${filters.sortBy ?? 'الأحدث'} ${filters.sortDirection === 'asc' ? 'تصاعدي' : 'تنازلي'}`,
    extra,
  ].filter(Boolean).join(' · ') || 'بدون فلاتر إضافية'
}

export function r9GeneratedAt(timeZoneId?: string) {
  return new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'short', timeZone: timeZoneId ?? 'Africa/Cairo' }).format(new Date())
}
