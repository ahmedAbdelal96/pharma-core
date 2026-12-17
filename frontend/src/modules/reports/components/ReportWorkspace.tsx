import { useEffect, useRef, useState, type ReactNode } from 'react'
import { Download, Printer, RotateCcw, Save, Trash2 } from 'lucide-react'
import { Button, Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, FilterBar, Input, PageHeader, SearchField } from '@/common/components'
import type { ReportFilters } from '../services/reports.api'
import { usePharmacyTime } from '@/modules/platform'
import { useReportPreferences, useUpdateReportPreferences } from '../hooks/use-reports'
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

export function useReportSearch(value: string) {
  const [search, setSearch] = useState(value)
  useEffect(() => {
    const timer = window.setTimeout(() => setSearch(value.trim()), 300)
    return () => window.clearTimeout(timer)
  }, [value])
  return search
}

type ReportColumnOption = { id: string; label: string }

function SavedViewsToolbar({ reportId, filters, search, visibleColumns, onApply }: { reportId: string; filters: ReportFilters; search?: string; visibleColumns: string[]; onApply: (filters: ReportFilters, search: string, columns: string[]) => void }) {
  const preferences = useReportPreferences()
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
    const view: SavedReportView = { id: crypto.randomUUID(), reportId, definitionVersion: 1, name: name.trim(), filters: normalizedFilters, visibleColumns }
    update.mutate({ concurrencyToken: preferences.data.concurrencyToken, favoriteReportIds: preferences.data.favoriteReportIds, recentReportIds: preferences.data.recentReportIds, savedViews: [view, ...preferences.data.savedViews].slice(0, 20), defaultColumnsByReport: preferences.data.defaultColumnsByReport }, { onSuccess: () => { setName(''); setOpen(false); setSelectedId(view.id) } })
  }
  const apply = () => {
    const view = views.find(item => item.id === selectedId)
    if (!view) return
    const values: Record<string, string> = { ...view.filters }
    if (reportId === 'sales.legacy-activity') { values.from = values.insertedFrom ?? ''; values.to = values.insertedTo ?? ''; delete values.insertedFrom; delete values.insertedTo }
    const next: ReportFilters = { page: 1, pageSize: Number(values.pageSize ?? filters.pageSize ?? 25), sortBy: values.sortBy, sortDirection: values.sortDirection === 'asc' ? 'asc' : 'desc' }
    for (const [key, value] of Object.entries(values)) if (key !== 'pageSize' && key !== 'sortBy' && key !== 'sortDirection' && key !== 'search') Object.assign(next, { [key]: value })
    onApply(next, values.search ?? '', view.visibleColumns)
  }
  const remove = (view: SavedReportView) => {
    if (!preferences.data) return
    update.mutate({ concurrencyToken: preferences.data.concurrencyToken, favoriteReportIds: preferences.data.favoriteReportIds, recentReportIds: preferences.data.recentReportIds, savedViews: preferences.data.savedViews.filter(item => item.id !== view.id), defaultColumnsByReport: preferences.data.defaultColumnsByReport })
  }
  return <div className="flex flex-wrap items-center gap-2 print:hidden">
    <span className="text-xs font-medium text-muted-foreground">عروض محفوظة</span>
    <select aria-label="اختيار عرض محفوظ" className="h-9 max-w-56 rounded-md border border-input bg-background px-2 text-sm" value={selectedId} onChange={event => setSelectedId(event.target.value)}>
      <option value="">اختار عرض</option>{views.map(view => <option key={view.id} value={view.id}>{view.name}</option>)}
    </select>
    <Button type="button" variant="outline" size="sm" disabled={!selectedId || update.isPending} onClick={apply}>عرض</Button>
    {selectedId && <Button type="button" variant="ghost" size="sm" aria-label="حذف العرض المحفوظ" disabled={update.isPending} onClick={() => { const view = views.find(item => item.id === selectedId); if (view) remove(view); setSelectedId('') }}><Trash2 className="size-4"/></Button>}
    <Button type="button" variant="outline" size="sm" disabled={!preferences.data || update.isPending} onClick={() => setOpen(true)}><Save className="me-1 size-4"/>حفظ الفلاتر</Button>
    <Dialog open={open} onOpenChange={setOpen} size="sm" titleId="save-report-view-title" descriptionId="save-report-view-description">
      <DialogHeader><DialogTitle id="save-report-view-title">حفظ عرض التقرير</DialogTitle><DialogDescription id="save-report-view-description">هنحفظ الفلاتر الحالية لحسابك عشان ترجع لها بسرعة.</DialogDescription></DialogHeader>
      <DialogContent><label className="grid gap-1.5 text-sm font-medium">اسم العرض<Input autoFocus maxLength={60} value={name} onChange={event => setName(event.target.value)} placeholder="مثال: مخزون قربت صلاحيته"/></label></DialogContent>
      <DialogFooter showCancel onCancel={() => setOpen(false)}><Button type="button" disabled={!name.trim() || update.isPending} onClick={save}>{update.isPending ? 'بيتحفظ…' : 'حفظ العرض'}</Button></DialogFooter>
    </Dialog>
  </div>
}

