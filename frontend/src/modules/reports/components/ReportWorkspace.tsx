import { useEffect, useRef, useState, type ReactNode } from 'react'
import { useSearchParams } from 'react-router-dom'
import { Download, RotateCcw, Save, Trash2, SlidersHorizontal } from 'lucide-react'
import { Button, Combobox, Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, FilterBar, Input, PageHeader, SearchField } from '@/common/components'
import type { ReportFilters } from '../services/reports.api'
import { usePharmacyTime } from '@/modules/platform'
import { useReportCatalog, useReportPreferences, useUpdateReportPreferences } from '../hooks/use-reports'
import type { SavedReportView } from '../types/reports.types'

function shift(date: string, delta: number) {
  if (!date) return ''
  const value = new Date(`${date}T00:00:00Z`)
  value.setUTCDate(value.getUTCDate() + delta)
  return value.toISOString().slice(0, 10)
}
function monthStart(date: string, offset: number) {
  if (!date) return ''
  const value = new Date(`${date}T00:00:00Z`)
  value.setUTCDate(1)
  value.setUTCMonth(value.getUTCMonth() + offset)
  return value.toISOString().slice(0, 10)
}


const URL_FILTER_KEYS = ['from','to','storeId','customerId','employeeUserId','accountId','settlement','paymentMethod','method','disposition','refundMethod','hasInvoice','status','groupBy','productId','direction','limitState','activity','kind','asOf','includeUndated','supplierId','unitId','paymentMode','financialState','issue','severity','lifecycle','source','movementType','reason','costStatus','asOfBusinessDate','periodDays','sessionId','variance','category','bucket','horizonDays','expiryFrom','expiryTo','includeZero','accountType','currency','categoryId','employeeId','recurrence','document','discrepanciesOnly','dimension','basis','groupKey','linkStatus','module','action','result','resourceType','exceptionsOnly','section','entityType','insertedFrom','insertedTo','sourceTable','expiringAfter','expiringBefore'] as const
const URL_BOOLEAN_KEYS = new Set(['hasInvoice','includeUndated','discrepanciesOnly','exceptionsOnly','includeZero'])
const URL_NUMBER_KEYS = new Set(['horizonDays','periodDays'])

/** R17: legacy report pages keep filters+search in the URL like every other
 * report, so back navigation and shared links restore the exact result. */
export function useUrlReportFilters<T extends ReportFilters = ReportFilters>(defaults: Partial<NoInfer<T>> = {}, force: Partial<NoInfer<T>> = {}) {
  const [searchParams, setSearchParams] = useSearchParams()
  const [filters, setFilters] = useState<T>(() => {
    const initial: ReportFilters = { page: 1, pageSize: 25, ...defaults }
    for (const key of URL_FILTER_KEYS) {
      const value = searchParams.get(key)
      if (value) Object.assign(initial, { [key]: URL_BOOLEAN_KEYS.has(key) ? value === 'true' : URL_NUMBER_KEYS.has(key) ? Number(value) || undefined : value })
    }
    if (searchParams.get('search')) initial.search = searchParams.get('search') ?? undefined
    if (searchParams.get('sortBy')) initial.sortBy = searchParams.get('sortBy') ?? undefined
    if (searchParams.get('sortDirection')) initial.sortDirection = searchParams.get('sortDirection') === 'asc' ? 'asc' : 'desc'
    const page = Number(searchParams.get('page')); if (page > 1) initial.page = page
    const pageSize = Number(searchParams.get('pageSize')); if ([10,25,50,100].includes(pageSize)) initial.pageSize = pageSize
    return { ...initial, ...force } as T
  })
  const [search, setSearch] = useState(() => searchParams.get('search') ?? '')
  useEffect(() => {
    const next = new URLSearchParams()
    for (const key of URL_FILTER_KEYS) {
      const value = filters[key as keyof ReportFilters]
      if (value !== undefined && value !== null && value !== '') next.set(key, String(value))
    }
    const effectiveSearch = search.trim() || filters.search?.trim()
    if (effectiveSearch) next.set('search', effectiveSearch)
    if (filters.sortBy && filters.sortBy !== defaults.sortBy) next.set('sortBy', filters.sortBy)
    if (filters.sortDirection && filters.sortDirection !== (defaults.sortDirection ?? 'desc')) next.set('sortDirection', filters.sortDirection)
    if ((filters.page ?? 1) > 1) next.set('page', String(filters.page))
    if ((filters.pageSize ?? 25) !== 25) next.set('pageSize', String(filters.pageSize))
    if (next.toString() !== searchParams.toString()) setSearchParams(next, { replace: true })
  }, [filters, search])
  return { filters, setFilters, search, setSearch }
}

