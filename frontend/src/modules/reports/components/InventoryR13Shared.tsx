import { Link } from 'react-router-dom'
import { Combobox } from '@/common/components'
import type { ReportFilters } from '../services/reports.api'
import { useReportStores } from '../hooks/use-reports'
import type { R13Action } from '../types/inventory-r13.types'

export const r13Masked = 'محجوب بالصلاحية'
export const r13Unknown = 'غير محسوم'

/** Backend-provided action links to existing flows only. */
export function R13Actions({ actions }: { actions?: R13Action[] | null }) {
  if (!actions?.length) return <span className="text-muted-foreground">—</span>
  return <span className="flex flex-wrap gap-1">
    {actions.map(action =>
      <Link key={`${action.kind}-${action.path}`} to={action.path}
        className="rounded-md bg-muted/60 px-1.5 py-0.5 text-[11px] font-medium text-primary hover:underline">
        {action.labelAr}
      </Link>)}
  </span>
}

export function R13StoreFilter({ idPrefix, filters, update }: {
  idPrefix: string; filters: ReportFilters
  update: (changes: Partial<ReportFilters>) => void
}) {
  const stores = useReportStores()
  return <Combobox id={`${idPrefix}-store`} className="w-48" label="المخزن"
    value={filters.storeId ?? null} onChange={value => update({ storeId: value ?? undefined })}
    options={[{ value: '', label: 'كل المخازن' },
      ...(stores.data ?? []).map(store => ({ value: store.id, label: `${store.nameAr}${store.isPrimary ? ' · الرئيسي' : ''}` }))]}
    placeholder="كل المخازن" searchPlaceholder="ابحث عن مخزن" />
}
