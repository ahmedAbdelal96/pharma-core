import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Link } from 'react-router-dom'
import { Plus, Search, Building2, Phone, MapPin, Eye, Edit2 } from 'lucide-react'
import { Button } from '@/common/components/ui/button'
import { Input } from '@/common/components/ui/input'
import { DataTable } from '@/common/components/data-table/data-table'
import { Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useSuppliers } from '../hooks/usePurchases'
import type { SupplierSummary, SupplierLifecycle } from '../types/purchases.types'
import { SupplierDialog } from '../components/SupplierDialog'
import { useCurrentUser } from '@/modules/identity'
import { cn } from '@/common/utils/cn'
import { Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle } from '@/common/components/ui/dialog'
import { suppliersApi } from '../services/purchases.api'

export function SuppliersPage() {
  const [page, setPage] = useState(1)
  const [pageSize] = useState(25)
  const [search, setSearch] = useState('')
  const [lifecycleFilter, setLifecycleFilter] = useState<SupplierLifecycle | ''>('')
  const [isDialogOpen, setIsDialogOpen] = useState(false)
  const [editingSupplier, setEditingSupplier] = useState<SupplierSummary | null>(null)
  const [selectedIds, setSelectedIds] = useState<string[]>([])
  const [lifecycleDialog, setLifecycleDialog] = useState(false)
  const [targetLifecycle, setTargetLifecycle] = useState<SupplierLifecycle>('Active')
  const [lifecycleReason, setLifecycleReason] = useState('')
  const queryClient = useQueryClient()
  const lifecycleMutation = useMutation({
    mutationFn: () => suppliersApi.bulkLifecycle({ supplierIds: selectedIds, lifecycle: targetLifecycle, reason: lifecycleReason.trim() }),
    onSuccess: async () => { await queryClient.invalidateQueries({ queryKey: ['suppliers'] }); setSelectedIds([]); setLifecycleDialog(false); setLifecycleReason('') },
  })

  const { data: user } = useCurrentUser()
  const canCreate = user?.permissions.includes('suppliers.create') ?? false
  const canEdit = user?.permissions.includes('suppliers.edit') ?? false

  const { data, isLoading } = useSuppliers({
    page,
    pageSize,
    search: search.trim() || undefined,
    lifecycle: (lifecycleFilter as SupplierLifecycle) || undefined,
  })

  const columns: ColumnDef<SupplierSummary>[] = [
    ...(canEdit ? [{ id: 'select', header: 'تحديد', cell: ({ row }: { row: SupplierSummary }) => <input aria-label={`تحديد ${row.nameAr}`} type="checkbox" checked={selectedIds.includes(row.id)} onChange={(event) => setSelectedIds((ids) => event.target.checked ? [...ids, row.id] : ids.filter((id) => id !== row.id))} /> }] : []),
    {
      id: 'code',
      header: 'كود المورد',
      cell: ({ row }) => (
        <span className="font-mono text-xs font-bold text-foreground bg-muted/60 px-2 py-0.5 rounded border border-border">
          {row.code}
        </span>
      ),
    },
    {
      id: 'name',
      header: 'اسم المورد / شركة التوزيع',
      cell: ({ row }) => (
        <div className="flex flex-col text-start">
          <Link
            to={`/suppliers/${row.id}`}
            className="text-xs font-bold text-foreground hover:text-primary transition-colors hover:underline"
          >
            {row.nameAr}
          </Link>
          {row.nameEn && <span className="text-[11px] text-muted-foreground font-mono" dir="ltr">{row.nameEn}</span>}
        </div>
      ),
    },
    {
      id: 'contact',
      header: 'بيانات التواصل والمقر',
      cell: ({ row }) => (
        <div className="flex flex-col gap-0.5 text-xs text-muted-foreground">
          {(row.mobile || row.telephone || row.phone) && (
            <span className="flex items-center gap-1.5" dir="ltr">
              <Phone className="size-3 text-primary" />
              <span>{[row.mobile, row.telephone].filter(Boolean).join(' · ') || row.phone}</span>
            </span>
          )}
          {row.address && (
            <span className="flex items-center gap-1 text-[11px] truncate max-w-xs">
              <MapPin className="size-3 text-muted-foreground shrink-0" />
              <span className="truncate">{row.address}</span>
            </span>
          )}
          {row.legacySourceId && <span className="text-[10px] text-muted-foreground">مصدر قديم #{row.legacySourceId}{row.legacyReviewReason ? ' · يحتاج مراجعة' : ''}</span>}
        </div>
      ),
    },
    {
      id: 'associations',
      header: 'الأصناف الموردة',
      cell: ({ row }) => (
        <span className="inline-flex items-center rounded-full bg-primary/10 text-primary border border-primary/20 px-2.5 py-0.5 text-xs font-extrabold font-mono">
          {row.associationCount} صنف
        </span>
      ),
    },
    {
      id: 'lifecycle',
      header: 'الحالة',
      cell: ({ row }) => {
        const styles = {
          Active: 'bg-emerald-50 text-emerald-700 border-emerald-200 dark:bg-emerald-950/30 dark:text-emerald-400',
          Inactive: 'bg-amber-50 text-amber-700 border-amber-200 dark:bg-amber-950/30 dark:text-amber-400',
          Blocked: 'bg-rose-50 text-rose-700 border-rose-200 dark:bg-rose-950/30 dark:text-rose-400',
        }[row.lifecycle]
        const labels = {
          Active: 'معتمد للتوريد',
          Inactive: 'غير نشط',
          Blocked: 'محظور',
        }[row.lifecycle]

        return (
          <span className={cn('rounded-full border px-2 py-0.5 text-[11px] font-bold', styles)}>
            {labels}
          </span>
        )
      },
    },
    {
      id: 'actions',
      header: 'إجراءات',
      cell: ({ row }) => (
        <div className="flex items-center gap-1.5">
          <Link to={`/suppliers/${row.id}`}>
            <Button variant="ghost" size="sm" className="size-8 p-0" title="عرض تفاصيل المورد">
              <Eye className="size-4" />
            </Button>
          </Link>
          {canEdit && (
            <Button
              variant="ghost"
              size="sm"
              className="size-8 p-0"
              title="تعديل المورد"
              onClick={() => {
                setEditingSupplier(row)
                setIsDialogOpen(true)
              }}
            >
              <Edit2 className="size-4 text-muted-foreground" />
            </Button>
          )}
        </div>
      ),
    },
  ]

  return (
    <div className="space-y-5" dir="rtl">
      {/* Header */}
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between border-b border-border pb-4">
        <div>
          <h1 className="text-xl font-black text-foreground flex items-center gap-2">
            <Building2 className="size-6 text-primary" />
            <span>شركات التوزيع والموردين</span>
          </h1>
          <p className="text-xs text-muted-foreground mt-1">
            إدارة بيانات شركات التوزيع، وأرقام التواصل، والأصناف المرتبطة بكل شركة
          </p>
        </div>

        {canCreate && (
          <Button
            type="button"
            onClick={() => {
              setEditingSupplier(null)
              setIsDialogOpen(true)
            }}
            className="flex items-center gap-1.5 font-bold"
          >
            <Plus className="size-4" />
            <span>إضافة شركة توزيع جديدة</span>
          </Button>
        )}
      </div>

      {/* Filter Bar */}
      <div className="flex flex-col sm:flex-row items-center gap-3 bg-white dark:bg-card p-3 rounded-xl border border-border shadow-xs">
        <div className="relative flex-1 w-full">
          <Search className="absolute start-3 top-1/2 -translate-y-1/2 size-4 text-muted-foreground" />
          <Input
            value={search}
            onChange={(e) => {
              setSearch(e.target.value)
              setPage(1)
            }}
            placeholder="بحث بكود المورد أو اسم الشركة..."
            className="ps-9"
          />
        </div>

        <select
          value={lifecycleFilter}
          onChange={(e) => {
            setLifecycleFilter(e.target.value as SupplierLifecycle | '')
            setPage(1)
          }}
          className="h-9 rounded-md border border-input bg-transparent px-3 py-1 text-xs font-semibold shadow-xs transition-colors focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring"
        >
          <option value="">جميع حالات الموردين</option>
          <option value="Active">معتمد للتوريد فقط</option>
          <option value="Inactive">غير نشط</option>
          <option value="Blocked">محظور</option>
        </select>
      </div>

      {canEdit && <div className="flex items-center gap-2 text-xs text-muted-foreground">
        <span>المحدد: {selectedIds.length}</span>
        <Button type="button" size="sm" variant="outline" disabled={!selectedIds.length} onClick={() => { setTargetLifecycle('Active'); setLifecycleDialog(true) }}>اعتماد المحدد للتوريد</Button>
        <Button type="button" size="sm" variant="outline" disabled={!selectedIds.length} onClick={() => { setTargetLifecycle('Inactive'); setLifecycleDialog(true) }}>إيقاف المحدد</Button>
      </div>}

      {/* Data Table */}
      <DataTable
        columns={columns}
        data={data?.items ?? []}
        isLoading={isLoading}
        emptyTitle="لم يتم العثور على أي شركات توزيع أو موردين مطابقين."
      />

      <Pagination
        pageIndex={page - 1}
        pageSize={pageSize}
        totalCount={data?.totalCount ?? 0}
        onPageChange={(next) => setPage(next + 1)}
      />

      {/* Add / Edit Supplier Modal */}
      <SupplierDialog
        open={isDialogOpen}
        onOpenChange={setIsDialogOpen}
        supplier={editingSupplier}
      />
      <Dialog open={lifecycleDialog} onOpenChange={setLifecycleDialog} size="md">
        <DialogHeader><DialogTitle>{targetLifecycle === 'Active' ? 'اعتماد الموردين المحددين للتوريد' : 'إيقاف الموردين المحددين'}</DialogTitle></DialogHeader>
        <DialogContent>
          <p className="text-sm text-muted-foreground">سيتم تعديل حالة {selectedIds.length} مورد محدد فقط. لن تتغير أرصدة الموردين أو أهلية الشراء.</p>
          <label className="space-y-1 text-sm font-medium">سبب التعديل<Input value={lifecycleReason} onChange={(event) => setLifecycleReason(event.target.value)} maxLength={500} /></label>
          {lifecycleMutation.isError && <p role="alert" className="text-sm text-destructive">تعذر حفظ تغيير الحالة. راجع البيانات والصلاحية ثم أعد المحاولة.</p>}
        </DialogContent>
        <DialogFooter showCancel><Button type="button" disabled={!lifecycleReason.trim() || lifecycleMutation.isPending} onClick={() => lifecycleMutation.mutate()}>اعتماد التغيير</Button></DialogFooter>
      </Dialog>
    </div>
  )
}