export function useReportSearch(value: string) {
  const [search, setSearch] = useState(value)
  useEffect(() => {
    const timer = window.setTimeout(() => setSearch(value.trim()), 300)
    return () => window.clearTimeout(timer)
  }, [value])
  return search
}

type ReportColumnOption = { id: string; label: string }

export function SavedViewsToolbar({ reportId, filters, search, visibleColumns, onApply }: { reportId: string; filters: ReportFilters; search?: string; visibleColumns: string[]; onApply: (filters: ReportFilters, search: string, columns: string[]) => void }) {
  const preferences = useReportPreferences()
  const catalog = useReportCatalog()
  const update = useUpdateReportPreferences()
  const [open, setOpen] = useState(false)
  const [name, setName] = useState('')
  const views = (preferences.data?.savedViews ?? []).filter(view => view.reportId === reportId)
  const [selectedId, setSelectedId] = useState('')
  const save = () => {
    if (!preferences.data || !name.trim()) return
    const normalizedFilters: Record<string, string> = {}
    for (const [key, value] of Object.entries(filters)) {
      if (value === undefined || value === null || key === 'page') continue
      const reportKey = reportId === 'sales.legacy-activity' ? ({ from: 'insertedFrom', to: 'insertedTo' }[key] ?? key) : key
      normalizedFilters[reportKey] = String(value)
    }
    if (search?.trim()) normalizedFilters.search = search.trim()
    const view: SavedReportView = { id: crypto.randomUUID(), reportId, definitionVersion: catalog.data?.find(item => item.id === reportId)?.version ?? 1, name: name.trim(), filters: normalizedFilters, visibleColumns }
    update.mutate({ concurrencyToken: preferences.data.concurrencyToken, favoriteReportIds: preferences.data.favoriteReportIds, recentReportIds: preferences.data.recentReportIds, savedViews: [view, ...preferences.data.savedViews].slice(0, 100), defaultColumnsByReport: preferences.data.defaultColumnsByReport }, { onSuccess: () => { setName(''); setOpen(false); setSelectedId(view.id) } })
  }
  const apply = () => {
    const view = views.find(item => item.id === selectedId)
    if (!view) return
    const values: Record<string, string> = { ...view.filters }
    if (reportId === 'sales.legacy-activity') { values.from = values.insertedFrom ?? ''; values.to = values.insertedTo ?? ''; delete values.insertedFrom; delete values.insertedTo }
    const next: ReportFilters = { page: 1, pageSize: Number(values.pageSize ?? filters.pageSize ?? 25), sortBy: values.sortBy, sortDirection: values.sortDirection === 'asc' ? 'asc' : 'desc' }
    for (const [key, value] of Object.entries(values)) if (key !== 'pageSize' && key !== 'sortBy' && key !== 'sortDirection' && key !== 'search')
      Object.assign(next, { [key]: ['hasInvoice', 'discrepanciesOnly', 'includeZero', 'includeUndated', 'exceptionsOnly'].includes(key) ? value === 'true' : value })
    onApply(next, values.search ?? '', view.visibleColumns)
  }
  const remove = (view: SavedReportView) => {
    if (!preferences.data) return
    update.mutate({ concurrencyToken: preferences.data.concurrencyToken, favoriteReportIds: preferences.data.favoriteReportIds, recentReportIds: preferences.data.recentReportIds, savedViews: preferences.data.savedViews.filter(item => item.id !== view.id), defaultColumnsByReport: preferences.data.defaultColumnsByReport })
  }
  return <div className="flex min-w-0 flex-wrap items-center gap-1 print:hidden">
    {views.length > 0 && <><Combobox id={`saved-view-${reportId}`} label="اختيار عرض محفوظ" className="w-36" value={selectedId || null} onChange={value => setSelectedId(value ?? '')} options={views.map(view => ({ value: view.id, label: view.name }))} placeholder="عروض محفوظة" searchPlaceholder="ابحث عن عرض"/><Button type="button" variant="outline" size="sm" className="h-9" disabled={!selectedId || update.isPending} onClick={apply}>تطبيق</Button>{selectedId && <Button type="button" variant="ghost" size="icon" className="size-9" aria-label="حذف العرض المحفوظ" disabled={update.isPending} onClick={() => { const view = views.find(item => item.id === selectedId); if (view) remove(view); setSelectedId('') }}><Trash2 className="size-4"/></Button>}</>}
    <Button type="button" variant="outline" size="sm" className="h-9" disabled={!preferences.data || update.isPending} onClick={() => setOpen(true)}><Save className="me-1 size-4"/>حفظ العرض</Button>
    <Dialog open={open} onOpenChange={setOpen} size="sm" titleId="save-report-view-title" descriptionId="save-report-view-description">
      <DialogHeader><DialogTitle id="save-report-view-title">حفظ عرض التقرير</DialogTitle><DialogDescription id="save-report-view-description">هنحفظ الفلاتر الحالية لحسابك عشان ترجع لها بسرعة.</DialogDescription></DialogHeader>
      <DialogContent><label className="grid gap-1.5 text-sm font-medium">اسم العرض<Input autoFocus maxLength={60} value={name} onChange={event => setName(event.target.value)} placeholder="مثال: مخزون قربت صلاحيته"/></label></DialogContent>
      <DialogFooter showCancel onCancel={() => setOpen(false)}><Button type="button" disabled={!name.trim() || update.isPending} onClick={save}>{update.isPending ? 'بيتحفظ…' : 'حفظ العرض'}</Button></DialogFooter>
    </Dialog>
  </div>
}