export function ReportWorkspace({ title, purpose, actions, filters, onFiltersChange, search, onSearchChange, reportId, showPeriod = true, children, columnOptions = [], visibleColumns, onVisibleColumnsChange }: {
  title: string; purpose: string; actions?: ReactNode; filters?: ReportFilters; onFiltersChange?: (filters: ReportFilters) => void; search?: string; onSearchChange?: (value: string) => void; reportId?: string; showPeriod?: boolean; children: ReactNode; columnOptions?: ReportColumnOption[]; visibleColumns?: string[]; onVisibleColumnsChange?: (columns: string[]) => void
}) {
  const businessTime = usePharmacyTime()
  const today = businessTime.data?.businessDate ?? ''
  const selectedFrom = filters?.from ?? (today ? shift(today, -29) : '')
  const selectedTo = filters?.to ?? today
  const setPeriod = (from: string, to: string) => onFiltersChange?.({ ...filters, from, to, page: 1 })
  const applied = [filters?.from && filters.from !== selectedFrom ? 'الفترة' : null, filters?.search ? 'بحث' : null, filters?.storeId ? 'مخزن' : null, filters?.customerId ? 'عميل' : null].filter(Boolean).length
  const printFilters = [filters?.from && `من ${filters.from}`, filters?.to && `إلى ${filters.to}`, filters?.storeId && `معرف المخزن: ${filters.storeId}`, filters?.customerId && `معرف العميل: ${filters.customerId}`, search?.trim() && `بحث: ${search.trim()}`].filter(Boolean).join(' · ')
  return <main data-report-workspace data-print-title={title} className="mx-auto w-full max-w-[1600px] space-y-4 p-4 md:p-6 print:p-0">
    <PageHeader title={title} subtitle={<span>{purpose}<span className="ms-2 text-muted-foreground">• بتوقيت الصيدلية</span></span>} breadcrumbs={[{ label: 'التقارير', href: '/reports' }, { label: title }]} secondaryActions={<div className="flex w-full max-w-full flex-wrap justify-end gap-2 print:hidden sm:w-auto">{actions}<Button variant="outline" onClick={() => window.print()}><Printer className="me-2 size-4"/>طباعة</Button></div>} />
    <div className="hidden border-b-2 border-primary pb-3 print:block">
      <div className="flex items-start justify-between gap-4"><div><p className="text-xs font-semibold uppercase tracking-wide text-primary">PharmaCore · إدارة الصيدلية</p><h1 className="mt-1 text-xl font-bold">{title}</h1></div><p className="text-xs text-muted-foreground">تاريخ الطباعة: {new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'short', timeZone: businessTime.data?.timeZoneId ?? 'Africa/Cairo' }).format(new Date())}</p></div>
      <p className="mt-2 text-xs">الفلاتر: {printFilters || 'بدون فلاتر إضافية'}{filters?.page ? ` · صفحة ${filters.page}` : ''}</p>
      <p className="mt-1 text-xs text-muted-foreground">تظهر في الطباعة النتائج المعروضة حاليًا على الشاشة. استخدم تصدير Excel أو CSV للحصول على كامل النتائج المطابقة.</p>
    </div>
    {filters && onFiltersChange && <FilterBar activeFilterCount={applied} onResetFilters={() => { onFiltersChange({ page: 1, pageSize: filters.pageSize }); onSearchChange?.('') }} searchInput={search !== undefined && onSearchChange ? <SearchField value={search} onChange={onSearchChange} placeholder="ابحث في نتائج التقرير" shortcut="F2"/> : undefined} className="items-end print:hidden">
      <div className="flex flex-wrap items-end gap-2">
        {showPeriod && <>
        <label className="grid gap-1 text-xs font-medium text-muted-foreground">من تاريخ<input type="date" className="h-9 rounded-md border border-input bg-background px-2 text-sm text-foreground" value={selectedFrom} max={selectedTo || undefined} onChange={event => setPeriod(event.target.value, selectedTo)} /></label>
        <label className="grid gap-1 text-xs font-medium text-muted-foreground">إلى تاريخ<input type="date" className="h-9 rounded-md border border-input bg-background px-2 text-sm text-foreground" value={selectedTo} min={selectedFrom || undefined} max={today || undefined} onChange={event => setPeriod(selectedFrom, event.target.value)} /></label>
        <div className="flex flex-wrap gap-1" role="group" aria-label="فترات سريعة">
          {[['today','النهارده',today,today],['yesterday','امبارح',shift(today,-1),shift(today,-1)],['7','آخر 7 أيام',shift(today,-6),today],['30','آخر 30 يوم',shift(today,-29),today],['month','الشهر الحالي',monthStart(today,0),today],['previous','الشهر اللي فات',monthStart(today,-1),shift(monthStart(today,0),-1)],['year','السنة الحالية',today ? `${today.slice(0,4)}-01-01` : '',today]].map(([key,label,from,to]) => <Button key={key} type="button" size="sm" disabled={!today} variant={selectedFrom===from&&selectedTo===to?'secondary':'ghost'} className="h-8 px-2 text-xs" onClick={() => setPeriod(from,to)}>{label}</Button>)}
        </div>
        </>}
        <span className="flex h-8 items-center gap-1 text-xs text-muted-foreground"><RotateCcw className="size-3.5"/>الفلاتر المطبقة: {applied}</span>
      </div>
    </FilterBar>}
    {reportId && filters && onFiltersChange && columnOptions.length > 0 && <div className="print:hidden"><ReportColumnsButton reportId={reportId} options={columnOptions} visible={visibleColumns ?? columnOptions.map(item => item.id)} onChange={onVisibleColumnsChange ?? (() => {})}/></div>}
    {reportId && filters && onFiltersChange && <SavedViewsToolbar reportId={reportId} filters={filters} search={search} visibleColumns={visibleColumns ?? columnOptions.map(item => item.id)} onApply={(value, savedSearch, columns) => { onFiltersChange(value); onSearchChange?.(savedSearch); onVisibleColumnsChange?.(columns) }}/>}
    {children}
  </main>
}

