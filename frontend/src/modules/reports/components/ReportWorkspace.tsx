import { useEffect, useState, type ReactNode } from 'react'
import { Download, Printer, RotateCcw } from 'lucide-react'
import { Button, FilterBar, PageHeader, SearchField } from '@/common/components'
import type { ReportFilters } from '../services/reports.api'
import { usePharmacyTime } from '@/modules/platform'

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

export function ReportWorkspace({ title, purpose, actions, filters, onFiltersChange, search, onSearchChange, showPeriod = true, children }: {
  title: string; purpose: string; actions?: ReactNode; filters?: ReportFilters; onFiltersChange?: (filters: ReportFilters) => void; search?: string; onSearchChange?: (value: string) => void; showPeriod?: boolean; children: ReactNode
}) {
  const businessTime = usePharmacyTime()
  const today = businessTime.data?.businessDate ?? ''
  const selectedFrom = filters?.from ?? (today ? shift(today, -29) : '')
  const selectedTo = filters?.to ?? today
  const setPeriod = (from: string, to: string) => onFiltersChange?.({ ...filters, from, to, page: 1 })
  const applied = [filters?.from && filters.from !== selectedFrom ? 'الفترة' : null, filters?.search ? 'بحث' : null, filters?.storeId ? 'مخزن' : null, filters?.customerId ? 'عميل' : null].filter(Boolean).length
  return <main className="mx-auto w-full max-w-[1600px] space-y-4 p-4 md:p-6 print:p-0">
    <PageHeader title={title} subtitle={<span>{purpose}<span className="ms-2 text-muted-foreground">• توقيت الصيدلية: {businessTime.data?.timeZoneId ?? 'جارٍ التحديد'}</span></span>} breadcrumbs={[{ label: 'التقارير', href: '/reports' }, { label: title }]} secondaryActions={<div className="flex gap-2 print:hidden">{actions}<Button variant="outline" onClick={() => window.print()}><Printer className="me-2 size-4"/>طباعة</Button></div>} />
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
    <div className="print:hidden" />
    {children}
  </main>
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
