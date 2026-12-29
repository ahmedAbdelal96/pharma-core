import { formatFullDateTime } from '@/common/utils/date-formatter'
import { useMemo, useState } from 'react'
import { CheckCircle, Plus, Star, Warehouse } from 'lucide-react'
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
  SearchField,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { useActivateStore, useCreateStore, useInventoryStores, useSetPrimaryStore } from '../hooks/use-inventory'
import type { StoreLocation, StoreLocationLifecycle } from '../types/inventory.types'
import { parseInventoryError } from '../utils/inventory-error'

const lifecycleOptions = [
  { value: '', label: 'كل الحالات' },
  { value: 'Active', label: 'نشط' },
  { value: 'Draft', label: 'مسودة' },
  { value: 'Inactive', label: 'متوقف' },
]

export function InventoryStoresPage() {
  const { data: currentUser } = useCurrentUser()
  const permissions = useMemo(() => new Set(currentUser?.permissions ?? []), [currentUser?.permissions])
  const canManage = permissions.has('inventory.stores.manage')

  const [search, setSearch] = useState('')
  const [lifecycle, setLifecycle] = useState<StoreLocationLifecycle | ''>('')
  const [page, setPage] = useState(1)

  // Dialogs state
  const [isCreateOpen, setIsCreateOpen] = useState(false)
  const [createCode, setCreateCode] = useState('')
  const [createNameAr, setCreateNameAr] = useState('')
  const [createNameEn, setCreateNameEn] = useState('')
  const [createError, setCreateError] = useState<string | null>(null)

  const [activatingStore, setActivatingStore] = useState<StoreLocation | null>(null)
  const [activateReason, setActivateReason] = useState('')
  const [activateError, setActivateError] = useState<string | null>(null)

  const storesQuery = useInventoryStores({
    page,
    pageSize: 25,
    search: search || undefined,
    lifecycle: lifecycle ? (lifecycle as StoreLocationLifecycle) : undefined,
  })

  const createMutation = useCreateStore()
  const activateMutation = useActivateStore()
  const setPrimaryMutation = useSetPrimaryStore()

  const resetFilters = () => {
    setSearch('')
    setLifecycle('')
    setPage(1)
  }

  const handleCreateSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setCreateError(null)
    if (!createCode.trim() || !createNameAr.trim()) {
      setCreateError('كود واسم المخزن مطلوبان.')
      return
    }

    try {
      await createMutation.mutateAsync({
        code: createCode.trim(),
        nameAr: createNameAr.trim(),
        nameEn: createNameEn.trim() || null,
      })
      setIsCreateOpen(false)
      setCreateCode('')
      setCreateNameAr('')
      setCreateNameEn('')
    } catch (err) {
      const parsed = parseInventoryError(err, 'تعذر إنشاء المخزن.')
      setCreateError(parsed.message)
    }
  }

  const handleActivateSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!activatingStore) return
    setActivateError(null)
    if (!activateReason.trim()) {
      setActivateError('سبب تفعيل المخزن مطلوب.')
      return
    }

    try {
      await activateMutation.mutateAsync({
        storeId: activatingStore.id,
        request: {
          concurrencyToken: activatingStore.concurrencyToken,
          reason: activateReason.trim(),
        },
      })
      setActivatingStore(null)
      setActivateReason('')
    } catch (err) {
      const parsed = parseInventoryError(err, 'تعذر تفعيل المخزن.')
      setActivateError(parsed.message)
    }
  }

  const columns: ColumnDef<StoreLocation>[] = [
    {
      id: 'code',
      header: 'كود المخزن',
      cell: ({ row }) => <BidiText className="font-mono font-bold text-slate-900">{row.code}</BidiText>,
      sortable: true,
    },
    {
      id: 'name',
      header: 'اسم المخزن',
      cell: ({ row }) => (
        <div>
          <p className="font-semibold text-slate-900">{row.nameAr}</p>
          <p className="text-xs text-slate-500">
            {row.nameEn ? <BidiText>{row.nameEn}</BidiText> : <span className="text-slate-400">بدون اسم إنجليزي</span>}
          </p>
        </div>
      ),
    },
    {
      id: 'lifecycle',
      header: 'الحالة',
      cell: ({ row }) => {
        const variant = row.lifecycle === 'Active' ? 'success' : row.lifecycle === 'Draft' ? 'warning' : 'secondary'
        const label = row.lifecycle === 'Active' ? 'نشط' : row.lifecycle === 'Draft' ? 'مسودة' : 'متوقف'
        return <Badge variant={variant}>{label}</Badge>
      },
    },
    {
      id: 'primary',
      header: 'دور البيع',
      cell: ({ row }) =>
        row.isPrimary ? (
          <Badge variant="success">
            <Star className="me-1 size-3" />
            المخزن الأساسي
          </Badge>
        ) : (
          <span className="text-xs text-slate-400">مخزن داخلي</span>
        ),
    },
    {
      id: 'source',
      header: 'المصدر',
      cell: ({ row }) =>
        row.legacySourceSystem ? (
          <Badge variant="warning">
            سجل سابق ({row.legacySourceSystem}:{row.legacySourceTable})
          </Badge>
        ) : (
          <Badge variant="outline">نظام حديث</Badge>
        ),
    },
    {
      id: 'updatedAt',
      header: 'تاريخ التحديث',
      cell: ({ row }) => (
        <span className="text-xs text-slate-500">
          <BidiText>{formatFullDateTime(row.updatedAtUtc)}</BidiText>
        </span>
      ),
    },
    {
      id: 'actions',
      header: 'إجراءات',
      align: 'end',
      cell: ({ row }) => {
        if (row.lifecycle === 'Draft' && canManage) {
          return (
            <Button
              variant="outline"
              size="sm"
              className="h-7 text-xs text-emerald-700 hover:bg-emerald-50 hover:text-emerald-800"
              onClick={() => {
                setActivatingStore(row)
                setActivateReason('')
                setActivateError(null)
              }}
            >
              <CheckCircle className="me-1 size-3.5" />
              تفعيل المخزن
            </Button>
          )
        }
        if (row.lifecycle === 'Active' && !row.isPrimary && canManage) {
          return (
            <Button
              variant="outline"
              size="sm"
              className="h-7 text-xs text-emerald-700 hover:bg-emerald-50 hover:text-emerald-800"
              disabled={setPrimaryMutation.isPending}
              onClick={() => {
                if (!window.confirm(`تعيين ${row.nameAr} كمخزن البيع الأساسي للصيدلية؟`)) return
                setPrimaryMutation.mutate({
                  storeId: row.id,
                  request: { concurrencyToken: row.concurrencyToken, reason: 'تعيين المخزن الأساسي من دليل المخازن' },
                })
              }}
            >
              <Star className="me-1 size-3.5" />
              تعيين كأساسي
            </Button>
          )
        }
        return <span className="text-xs text-slate-400">—</span>
      },
    },
  ]

  const activeFilterCount = (search ? 1 : 0) + (lifecycle ? 1 : 0)
  const parsedError = storesQuery.error ? parseInventoryError(storesQuery.error) : null

  return (
    <div className="space-y-5">
      <PageHeader
        title="المخازن والمواقع"
        subtitle="إدارة مواقع التخزين في الصيدلية، وحالات تنشيط المخزن لربط الأرصدة التشغيلية بها."
        primaryAction={
          canManage
            ? {
                label: 'إضافة مخزن جديد',
                icon: <Plus className="size-4 shrink-0" />,
                onClick: () => {
                  setIsCreateOpen(true)
                  setCreateError(null)
                },
              }
            : undefined
        }
      />

      <Card className="border border-slate-200 bg-white p-4 shadow-xs">
        <FilterBar
          searchInput={
            <SearchField
              value={search}
              onChange={(value) => {
                setSearch(value)
                setPage(1)
              }}
              placeholder="ابحث بكود المخزن أو الاسم..."
            />
          }
          activeFilterCount={activeFilterCount}
          onResetFilters={resetFilters}
        >
          <div className="w-44">
            <Combobox
              options={lifecycleOptions}
              value={lifecycle}
              onChange={(val) => {
                setLifecycle(val as StoreLocationLifecycle | '')
                setPage(1)
              }}
              placeholder="حالة المخزن..."
            />
          </div>
        </FilterBar>
      </Card>

      <DataTable
        columns={columns}
        data={storesQuery.data?.items ?? []}
        isLoading={storesQuery.isLoading}
        error={parsedError ? parsedError.message : null}
        onRetry={() => void storesQuery.refetch()}
        isFiltered={activeFilterCount > 0}
        onResetFilters={resetFilters}
        emptyTitle="لا توجد مخازن مسجلة"
        emptyDescription="يمكنك إضافة مخزن تشغيلي جديد بصلاحية إدارة المخازن."
        filteredEmptyTitle="لا توجد نتائج مطابقة للبحث"
        filteredEmptyDescription="جرّب تعديل البحث أو مسح الفلتر."
      />

      <Pagination
        pageIndex={page - 1}
        pageSize={25}
        totalCount={storesQuery.data?.totalCount ?? 0}
        onPageChange={(next) => setPage(next + 1)}
      />

      {/* Create Store Dialog */}
      <Dialog open={isCreateOpen} onOpenChange={setIsCreateOpen}>
        <DialogContent className="max-w-md">
          <DialogHeader>
            <DialogTitle className="flex items-center gap-2">
              <Warehouse className="size-5 text-emerald-600" />
              إضافة مخزن جديد
            </DialogTitle>
            <DialogDescription>
              تسجيل مخزن جديد في الصيدلية لربط الأرصدة والمواقع به.
            </DialogDescription>
          </DialogHeader>

          <form onSubmit={handleCreateSubmit} className="space-y-4 py-2">
            {createError && (
              <div className="rounded-md border border-rose-200 bg-rose-50 p-3 text-xs text-rose-800">
                {createError}
              </div>
            )}

            <FormField label="كود المخزن" required hint="مثال: MAIN-INV أو SHELF-A">
              <Input
                value={createCode}
                onChange={(e) => setCreateCode(e.target.value)}
                placeholder="أدخل كود المخزن الفريد..."
                required
              />
            </FormField>

            <FormField label="اسم المخزن (بالعربية)" required>
              <Input
                value={createNameAr}
                onChange={(e) => setCreateNameAr(e.target.value)}
                placeholder="مثال: المخزن الرئيسي أو رف الثلاجة..."
                required
              />
            </FormField>

            <FormField label="الاسم بالإنجليزية (اختياري)">
              <Input
                value={createNameEn}
                onChange={(e) => setCreateNameEn(e.target.value)}
                placeholder="e.g. Main Inventory..."
              />
            </FormField>

            <DialogFooter className="mt-4">
              <DialogCancelButton onClick={() => setIsCreateOpen(false)}>
                إلغاء
              </DialogCancelButton>
              <Button type="submit" disabled={createMutation.isPending}>
                {createMutation.isPending ? 'جاري الحفظ...' : 'حفظ المخزن'}
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>

      {/* Activate Store Dialog */}
      <Dialog open={Boolean(activatingStore)} onOpenChange={(open) => !open && setActivatingStore(null)}>
        <DialogContent className="max-w-md">
          <DialogHeader>
            <DialogTitle className="flex items-center gap-2">
              <CheckCircle className="size-5 text-emerald-600" />
              تفعيل المخزن: {activatingStore?.nameAr}
            </DialogTitle>
            <DialogDescription>
              تفعيل المخزن ينقله للحالة «نشط» مما يسمح بإضافة أرصدة وحركات مخزون تشغيلية عليه.
            </DialogDescription>
          </DialogHeader>

          <form onSubmit={handleActivateSubmit} className="space-y-4 py-2">
            {activateError && (
              <div className="rounded-md border border-rose-200 bg-rose-50 p-3 text-xs text-rose-800">
                {activateError}
              </div>
            )}

            {activatingStore?.legacySourceSystem && (
              <div className="rounded-md border border-amber-200 bg-amber-50 p-3 text-xs text-amber-900">
                ⚠️ تنبيه: هذا المخزن تم استيراده كـ Legacy Evidence. تنص السياسة (INV-D09) على حجب تفعيل مخازن Legacy قبل اعتماد نطاق الفروع والتسوية.
              </div>
            )}

            <FormField label="سبب التفعيل" required hint="سجل سبب فتح وتشغيل هذا المخزن في سجل التدقيق">
              <Input
                value={activateReason}
                onChange={(e) => setActivateReason(e.target.value)}
                placeholder="مثال: اعتماد تشغيل المخزن الرئيسي بعد فحص الموقع..."
                required
              />
            </FormField>

            <DialogFooter className="mt-4">
              <DialogCancelButton onClick={() => setActivatingStore(null)}>
                إلغاء
              </DialogCancelButton>
              <Button type="submit" disabled={activateMutation.isPending}>
                {activateMutation.isPending ? 'جاري التفعيل...' : 'تأكيد التفعيل'}
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>
    </div>
  )
}
