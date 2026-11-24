import { useState } from 'react'
import {
  Button,
  Card,
  CardContent,
  DataTable,
  Dialog,
  DialogCancelButton,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  FormField,
  Input,
  PageHeader,
  Pagination,
  SearchField,
  BidiText,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useAudit } from '../hooks/use-identity'
import type { AuditEventResponse } from '../types/identity.types'
import {
  Clock,
  Filter,
  RotateCcw,
  Shield,
  User,
} from 'lucide-react'

export function AuditPage() {
  const [filters, setFilters] = useState({
    search: '',
    module: '',
    action: '',
    result: '',
    fromUtc: '',
    toUtc: '',
  })
  const [page, setPage] = useState(1)
  const [selected, setSelected] = useState<AuditEventResponse>()
  const [showAdvancedFilters, setShowAdvancedFilters] = useState(false)

  const query = useAudit({ ...filters, page, pageSize: 25 })

  const setFilter = (key: keyof typeof filters, value: string) => {
    setFilters((current) => ({ ...current, [key]: value }))
    setPage(1)
  }

  const activeFilterCount = Object.values(filters).filter(Boolean).length

  const handleResetFilters = () => {
    setFilters({
      search: '',
      module: '',
      action: '',
      result: '',
      fromUtc: '',
      toUtc: '',
    })
    setPage(1)
  }

  const columns: ColumnDef<AuditEventResponse>[] = [
    {
      id: 'time',
      header: 'التوقيت والتاريخ',
      cell: ({ row }) => {
        const date = new Date(row.occurredAtUtc)
        const dateStr = date.toLocaleDateString('ar-EG')
        const timeStr = date.toLocaleTimeString('ar-EG', {
          hour: '2-digit',
          minute: '2-digit',
          second: '2-digit',
        })
        return (
          <div className="flex items-center gap-1.5 text-xs whitespace-nowrap leading-none">
            <Clock className="size-3 text-slate-400 shrink-0" />
            <span className="font-semibold text-slate-800">{timeStr}</span>
            <span className="text-[11px] text-slate-400 font-mono ms-1">{dateStr}</span>
          </div>
        )
      },
    },
    {
      id: 'event',
      header: 'الحدث والإجراء',
      cell: ({ row }) => (
        <div className="flex items-center gap-2 leading-tight">
          <span className="font-bold text-slate-900 text-xs">{row.action}</span>
          <span className="rounded bg-slate-100 px-1.5 py-0.2 text-[10px] font-semibold text-slate-600">
            {row.module}
          </span>
          <span className="text-[10px] text-slate-400 font-mono hidden sm:inline" dir="ltr">
            {row.eventType}
          </span>
        </div>
      ),
    },
    {
      id: 'actor',
      header: 'المستخدم الفاعل',
      cell: ({ row }) => (
        <div className="flex items-center gap-1.5 text-xs whitespace-nowrap">
          <User className="size-3 text-slate-400 shrink-0" />
          <span className="font-medium text-slate-800">
            {row.actorDisplayName ?? 'النظام الآلي'}
          </span>
        </div>
      ),
    },
    {
      id: 'result',
      header: 'النتيجة',
      cell: ({ row }) => {
        const resultInfo = {
          SUCCESS: {
            label: 'تم بنجاح',
            style: 'bg-emerald-50 text-emerald-800 border-emerald-200',
            dot: 'bg-emerald-500',
          },
          DENIED: {
            label: 'مرفوض',
            style: 'bg-amber-50 text-amber-900 border-amber-200',
            dot: 'bg-amber-500',
          },
          FAILED: {
            label: 'فشل',
            style: 'bg-rose-50 text-rose-800 border-rose-200',
            dot: 'bg-rose-500',
          },
        }[row.result] ?? {
          label: row.result,
          style: 'bg-slate-100 text-slate-700 border-slate-200',
          dot: 'bg-slate-400',
        }

        return (
          <span
            className={`inline-flex items-center gap-1.5 rounded-full border px-2 py-0.5 text-[11px] font-semibold leading-none ${resultInfo.style}`}
          >
            <span className={`size-1.5 rounded-full ${resultInfo.dot}`} />
            {resultInfo.label}
          </span>
        )
      },
    },
    {
      id: 'target',
      header: 'المستهدف / المورد',
      cell: ({ row }) => (
        <span className="text-xs text-slate-600 font-medium truncate max-w-[200px] block">
          {row.targetDisplayName ?? row.resourceId ?? '—'}
        </span>
      ),
    },
  ]

  return (
    <div className="space-y-6">
      {/* 1. Header */}
      <PageHeader
        title="سجل التدقيق والرقابة"
        subtitle="سجل أحداث غير قابل للتعديل أو الحذف، يوثق كافة العمليات الحساسة وتغييرات الصلاحيات."
      />

      {/* 2. Control & Search Bar */}
      <div className="space-y-3">
        <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <div className="w-full sm:max-w-md">
            <SearchField
              value={filters.search}
              onChange={(value) => setFilter('search', value)}
              placeholder="ابحث برقم الإجراء، اسم المستخدم، أو الحدث..."
            />
          </div>

          <div className="flex items-center gap-2">
            {/* Quick Result Filter Pills */}
            <div className="inline-flex rounded-lg border border-slate-200 bg-white p-0.5 text-xs font-semibold shadow-2xs">
              <button
                type="button"
                onClick={() => setFilter('result', '')}
                className={`rounded-md px-2.5 py-1 transition-colors ${
                  filters.result === ''
                    ? 'bg-slate-900 text-white'
                    : 'text-slate-600 hover:text-slate-900'
                }`}
              >
                الكل
              </button>
              <button
                type="button"
                onClick={() => setFilter('result', 'SUCCESS')}
                className={`rounded-md px-2.5 py-1 transition-colors ${
                  filters.result === 'SUCCESS'
                    ? 'bg-emerald-600 text-white'
                    : 'text-slate-600 hover:text-slate-900'
                }`}
              >
                ناجح
              </button>
              <button
                type="button"
                onClick={() => setFilter('result', 'DENIED')}
                className={`rounded-md px-2.5 py-1 transition-colors ${
                  filters.result === 'DENIED'
                    ? 'bg-amber-600 text-white'
                    : 'text-slate-600 hover:text-slate-900'
                }`}
              >
                مرفوض
              </button>
              <button
                type="button"
                onClick={() => setFilter('result', 'FAILED')}
                className={`rounded-md px-2.5 py-1 transition-colors ${
                  filters.result === 'FAILED'
                    ? 'bg-rose-600 text-white'
                    : 'text-slate-600 hover:text-slate-900'
                }`}
              >
                فشل
              </button>
            </div>

            <Button
              type="button"
              variant={showAdvancedFilters ? 'secondary' : 'outline'}
              size="sm"
              onClick={() => setShowAdvancedFilters(!showAdvancedFilters)}
              className="gap-1.5 text-xs"
            >
              <Filter className="size-3.5" />
              <span>فلاتر متقدمة</span>
              {activeFilterCount > 0 && (
                <span className="rounded-full bg-emerald-600 px-1.5 text-[10px] text-white">
                  {activeFilterCount}
                </span>
              )}
            </Button>

            {activeFilterCount > 0 && (
              <Button
                type="button"
                variant="ghost"
                size="sm"
                onClick={handleResetFilters}
                className="gap-1 text-xs text-rose-600 hover:bg-rose-50"
              >
                <RotateCcw className="size-3.5" />
                <span>إعادة ضبط</span>
              </Button>
            )}
          </div>
        </div>

        {/* Collapsible Advanced Filters Drawer */}
        {showAdvancedFilters && (
          <Card className="border-slate-200 bg-slate-50/70 shadow-xs animate-in fade-in duration-150">
            <CardContent className="grid gap-3 p-4 sm:grid-cols-2 lg:grid-cols-4 text-xs">
              <FormField label="الوحدة البرمجية">
                <Input
                  value={filters.module}
                  onChange={(e) => setFilter('module', e.target.value)}
                  placeholder="مثال: Identity, Sales"
                  className="bg-white"
                />
              </FormField>
              <FormField label="اسم الإجراء">
                <Input
                  value={filters.action}
                  onChange={(e) => setFilter('action', e.target.value)}
                  placeholder="مثال: login, change_password"
                  className="bg-white"
                />
              </FormField>
              <FormField label="من تاريخ ووقت">
                <Input
                  type="datetime-local"
                  value={filters.fromUtc}
                  onChange={(e) =>
                    setFilter(
                      'fromUtc',
                      e.target.value ? new Date(e.target.value).toISOString() : ''
                    )
                  }
                  className="bg-white"
                />
              </FormField>
              <FormField label="إلى تاريخ ووقت">
                <Input
                  type="datetime-local"
                  value={filters.toUtc}
                  onChange={(e) =>
                    setFilter(
                      'toUtc',
                      e.target.value ? new Date(e.target.value).toISOString() : ''
                    )
                  }
                  className="bg-white"
                />
              </FormField>
            </CardContent>
          </Card>
        )}
      </div>

      {/* 3. DataTable */}
      <div className="space-y-4">
        <DataTable
          columns={columns}
          data={query.data?.items ?? []}
          isLoading={query.isLoading}
          error={query.isError ? query.error : null}
          onRetry={() => void query.refetch()}
          isFiltered={activeFilterCount > 0}
          emptyTitle="لا توجد أحداث تدقيق مطابقة"
          onRowClick={setSelected}
        />

        {/* 4. Pagination */}
        <Pagination
          pageIndex={page - 1}
          pageSize={25}
          totalCount={query.data?.totalCount ?? 0}
          onPageChange={(next) => setPage(next + 1)}
        />
      </div>

      {/* 5. Inspection Modal */}
      {selected && (
        <AuditDetails event={selected} onClose={() => setSelected(undefined)} />
      )}
    </div>
  )
}

