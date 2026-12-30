import { formatFullDateTime } from '@/common/utils/date-formatter'
import { useMemo, useState } from 'react'
import { ClipboardCheck, ListChecks, Plus, Shuffle } from 'lucide-react'
import { useNavigate } from 'react-router-dom'
import {
  Badge,
  BidiText,
  Button,
  Card,
  Combobox,
  DataTable,
  Dialog,
  DialogCancelButton,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  FilterBar,
  FormField,
  Input,
  PageHeader,
  Pagination,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { useCountSessions, useCreateCountSession, useInventoryStores } from '../hooks/use-inventory'
import type { StockCountKind, StockCountSession, StockCountSessionStatus } from '../types/inventory.types'
import { parseInventoryError } from '../utils/inventory-error'

const statusOptions = [
  { value: '', label: 'كل الحالات' },
  { value: 'Draft', label: 'مسودة' },
  { value: 'InProgress', label: 'جاري الجرد' },
  { value: 'Review', label: 'قيد المراجعة' },
  { value: 'Approved', label: 'معتمد' },
  { value: 'Posted', label: 'مرحّل' },
]

export function InventoryCountsPage() {
  const navigate = useNavigate()
  const { data: currentUser } = useCurrentUser()
  const permissions = useMemo(() => new Set(currentUser?.permissions ?? []), [currentUser?.permissions])
  const canPerform = permissions.has('inventory.count.perform')

  const [storeLocationId, setStoreLocationId] = useState('')
  const [status, setStatus] = useState<StockCountSessionStatus | ''>('')
  const [page, setPage] = useState(1)

  // Create session dialog state
  const [isCreateOpen, setIsCreateOpen] = useState(false)
  const [createStoreId, setCreateStoreId] = useState('')
  const [createKind, setCreateKind] = useState<StockCountKind>('Random')
  const [createScope, setCreateScope] = useState('')
  const [createReason, setCreateReason] = useState('')
  const [createError, setCreateError] = useState<string | null>(null)

  const storesQuery = useInventoryStores({ page: 1, pageSize: 100 })
  const sessionsQuery = useCountSessions({
    page,
    pageSize: 25,
    storeLocationId: storeLocationId || undefined,
    status: status ? (status as StockCountSessionStatus) : undefined,
  })

  const createMutation = useCreateCountSession()

  const storeOptions = useMemo(() => {
    const list = (storesQuery.data?.items ?? []).map((store) => ({
      value: store.id,
      label: store.nameAr,
    }))
    return [{ value: '', label: 'كل المخازن' }, ...list]
  }, [storesQuery.data?.items])

  const activeStoreOptions = useMemo(() => {
    return (storesQuery.data?.items ?? [])
      .filter((store) => store.lifecycle === 'Active')
      .map((store) => ({
        value: store.id,
        label: `${store.nameAr} (${store.code})`,
      }))
  }, [storesQuery.data?.items])

  const resetFilters = () => {
    setStoreLocationId('')
    setStatus('')
    setPage(1)
  }

  const handleCreateSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setCreateError(null)

    if (!createStoreId) {
      setCreateError('اختار المخزن اللي هتجرده الأول.')
      return
    }

    try {
      const session = await createMutation.mutateAsync({
        storeLocationId: createStoreId,
        kind: createKind,
        scopeReference: createScope.trim() || null,
        reason: createReason.trim() || null,
      })

      setIsCreateOpen(false)
      navigate(`/inventory/counts/${session.id}`)
    } catch (err) {
      const parsed = parseInventoryError(err, 'تعذر إنشاء جلسة الجرد.')
      setCreateError(parsed.message)
    }
  }

  const columns: ColumnDef<StockCountSession>[] = [
    {
      id: 'store',
      header: 'المخزن',
      cell: ({ row }) => <span className="font-semibold text-slate-800">{row.storeNameAr ?? row.storeLocationId}</span>,
    },
    {
      id: 'status',
      header: 'حالة الجلسة',
      cell: ({ row }) => {
        const variant =
          row.status === 'Posted'
            ? 'success'
            : row.status === 'Approved'
            ? 'info'
            : row.status === 'InProgress'
            ? 'warning'
            : 'secondary'
        const label =
          row.status === 'Posted'
            ? 'مرحّل'
            : row.status === 'Approved'
            ? 'معتمد'
            : row.status === 'InProgress'
            ? 'جاري الجرد'
            : row.status === 'Review'
            ? 'قيد المراجعة'
            : 'مسودة'
        return <Badge variant={variant}>{label}</Badge>
      },
    },
    {
      id: 'kind',
      header: 'نوع الجرد',
      cell: ({ row }) => (
        <div className="space-y-1">
          <Badge variant={row.kind === 'Full' ? 'info' : 'secondary'}>
            {row.kind === 'Full' ? 'جرد كامل' : 'جرد عشوائي'}
          </Badge>
          {row.kind === 'Full' && row.progress && (
            <p className="text-[11px] text-slate-500">
              جردت <BidiText className="font-mono">{row.progress.countedProductCount}</BidiText> من{' '}
              <BidiText className="font-mono">{row.progress.totalProductCount}</BidiText> · لسه{' '}
              <BidiText className="font-mono">{row.progress.remainingProductCount}</BidiText>
            </p>
          )}
          {row.scopeReference && <p className="text-[11px] text-slate-500">{row.scopeReference}</p>}
        </div>
      ),
    },
    {
      id: 'lines',
      header: 'الأصناف اللي اتجردت',
      cell: ({ row }) => (
        <span className="font-mono text-xs font-semibold text-slate-800">
          <BidiText>{row.lineCount}</BidiText> صنف
        </span>
      ),
    },
    {
      id: 'date',
      header: 'تاريخ الإنشاء',
      cell: ({ row }) => (
        <span className="text-xs text-slate-500">
          <BidiText>{formatFullDateTime(row.createdAtUtc)}</BidiText>
        </span>
      ),
    },
    {
      id: 'actions',
      header: 'إجراءات',
      align: 'end',
      cell: ({ row }) => (
        <Button
          variant="outline"
          size="sm"
          className="h-7 text-xs text-emerald-700 hover:bg-emerald-50"
          onClick={() => navigate(`/inventory/counts/${row.id}`)}
        >
          {row.status === 'Posted' ? 'عرض النتائج' : 'متابعة الجرد'}
        </Button>
      ),
    },
  ]

  const activeFilterCount = (storeLocationId ? 1 : 0) + (status ? 1 : 0)
  const parsedError = sessionsQuery.error ? parseInventoryError(sessionsQuery.error) : null

  return (
    <div className="space-y-5">
      <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <PageHeader
          title="جرد الصيدلية"
          subtitle="جرد عشوائي لأصناف معينة أو جرد كامل للصيدلية، وكل صنف تحفظه بيعدل رصيده على طول والبيع شغال."
        />
        {canPerform && (
          <Button
            size="sm"
            onClick={() => {
              setIsCreateOpen(true)
              setCreateError(null)
              setCreateKind('Random')
              const active = (storesQuery.data?.items ?? []).filter((store) => store.lifecycle === 'Active')
              const preferred = active.find((store) => store.isPrimary) ?? active[0]
              if (preferred) setCreateStoreId(preferred.id)
            }}
          >
            <Plus className="me-1.5 size-4" />
            بدء جلسة جرد جديدة
          </Button>
        )}
      </div>

      <Card className="border border-slate-200 bg-white p-4 shadow-xs">
        <FilterBar activeFilterCount={activeFilterCount} onResetFilters={resetFilters}>
          <div className="flex flex-wrap items-center gap-3">
            <div className="w-56">
              <Combobox
                options={storeOptions}
                value={storeLocationId}
                onChange={(val) => {
                  setStoreLocationId(val)
                  setPage(1)
                }}
                placeholder="اختر المخزن..."
              />
            </div>
            <div className="w-44">
              <Combobox
                options={statusOptions}
                value={status}
                onChange={(val) => {
                  setStatus(val as StockCountSessionStatus | '')
                  setPage(1)
                }}
                placeholder="حالة الجلسة..."
              />
            </div>
          </div>
        </FilterBar>
      </Card>

      <DataTable
        columns={columns}
        data={sessionsQuery.data?.items ?? []}
        isLoading={sessionsQuery.isLoading}
        error={parsedError ? parsedError.message : null}
        onRetry={() => void sessionsQuery.refetch()}
        isFiltered={activeFilterCount > 0}
        onResetFilters={resetFilters}
        emptyTitle="لا توجد جلسات جرد"
        emptyDescription="ابدأ جلسة جرد عشوائي أو كامل من زر بدء جلسة جرد جديدة."
        onRowClick={(row) => navigate(`/inventory/counts/${row.id}`)}
      />

      <Pagination
        pageIndex={page - 1}
        pageSize={25}
        totalCount={sessionsQuery.data?.totalCount ?? 0}
        onPageChange={(next) => setPage(next + 1)}
      />

      {/* Create Count Session Dialog */}
      <Dialog open={isCreateOpen} onOpenChange={setIsCreateOpen}>
        <DialogContent className="max-w-md">
          <DialogHeader>
            <DialogTitle className="flex items-center gap-2">
              <ClipboardCheck className="size-5 text-emerald-600" />
              بدء جلسة جرد جديدة
            </DialogTitle>
            <DialogDescription>
              اختار نوع الجرد والمخزن، وبعدها امسح باركود العلبة أو ابحث باسم الصنف وعدّ اللي على الرف.
            </DialogDescription>
          </DialogHeader>

          <form onSubmit={handleCreateSubmit} className="space-y-4 py-2">
            {createError && (
              <div className="rounded-md border border-rose-200 bg-rose-50 p-3 text-xs text-rose-800">
                {createError}
              </div>
            )}


            <FormField label="نوع الجرد" required>
              <div className="grid grid-cols-2 gap-2" role="radiogroup" aria-label="نوع الجرد">
                <button
                  type="button"
                  role="radio"
                  aria-checked={createKind === 'Random'}
                  onClick={() => setCreateKind('Random')}
                  className={`rounded-xl border p-3 text-start transition-colors ${
                    createKind === 'Random'
                      ? 'border-emerald-500 bg-emerald-50 ring-1 ring-emerald-500'
                      : 'border-slate-200 bg-white hover:border-slate-300'
                  }`}
                >
                  <span className="flex items-center gap-1.5 text-sm font-bold text-slate-900">
                    <Shuffle className="size-4 text-emerald-600" />
                    جرد عشوائي
                  </span>
                  <span className="mt-1 block text-[11px] leading-relaxed text-slate-500">
                    أصناف معينة تختارها أو تمسحها، وكل صنف يتحفظ لوحده على طول.
                  </span>
                </button>
                <button
                  type="button"
                  role="radio"
                  aria-checked={createKind === 'Full'}
                  onClick={() => setCreateKind('Full')}
                  className={`rounded-xl border p-3 text-start transition-colors ${
                    createKind === 'Full'
                      ? 'border-emerald-500 bg-emerald-50 ring-1 ring-emerald-500'
                      : 'border-slate-200 bg-white hover:border-slate-300'
                  }`}
                >
                  <span className="flex items-center gap-1.5 text-sm font-bold text-slate-900">
                    <ListChecks className="size-4 text-emerald-600" />
                    جرد كامل
                  </span>
                  <span className="mt-1 block text-[11px] leading-relaxed text-slate-500">
                    كل أصناف الصيدلية، وهنوريك تقدمك والأصناف اللي لسه ما اتجردتش.
                  </span>
                </button>
              </div>
            </FormField>

            <FormField label="المخزن اللي هتجرده" required hint="لازم يكون مخزن شغال">
              <Combobox
                options={activeStoreOptions}
                value={createStoreId}
                onChange={setCreateStoreId}
                placeholder="اختر المخزن..."
              />
            </FormField>

            <FormField label="ملحوظة على الجرد (اختياري)" hint="مثال: رف أدوية الضغط، الثلاجة، جرد آخر الشهر...">
              <Input
                value={createScope}
                onChange={(e) => setCreateScope(e.target.value)}
                placeholder="مثال: رف A-1..."
              />
            </FormField>

            <FormField label="السبب أو المناسبة">
              <Input
                value={createReason}
                onChange={(e) => setCreateReason(e.target.value)}
                placeholder="مثال: جرد آخر الشهر / استلام شيفت..."
              />
            </FormField>

            <DialogFooter className="mt-4">
              <DialogCancelButton onClick={() => setIsCreateOpen(false)}>
                إلغاء
              </DialogCancelButton>
              <Button type="submit" disabled={createMutation.isPending}>
                {createMutation.isPending ? 'جاري البدء...' : 'بدء الجرد الآن'}
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>
    </div>
  )
}
