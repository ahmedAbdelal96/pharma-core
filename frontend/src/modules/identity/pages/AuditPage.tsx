import { useState } from 'react'
import { Badge, Button, Card, CardContent, DataTable, Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, FilterBar, FormField, Input, PageHeader, Pagination, SearchField } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useAudit } from '../hooks/use-identity'
import type { AuditEventResponse } from '../types/identity.types'

export function AuditPage() {
  const [filters, setFilters] = useState({ search: '', module: '', action: '', result: '', fromUtc: '', toUtc: '' })
  const [page, setPage] = useState(1)
  const [selected, setSelected] = useState<AuditEventResponse>()
  const query = useAudit({ ...filters, page, pageSize: 25 })
  const setFilter = (key: keyof typeof filters, value: string) => { setFilters((current) => ({ ...current, [key]: value })); setPage(1) }
  const activeFilterCount = Object.values(filters).filter(Boolean).length
  const columns: ColumnDef<AuditEventResponse>[] = [
    { id: 'time', header: 'التوقيت', cell: ({ row }) => new Date(row.occurredAtUtc).toLocaleString('ar-EG') },
    { id: 'event', header: 'الحدث', cell: ({ row }) => <div><p className="font-semibold">{row.action}</p><p className="text-xs text-muted-foreground">{row.module} · {row.eventType}</p></div> },
    { id: 'actor', header: 'بواسطة', cell: ({ row }) => row.actorDisplayName ?? 'النظام' },
    { id: 'result', header: 'النتيجة', cell: ({ row }) => <Badge variant={row.result === 'SUCCESS' ? 'success' : row.result === 'DENIED' ? 'warning' : 'destructive'}>{resultLabel(row.result)}</Badge> },
    { id: 'target', header: 'المستهدف', cell: ({ row }) => row.targetDisplayName ?? row.resourceId ?? '—' },
  ]
  return <div className="space-y-5">
    <PageHeader title="سجل التدقيق" subtitle="سجل غير قابل للتعديل من خلال واجهة التطبيق، بدون كلمات مرور أو أسرار." />
    <FilterBar searchInput={<SearchField value={filters.search} onChange={(value) => setFilter('search', value)} placeholder="ابحث في سجل التدقيق" />} activeFilterCount={activeFilterCount} onResetFilters={() => { setFilters({ search: '', module: '', action: '', result: '', fromUtc: '', toUtc: '' }); setPage(1) }} />
    <Card><CardContent className="grid gap-3 p-4 md:grid-cols-2 lg:grid-cols-5"><Input value={filters.module} onChange={(event) => setFilter('module', event.target.value)} placeholder="الوحدة" aria-label="فلترة الوحدة" /><Input value={filters.action} onChange={(event) => setFilter('action', event.target.value)} placeholder="الإجراء" aria-label="فلترة الإجراء" /><Input value={filters.result} onChange={(event) => setFilter('result', event.target.value.toUpperCase())} placeholder="النتيجة" aria-label="فلترة النتيجة" /><FormField label="من تاريخ"><Input type="datetime-local" value={filters.fromUtc} onChange={(event) => setFilter('fromUtc', event.target.value ? new Date(event.target.value).toISOString() : '')} /></FormField><FormField label="إلى تاريخ"><Input type="datetime-local" value={filters.toUtc} onChange={(event) => setFilter('toUtc', event.target.value ? new Date(event.target.value).toISOString() : '')} /></FormField></CardContent></Card>
    <DataTable columns={columns} data={query.data?.items ?? []} isLoading={query.isLoading} error={query.isError ? query.error : null} onRetry={() => void query.refetch()} isFiltered={activeFilterCount > 0} emptyTitle="لا توجد أحداث تدقيق" onRowClick={setSelected} />
    <Pagination pageIndex={page - 1} pageSize={25} totalCount={query.data?.totalCount ?? 0} onPageChange={(next) => setPage(next + 1)} />
    {selected && <AuditDetails event={selected} onClose={() => setSelected(undefined)} />}
  </div>
}

function AuditDetails({ event, onClose }: { readonly event: AuditEventResponse; readonly onClose: () => void }) { return <Dialog open onOpenChange={(open) => !open && onClose()}><DialogHeader onClose={onClose}><DialogTitle>تفاصيل حدث التدقيق</DialogTitle><DialogDescription>{event.action} · {new Date(event.occurredAtUtc).toLocaleString('ar-EG')}</DialogDescription></DialogHeader><DialogContent><div className="space-y-3 text-sm"><p><strong>النتيجة:</strong> {resultLabel(event.result)}</p><p><strong>بواسطة:</strong> {event.actorDisplayName ?? 'النظام'}</p><p><strong>المستهدف:</strong> {event.targetDisplayName ?? event.resourceId ?? '—'}</p>{event.reason && <p><strong>السبب:</strong> {event.reason}</p>}{event.beforeJson && <pre className="overflow-auto rounded-lg bg-muted p-3 text-xs" dir="ltr">{event.beforeJson}</pre>}{event.afterJson && <pre className="overflow-auto rounded-lg bg-muted p-3 text-xs" dir="ltr">{event.afterJson}</pre>}{event.correlationId && <p className="font-mono text-xs" dir="ltr">{event.correlationId}</p>}</div></DialogContent><DialogFooter><Button onClick={onClose}>إغلاق</Button></DialogFooter></Dialog> }
function resultLabel(result: string) { return result === 'SUCCESS' ? 'نجح' : result === 'DENIED' ? 'مرفوض' : 'فشل' }