export function ReportWorkspace({ title, purpose, actions, filters, onFiltersChange, search, onSearchChange, reportId, showPeriod = true, periodOptional = false, children, printDocument, columnOptions = [], visibleColumns, onVisibleColumnsChange, toolbarFilters }: {
  title: string; purpose: string; actions?: ReactNode; filters?: ReportFilters; onFiltersChange?: (filters: ReportFilters) => void; search?: string; onSearchChange?: (value: string) => void; reportId?: string; showPeriod?: boolean; periodOptional?: boolean; children: ReactNode; printDocument?: ReactNode; columnOptions?: ReportColumnOption[]; visibleColumns?: string[]; onVisibleColumnsChange?: (columns: string[]) => void; toolbarFilters?: ReactNode
}) {
  const businessTime = usePharmacyTime()
  const viewOptionsRef = useRef<HTMLDetailsElement>(null)
  const today = businessTime.data?.businessDate ?? ''
  const selectedFrom = filters?.from ?? (periodOptional ? '' : today ? shift(today, -29) : '')
  const selectedTo = filters?.to ?? (periodOptional ? '' : today)
  const setPeriod = (from: string, to: string) => {
    if (periodOptional && (!from || !to)) { onFiltersChange?.({ ...filters, from: undefined, to: undefined, page: 1 }); return }
    if (from && to) onFiltersChange?.({ ...filters, from, to, page: 1 })
  }
  const defaultFrom = today ? shift(today, -29) : ''
  const applied = [showPeriod && filters?.from && (periodOptional || filters.from !== defaultFrom || filters.to !== today) ? 'الفترة' : null, search?.trim() ? 'بحث' : null, filters?.storeId ? 'مخزن' : null, filters?.customerId ? 'عميل' : null, filters?.status || filters?.costStatus ? 'حالة' : null, filters?.expiringAfter || filters?.expiringBefore ? 'صلاحية' : null].filter(Boolean).length
  return <main data-report-workspace data-print-title={title} className="mx-auto w-full max-w-[1600px] space-y-3 p-3 md:p-5 print:p-0">
    <PageHeader title={title} subtitle={<span>{purpose}<span className="ms-2 text-muted-foreground">• بتوقيت الصيدلية</span></span>} breadcrumbs={[{ label: 'التقارير', href: '/reports' }, { label: title }]} secondaryActions={<div className="flex w-full max-w-full flex-wrap justify-end gap-2 print:hidden sm:w-auto">{actions}</div>} />
    <div className="report-screen-content space-y-3">
    {filters && onFiltersChange && <FilterBar activeFilterCount={applied} onResetFilters={() => { onFiltersChange({ page: 1, pageSize: filters.pageSize }); onSearchChange?.('') }} searchInput={search !== undefined && onSearchChange ? <SearchField className="min-w-full sm:min-w-0" value={search} onChange={onSearchChange} placeholder="ابحث في نتائج التقرير" shortcut="F2"/> : undefined} className="flex-col items-stretch gap-2 rounded-lg border border-border bg-card p-2.5 shadow-sm print:hidden sm:flex-row sm:items-center">
      {showPeriod && <div className="flex flex-wrap items-center gap-1.5">
        <label className="grid gap-0.5 text-[11px] font-medium text-muted-foreground">من<input aria-label="من تاريخ" type="date" className="h-8 w-[calc(50vw-2rem)] max-w-32 rounded-md border border-input bg-background px-1.5 text-xs text-foreground" value={selectedFrom} max={selectedTo || undefined} onChange={event => setPeriod(event.target.value, selectedTo)} /></label>
        <label className="grid gap-0.5 text-[11px] font-medium text-muted-foreground">إلى<input aria-label="إلى تاريخ" type="date" className="h-8 w-[calc(50vw-2rem)] max-w-32 rounded-md border border-input bg-background px-1.5 text-xs text-foreground" value={selectedTo} min={selectedFrom || undefined} max={today || undefined} onChange={event => setPeriod(selectedFrom, event.target.value)} /></label>
        <div className="flex min-w-0 flex-nowrap items-center gap-0.5 overflow-x-auto" role="group" aria-label="فترات سريعة">{periodOptional && <Button type="button" size="sm" variant={!filters?.from && !filters?.to ? 'secondary' : 'ghost'} className="h-8 px-2 text-xs" onClick={() => setPeriod('', '')}>كل الفترات</Button>}{[['today','النهارده',today,today],['7','7 أيام',shift(today,-6),today],['30','30 يوم',shift(today,-29),today],['month','الشهر',monthStart(today,0),today]].map(([key,label,from,to]) => <Button key={key} type="button" size="sm" disabled={!today} variant={selectedFrom===from&&selectedTo===to?'secondary':'ghost'} className="h-8 px-2 text-xs" onClick={() => setPeriod(from,to)}>{label}</Button>)}
          <details className="relative"><summary className="flex h-8 cursor-pointer list-none items-center rounded-md px-2 text-xs text-muted-foreground hover:bg-muted focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring">المزيد</summary><div className="absolute end-0 top-9 z-30 grid min-w-36 rounded-md border border-border bg-popover p-1 shadow-lg">{[['yesterday','امبارح',shift(today,-1),shift(today,-1)],['previous','الشهر اللي فات',monthStart(today,-1),shift(monthStart(today,0),-1)],['year','السنة الحالية',today ? `${today.slice(0,4)}-01-01` : '',today]].map(([key,label,from,to]) => <Button key={key} type="button" size="sm" variant="ghost" disabled={!today} className="justify-start text-xs" onClick={() => setPeriod(from,to)}>{label}</Button>)}</div></details>
        </div>
      </div>}
      {toolbarFilters && <><div className="hidden sm:block">{toolbarFilters}</div><details className="relative sm:hidden"><summary className="flex h-9 cursor-pointer list-none items-center rounded-md border border-input bg-background px-3 text-xs font-medium focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring">فلاتر إضافية</summary><div className="absolute end-0 top-10 z-30 w-[min(92vw,34rem)] rounded-md border border-border bg-popover p-3 shadow-lg">{toolbarFilters}</div></details></>}
      <span className="flex h-8 items-center gap-1 text-[11px] text-muted-foreground"><RotateCcw className="size-3"/>فلاتر {applied}</span>
      <details ref={viewOptionsRef} data-report-view-options className="relative ms-auto print:hidden"><summary className="flex h-9 cursor-pointer list-none items-center rounded-md border border-input bg-background px-3 text-xs font-medium focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring">خيارات العرض</summary><div className="absolute end-0 top-10 z-30 flex w-max max-w-[92vw] flex-wrap items-center gap-1.5 rounded-md border border-border bg-popover p-2 shadow-lg">{reportId && filters && onFiltersChange && columnOptions.length > 0 && <ReportColumnsButton reportId={reportId} options={columnOptions} visible={visibleColumns ?? columnOptions.map(item => item.id)} onChange={onVisibleColumnsChange ?? (() => {})} onDone={() => { if (viewOptionsRef.current) viewOptionsRef.current.open = false }}/>}{reportId && filters && onFiltersChange && <SavedViewsToolbar reportId={reportId} filters={filters} search={search} visibleColumns={visibleColumns ?? columnOptions.map(item => item.id)} onApply={(value, savedSearch, columns) => { onFiltersChange(value); onSearchChange?.(savedSearch); onVisibleColumnsChange?.(columns); if (viewOptionsRef.current) viewOptionsRef.current.open = false }}/>}</div></details>
    </FilterBar>}
    {children}
    </div>
    {printDocument}
  </main>
}

