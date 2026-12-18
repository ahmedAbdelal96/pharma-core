import { useEffect, useMemo, useState, type ReactNode } from 'react'
import { ChevronDown, ChevronLeft } from 'lucide-react'
import { Button, Card, CardContent, DataTable, Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'

export interface ReportGroupRow { key: string; label: string }

export function GroupedReportTable<TGroup extends ReportGroupRow, TDetail>({
  title,
  groups,
  columns,
  groupPage,
  groupPageSize,
  totalGroups,
  onGroupPageChange,
  onGroupPageSizeChange,
  scopeKey,
  isLoading,
  error,
  onRetry,
  detailColumns,
  loadDetails,
  renderGroupMobile,
  renderDetails,
  emptyTitle,
  emptyDescription,
}: {
  title: string
  groups: readonly TGroup[]
  columns: readonly ColumnDef<TGroup>[]
  groupPage: number
  groupPageSize: number
  totalGroups: number
  onGroupPageChange: (page: number) => void
  onGroupPageSizeChange: (size: number) => void
  scopeKey: string
  isLoading: boolean
  error?: Error | null
  onRetry: () => void
  detailColumns: readonly ColumnDef<TDetail>[]
  loadDetails: (group: TGroup, page: number, pageSize: number, signal: AbortSignal) => Promise<{ items: TDetail[]; totalCount: number }>
  renderGroupMobile?: (group: TGroup, expanded: boolean, onToggle: () => void) => ReactNode
  renderDetails?: (group: TGroup, items: readonly TDetail[]) => ReactNode
  emptyTitle: string
  emptyDescription: string
}) {
  const [expanded, setExpanded] = useState<Set<string>>(new Set())
  useEffect(() => setExpanded(new Set()), [scopeKey])
  const expandedIds = useMemo(() => new Set<string | number>(expanded), [expanded])
  const groupColumns = useMemo<ColumnDef<TGroup>[]>(() => [{
    id: 'expand',
    header: '',
    align: 'center',
    width: '42px',
    cell: ({ row }) => {
      const isOpen = expanded.has(row.key)
      return <Button type="button" variant="ghost" size="sm" className="size-7 p-0" aria-label={`${isOpen ? 'إخفاء تفاصيل' : 'عرض تفاصيل'} ${row.label}`} aria-expanded={isOpen} onClick={() => setExpanded(current => { const next = new Set(current); if (isOpen) next.delete(row.key); else next.add(row.key); return next })}>{isOpen ? <ChevronDown className="size-4"/> : <ChevronLeft className="size-4"/>}</Button>
    },
  }, ...columns], [columns, expanded])

  return <Card className="min-w-0">
    <CardContent className="space-y-3 p-0">
      <div className="flex flex-wrap items-center justify-between gap-2 px-4 pt-4">
        <div><h2 className="text-sm font-bold">{title}</h2><p className="mt-1 text-xs text-muted-foreground">كل صف مجموعة بإجماليه؛ التفاصيل تُحمّل عند الفتح.</p></div>
        {isLoading && <span role="status" className="text-xs text-muted-foreground">تحديث المجموعات…</span>}
      </div>
      {renderGroupMobile && <div className="space-y-2 px-3 sm:hidden" aria-label={title}>{isLoading && groups.length === 0 ? <p role="status" className="py-5 text-center text-sm text-muted-foreground">جاري تحميل المجموعات…</p> : groups.length === 0 ? <p className="py-5 text-center text-sm text-muted-foreground">{emptyTitle}. {emptyDescription}</p> : groups.map(group => {
        const isOpen = expanded.has(group.key)
        const toggle = () => setExpanded(current => { const next = new Set(current); if (isOpen) next.delete(group.key); else next.add(group.key); return next })
        return <div key={group.key} className="space-y-2">{renderGroupMobile(group, isOpen, toggle)}{isOpen && <ReportGroupDetail group={group} scopeKey={scopeKey} columns={detailColumns} loadDetails={loadDetails} renderDetails={renderDetails}/>}</div>
      })}</div>}
      <div className={renderGroupMobile ? 'hidden sm:block' : undefined}>
        <DataTable columns={groupColumns} data={groups} isLoading={isLoading} error={error ?? null} onRetry={onRetry} getRowId={row => row.key} expandedRowIds={expandedIds} renderExpandedRow={group => <ReportGroupDetail key={`${scopeKey}:${group.key}`} group={group} scopeKey={scopeKey} columns={detailColumns} loadDetails={loadDetails} renderDetails={renderDetails}/> } emptyTitle={emptyTitle} emptyDescription={emptyDescription}/>
      </div>
      <Pagination pageIndex={groupPage - 1} pageSize={groupPageSize} totalCount={totalGroups} onPageChange={page => onGroupPageChange(page + 1)} onPageSizeChange={onGroupPageSizeChange}/>
    </CardContent>
  </Card>
}

function ReportGroupDetail<TGroup extends ReportGroupRow, TDetail>({ group, scopeKey, columns, loadDetails, renderDetails }: {
  group: TGroup
  scopeKey: string
  columns: readonly ColumnDef<TDetail>[]
  loadDetails: (group: TGroup, page: number, pageSize: number, signal: AbortSignal) => Promise<{ items: TDetail[]; totalCount: number }>
  renderDetails?: (group: TGroup, items: readonly TDetail[]) => ReactNode
}) {
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(10)
  const [result, setResult] = useState<{ items: TDetail[]; totalCount: number }>()
  const [error, setError] = useState(false)
  const [loading, setLoading] = useState(true)
  const [attempt, setAttempt] = useState(0)
  useEffect(() => {
    const controller = new AbortController()
    let active = true
    setLoading(true); setError(false)
    loadDetails(group, page, pageSize, controller.signal)
      .then(value => { if (active && !controller.signal.aborted) setResult(value) })
      .catch(() => { if (active && !controller.signal.aborted) setError(true) })
      .finally(() => { if (active && !controller.signal.aborted) setLoading(false) })
    return () => { active = false; controller.abort() }
  }, [attempt, group, loadDetails, page, pageSize, scopeKey])
  return <section aria-label={`تفاصيل ${group.label}`} className="rounded-md border border-border bg-card p-2 sm:p-3">
    {error ? <div role="alert" className="flex items-center justify-between gap-2 text-xs"><span>تعذر تحميل تفاصيل المجموعة.</span><Button size="sm" variant="outline" onClick={() => setAttempt(value => value + 1)}>إعادة المحاولة</Button></div> : <>
      {renderDetails ? renderDetails(group, result?.items ?? []) : <DataTable columns={columns} data={result?.items ?? []} isLoading={loading} getRowId={(_row, index) => `${group.key}:${index}`}/>}
      <Pagination pageIndex={page - 1} pageSize={pageSize} totalCount={result?.totalCount ?? 0} onPageChange={next => setPage(next + 1)} onPageSizeChange={size => { setPageSize(size); setPage(1) }}/>
    </>}
  </section>
}