function AuditDetails({
  event,
  onClose,
}: {
  readonly event: AuditEventResponse
  readonly onClose: () => void
}) {
  return (
    <Dialog open onOpenChange={(open) => !open && onClose()}>
      <DialogHeader onClose={onClose}>
        <div className="flex items-center gap-2">
          <Shield className="size-5 text-emerald-600" />
          <DialogTitle>تفاصيل حدث التدقيق الأمني</DialogTitle>
        </div>
        <DialogDescription>
          {event.action} · {new Date(event.occurredAtUtc).toLocaleString('ar-EG')}
        </DialogDescription>
      </DialogHeader>

      <DialogContent>
        <div className="space-y-4 text-xs">
          <div className="grid grid-cols-2 gap-3 rounded-xl border border-slate-200 bg-slate-50/50 p-3.5">
            <div>
              <span className="text-slate-400 block text-[11px]">المستخدم الفاعل</span>
              <span className="font-bold text-slate-900 mt-0.5 block">
                {event.actorDisplayName ?? 'النظام الآلي'}
              </span>
            </div>
            <div>
              <span className="text-slate-400 block text-[11px]">النتيجة</span>
              <span className="font-bold text-slate-900 mt-0.5 block">
                {event.result === 'SUCCESS'
                  ? 'تم بنجاح'
                  : event.result === 'DENIED'
                  ? 'مرفوض'
                  : 'فشل'}
              </span>
            </div>
            <div>
              <span className="text-slate-400 block text-[11px]">المستهدف</span>
              <span className="font-bold text-slate-900 mt-0.5 block">
                {event.targetDisplayName ?? event.resourceId ?? '—'}
              </span>
            </div>
            <div>
              <span className="text-slate-400 block text-[11px]">معرف التتبع (Correlation ID)</span>
              <span className="font-mono text-[11px] text-emerald-700 mt-0.5 block" dir="ltr">
                <BidiText>{event.correlationId ?? '—'}</BidiText>
              </span>
            </div>
          </div>

          {event.reason && (
            <div className="rounded-lg border border-amber-200 bg-amber-50 p-3 text-amber-900">
              <span className="font-bold block mb-0.5">سبب العملية / الرفض:</span>
              <p>{event.reason}</p>
            </div>
          )}

          {event.beforeJson && (
            <div>
              <span className="font-bold text-slate-700 block mb-1">البيانات السابقة (قبل التعديل):</span>
              <pre
                className="overflow-auto rounded-lg border border-slate-200 bg-slate-950 p-3 text-emerald-400 font-mono text-[11px]"
                dir="ltr"
              >
                {event.beforeJson}
              </pre>
            </div>
          )}

          {event.afterJson && (
            <div>
              <span className="font-bold text-slate-700 block mb-1">البيانات الجديدة (بعد التعديل):</span>
              <pre
                className="overflow-auto rounded-lg border border-slate-200 bg-slate-950 p-3 text-emerald-400 font-mono text-[11px]"
                dir="ltr"
              >
                {event.afterJson}
              </pre>
            </div>
          )}
        </div>
      </DialogContent>

      <DialogFooter>
        <DialogCancelButton onClick={onClose}>
          إغلاق
        </DialogCancelButton>
      </DialogFooter>
    </Dialog>
  )
}