function ReportColumnsButton({ reportId, options, visible, onChange, onDone }: { reportId: string; options: ReportColumnOption[]; visible: string[]; onChange: (value: string[]) => void; onDone: () => void }) {
  const preferences = useReportPreferences()
  const update = useUpdateReportPreferences()
  const [open, setOpen] = useState(false)
  const initialized = useRef(false)
  const optionIds = options.map(option => option.id)
  const optionKey = optionIds.join('|')
  useEffect(() => {
    if (!preferences.data || initialized.current) return
    initialized.current = true
    const saved = preferences.data.defaultColumnsByReport[reportId]
    if (saved?.length) {
      const available = new Set(optionKey.split('|'))
      const allowed = saved.filter(id => available.has(id))
      if (allowed.length) onChange(allowed)
    }
  }, [onChange, optionKey, preferences.data, reportId])
  const saveDefaults = () => {
    if (!preferences.data || update.isPending || visible.length === 0) return
    const defaultColumnsByReport = { ...preferences.data.defaultColumnsByReport, [reportId]: visible }
    update.mutate({ concurrencyToken: preferences.data.concurrencyToken, favoriteReportIds: preferences.data.favoriteReportIds, recentReportIds: preferences.data.recentReportIds, savedViews: preferences.data.savedViews, defaultColumnsByReport }, { onSuccess: () => { setOpen(false); onDone() } })
  }
  return <><Button type="button" variant="outline" size="sm" className="h-9" onClick={() => setOpen(true)} aria-label={`اختيار أعمدة ${reportId}`}><SlidersHorizontal className="me-1 size-3.5"/>الأعمدة</Button><Dialog open={open} onOpenChange={setOpen} size="sm" titleId={`columns-${reportId}-title`} descriptionId={`columns-${reportId}-description`}><DialogHeader><DialogTitle id={`columns-${reportId}-title`}>أعمدة التقرير</DialogTitle><DialogDescription id={`columns-${reportId}-description`}>اختار الأعمدة اللي تظهر في جدول التقرير، واحفظها كاختيار افتراضي لحسابك.</DialogDescription></DialogHeader><DialogContent><div className="grid gap-1 sm:grid-cols-2">{options.map(column => <Button key={column.id} type="button" variant={visible.includes(column.id) ? 'secondary' : 'outline'} aria-pressed={visible.includes(column.id)} className="justify-start" onClick={() => onChange(visible.includes(column.id) ? visible.filter(item => item !== column.id) : [...visible, column.id])}>{visible.includes(column.id) ? '✓ ' : ''}{column.label}</Button>)}</div></DialogContent><DialogFooter showCancel onCancel={() => setOpen(false)}><Button type="button" variant="outline" disabled={!preferences.data || update.isPending || visible.length === 0} onClick={saveDefaults}>حفظ كاختيار افتراضي</Button><Button type="button" onClick={() => { setOpen(false); onDone() }}>تم</Button></DialogFooter></Dialog></>
}

export function ExportButton({ onClick, label = 'تصدير CSV' }: { onClick: () => void; label?: string }) {
  return <Button variant="outline" onClick={onClick}><Download className="me-2 size-4"/>{label}</Button>
}

export function saveDownload(blob: Blob, filename: string) {
  const url = URL.createObjectURL(blob)
  const anchor = document.createElement('a')
  anchor.href = url
  anchor.download = filename
  anchor.click()
  window.setTimeout(() => URL.revokeObjectURL(url), 1000)
}
