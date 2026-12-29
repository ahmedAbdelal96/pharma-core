import { useState } from 'react'
import { Pencil, Plus, Trash2 } from 'lucide-react'
import { ApiError } from '@/common/api/api-error'
import { Badge, BidiText, Button, Card, Combobox, DataTable, Dialog, DialogCancelButton, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, FormField, Input, PageHeader, Pagination, SearchField } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { useCreateUnit, useDeactivateUnit, useUnitDefinitions, useUpdateUnit } from '../hooks/use-packaging'
import type { UnitDefinition } from '../types/packaging.types'

export function UnitsPage() {
  const user = useCurrentUser()
  const canEdit = user.data?.permissions.includes('products.packaging.edit') ?? false
  const [search, setSearch] = useState('')
  const [lifecycle, setLifecycle] = useState<'Active' | 'Inactive' | undefined>('Active')
  const [page, setPage] = useState(1)
  const [dialogOpen, setDialogOpen] = useState(false)
  const [deleteTarget, setDeleteTarget] = useState<UnitDefinition>()
  const [editing, setEditing] = useState<UnitDefinition>()
  const [nameAr, setNameAr] = useState('')
  const [nameEn, setNameEn] = useState('')
  const [reactivate, setReactivate] = useState(false)
  const [formError, setFormError] = useState('')
  const query = useUnitDefinitions({ page, pageSize: 25, search, lifecycle })
  const create = useCreateUnit()
  const update = useUpdateUnit()
  const deactivate = useDeactivateUnit()
  const busy = create.isPending || update.isPending

  const openCreate = () => {
    setEditing(undefined)
    setNameAr('')
    setNameEn('')
    setReactivate(false)
    setFormError('')
    setDialogOpen(true)
  }
  const openEdit = (unit: UnitDefinition) => {
    setEditing(unit)
    setNameAr(unit.nameAr)
    setNameEn(unit.nameEn ?? '')
    setReactivate(false)
    setFormError('')
    setDialogOpen(true)
  }
  const save = async () => {
    if (!nameAr.trim()) { setFormError('اكتب اسم الوحدة بالعربي.'); return }
    setFormError('')
    try {
      if (editing) {
        if (editing.concurrencyToken === undefined) { setFormError('حدّث الصفحة قبل تعديل الوحدة.'); return }
        await update.mutateAsync({ id: editing.id, request: { nameAr: nameAr.trim(), nameEn: nameEn.trim() || null, reactivate, concurrencyToken: editing.concurrencyToken } })
      } else {
        await create.mutateAsync({ nameAr: nameAr.trim(), nameEn: nameEn.trim() || null })
      }
      setDialogOpen(false)
    } catch (error) {
      setFormError(error instanceof ApiError ? error.message : 'ماحفظتش الوحدة. راجع البيانات وحاول تاني.')
    }
  }
  const remove = async () => {
    if (!deleteTarget || deleteTarget.concurrencyToken === undefined) return
    try {
      await deactivate.mutateAsync({ id: deleteTarget.id, concurrencyToken: deleteTarget.concurrencyToken })
      setDeleteTarget(undefined)
    } catch (error) {
      setFormError(error instanceof ApiError ? error.message : 'ماقدرتش أشيل الوحدة من الاختيارات.')
    }
  }

  const columns: ColumnDef<UnitDefinition>[] = [
    { id: 'nameAr', header: 'اسم الوحدة', cell: ({ row }) => <div><p className="font-bold text-slate-900">{row.nameAr}</p><p className="text-xs text-slate-500">{row.nameEn || 'مفيش اسم إنجليزي'}</p></div> },
    { id: 'code', header: 'الكود', cell: ({ row }) => row.code || <span className="text-slate-400">—</span> },
    { id: 'source', header: 'المصدر', cell: ({ row }) => <div><Badge variant={row.provenance.startsWith('LEGACY') ? 'info' : 'secondary'}>{row.provenance.startsWith('LEGACY') ? 'مستوردة' : 'مضافة هنا'}</Badge>{row.legacySourceId && <p className="mt-1 text-xs text-slate-500">رقم المصدر: <BidiText>{row.legacySourceId}</BidiText></p>}</div> },
    { id: 'state', header: 'الحالة', cell: ({ row }) => <Badge variant={row.lifecycle === 'Active' ? 'success' : 'secondary'}>{row.lifecycle === 'Active' ? 'متاحة للاختيار' : 'مخفية'}</Badge> },
    { id: 'actions', header: 'إجراءات', align: 'end', cell: ({ row }) => canEdit ? <div className="flex justify-end gap-2"><Button type="button" size="sm" variant="outline" className="gap-1" onClick={(event) => { event.stopPropagation(); openEdit(row) }}><Pencil className="size-3.5" />تعديل الاسم</Button>{row.lifecycle === 'Active' && <Button type="button" size="sm" variant="outline" className="gap-1 text-rose-700" onClick={(event) => { event.stopPropagation(); setFormError(''); setDeleteTarget(row) }}><Trash2 className="size-3.5" />حذف</Button>}</div> : <span className="text-xs text-slate-400">—</span> },
  ]

  return <div className="space-y-5">
    <PageHeader title="وحدات الأصناف" subtitle="راجع وحدات العلب والشرائط والأقراص. كل وحدة بتفضل مرتبطة بسجلها حتى لو اتشالت من الاختيارات." primaryAction={canEdit ? { label: 'إضافة وحدة', icon: <Plus className="size-4" />, onClick: openCreate } : undefined} />
    <Card className="border border-slate-200 bg-white p-4 shadow-xs">
      <div className="flex flex-wrap items-end gap-3">
        <SearchField value={search} onChange={(value) => { setSearch(value); setPage(1) }} placeholder="ابحث باسم الوحدة أو كودها..." />
        <div className="grid min-w-48 gap-1 text-xs font-semibold"><span>عرض الوحدات</span><Combobox value={lifecycle ?? 'All'} onChange={(value) => { setLifecycle(value === 'All' ? undefined : value as 'Active' | 'Inactive'); setPage(1) }} options={[{ value: 'Active', label: 'المتاحة للاختيار' }, { value: 'Inactive', label: 'المخفية' }, { value: 'All', label: 'الكل' }]} /></div>
        <span className="pb-2 text-xs text-slate-500">{query.data?.totalCount ?? 0} وحدة</span>
      </div>
    </Card>
    <DataTable columns={columns} data={query.data?.items ?? []} isLoading={query.isLoading} error={query.isError ? 'تعذر تحميل الوحدات. جرّب إعادة المحاولة.' : null} onRetry={() => void query.refetch()} isFiltered={Boolean(search || lifecycle !== undefined)} onResetFilters={() => { setSearch(''); setLifecycle(undefined); setPage(1) }} emptyTitle="مفيش وحدات ظاهرة" emptyDescription="امسح البحث أو اعرض الوحدات المخفية." filteredEmptyTitle="ملقيناش الوحدة دي" filteredEmptyDescription="جرّب اسم تاني أو اعرض كل الحالات." />
    <Pagination pageIndex={page - 1} pageSize={25} totalCount={query.data?.totalCount ?? 0} onPageChange={(next) => setPage(next + 1)} />

    <Dialog open={dialogOpen} onOpenChange={setDialogOpen} size="md"><DialogHeader onClose={() => setDialogOpen(false)}><DialogTitle>{editing ? 'تعديل اسم الوحدة' : 'إضافة وحدة جديدة'}</DialogTitle><DialogDescription>تغيير الاسم هيظهر في كل الشاشات اللي بتستخدم نفس الوحدة.</DialogDescription></DialogHeader><DialogContent><FormField label="اسم الوحدة بالعربي" required><Input value={nameAr} onChange={(event) => setNameAr(event.target.value)} placeholder="مثال: قرص" autoFocus /></FormField><FormField label="الاسم بالإنجليزي"><Input value={nameEn} onChange={(event) => setNameEn(event.target.value)} dir="ltr" placeholder="Tablet" /></FormField>{editing?.lifecycle === 'Inactive' && <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={reactivate} onChange={(event) => setReactivate(event.target.checked)} />إرجاعها للاختيار في الأصناف</label>}{formError && <p role="alert" className="text-sm text-rose-700">{formError}</p>}</DialogContent><DialogFooter><DialogCancelButton onClick={() => setDialogOpen(false)}>إلغاء</DialogCancelButton><Button disabled={!nameAr.trim() || busy} onClick={() => void save()}>{busy ? 'جاري الحفظ...' : editing ? 'حفظ الاسم' : 'إضافة الوحدة'}</Button></DialogFooter></Dialog>

    <Dialog open={Boolean(deleteTarget)} onOpenChange={(open) => { if (!open) setDeleteTarget(undefined) }} size="md"><DialogHeader onClose={() => setDeleteTarget(undefined)}><DialogTitle>حذف الوحدة من الاختيارات</DialogTitle><DialogDescription>الوحدة مش هتظهر في الاختيارات الجديدة. تعريفات الأصناف والحركات القديمة هتفضل محفوظة. لو عليها عبوة معتمدة أو سعر أو رصيد، النظام هيوضحلك قبل ما يعمل أي تغيير.</DialogDescription></DialogHeader><DialogContent>{deleteTarget && <p className="rounded-lg bg-slate-50 p-3 text-sm font-bold">{deleteTarget.nameAr}</p>}{formError && <p role="alert" className="text-sm text-rose-700">{formError}</p>}</DialogContent><DialogFooter><DialogCancelButton onClick={() => setDeleteTarget(undefined)}>رجوع</DialogCancelButton><Button variant="destructive" disabled={deactivate.isPending} onClick={() => void remove()}>{deactivate.isPending ? 'جاري الحذف...' : 'حذف الوحدة'}</Button></DialogFooter></Dialog>
  </div>
}