function ReportColumnsButton({ reportId, options, visible, onChange }: { reportId: string; options: ReportColumnOption[]; visible: string[]; onChange: (value: string[]) => void }) {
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
    update.mutate({ concurrencyToken: preferences.data.concurrencyToken, favoriteReportIds: preferences.data.favoriteReportIds, recentReportIds: preferences.data.recentReportIds, savedViews: preferences.data.savedViews, defaultColumnsByReport }, { onSuccess: () => setOpen(false) })
  }
  return <><Button type="button" variant="outline" size="sm" onClick={() => setOpen(true)} aria-label={`اختيار أعمدة ${reportId}`}>الأعمدة الظاهرة ({visible.length})</Button><Dialog open={open} onOpenChange={setOpen} size="sm" titleId={`columns-${reportId}-title`} descriptionId={`columns-${reportId}-description`}><DialogHeader><DialogTitle id={`columns-${reportId}-title`}>أعمدة التقرير</DialogTitle><DialogDescription id={`columns-${reportId}-description`}>اختار الأعمدة اللي تظهر في جدول التقرير، واحفظها كاختيار افتراضي لحسابك.</DialogDescription></DialogHeader><DialogContent><div className="grid gap-1 sm:grid-cols-2">{options.map(column => <Button key={column.id} type="button" variant={visible.includes(column.id) ? 'secondary' : 'outline'} aria-pressed={visible.includes(column.id)} className="justify-start" onClick={() => onChange(visible.includes(column.id) ? visible.filter(item => item !== column.id) : [...visible, column.id])}>{visible.includes(column.id) ? '✓ ' : ''}{column.label}</Button>)}</div></DialogContent><DialogFooter showCancel onCancel={() => setOpen(false)}><Button type="button" variant="outline" disabled={!preferences.data || update.isPending || visible.length === 0} onClick={saveDefaults}>حفظ كاختيار افتراضي</Button><Button type="button" onClick={() => setOpen(false)}>تم</Button></DialogFooter></Dialog></>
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
