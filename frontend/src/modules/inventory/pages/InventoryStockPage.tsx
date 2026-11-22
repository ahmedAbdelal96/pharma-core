import { useState } from 'react'
import { AlertTriangle, PackageOpen, PackageSearch } from 'lucide-react'
import { useNavigate, useParams } from 'react-router-dom'
import { ApiError } from '@/common/api/api-error'
import { Badge, BidiText, Card, CardContent, CardHeader, CardTitle, DataTable, FilterBar, PageHeader, Pagination, SearchField } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useInventoryStock, useInventoryStockDetail } from '../hooks/use-inventory'
import type { InventoryStockItem, ProductLifecycle } from '../types/inventory.types'

const lifecycleLabels: Record<ProductLifecycle, string> = { Draft: 'مسودة', Active: 'نشط', Retired: 'متوقف' }

export function InventoryStockPage() {
  const navigate = useNavigate()
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const query = useInventoryStock({ page, pageSize: 25, search })
  const reset = () => { setSearch(''); setPage(1) }
  const columns: ColumnDef<InventoryStockItem>[] = [
    { id: 'product', header: 'الصنف', cell: ({ row }) => <div><p className="font-bold text-slate-900">{row.nameAr}</p><p className="text-xs text-slate-500">{row.nameEn ? <BidiText>{row.nameEn}</BidiText> : 'بدون اسم إنجليزي'}</p></div>, sortable: true },
    { id: 'identifier', header: 'الكود / الباركود', cell: ({ row }) => row.primaryIdentifier ? <BidiText>{row.primaryIdentifier}</BidiText> : <span className="text-xs text-slate-400">بدون معرّف</span> },
    { id: 'stock', header: 'حالة الرصيد', cell: () => <Badge variant="warning" dot>الرصيد غير مُثبت</Badge> },
    { id: 'unit', header: 'الوحدة', cell: ({ row }) => <Badge variant={row.unitEvidenceStatus === 'Approved' ? 'info' : 'secondary'}>{row.unitEvidenceStatus === 'Approved' ? 'معتمدة للاستخدام المحدد' : 'غير محسومة'}</Badge> },
    { id: 'lifecycle', header: 'حالة الصنف', cell: ({ row }) => <Badge variant={row.lifecycle === 'Active' ? 'success' : 'secondary'}>{lifecycleLabels[row.lifecycle]}</Badge> },
    { id: 'actions', header: 'إجراءات', align: 'end', cell: ({ row }) => <button type="button" className="rounded-md border border-slate-200 px-2.5 py-1 text-xs font-semibold text-slate-700 hover:bg-emerald-50" onClick={(event) => { event.stopPropagation(); navigate(`/inventory/stock/${row.productId}`) }}>عرض التفاصيل</button> },
  ]
  const errorMessage = query.error instanceof ApiError && query.error.status === 403 ? 'لا تملك صلاحية عرض المخزون.' : 'تعذر تحميل حالة الرصيد. جرّب إعادة المحاولة.'

  return <div className="space-y-5">
    <PageHeader title="الرصيد والمخزون" subtitle="بحث آمن في هوية الأصناف مع توضيح حالة الرصيد ومصدر الدليل. لا يتم عرض صفر عند غياب رصيد افتتاحي معتمد." />
    <Card className="border border-slate-200 bg-white p-4 shadow-xs">
      <FilterBar searchInput={<SearchField value={search} onChange={(value) => { setSearch(value); setPage(1) }} placeholder="ابحث باسم الصنف أو المادة الفعالة أو الباركود... [F2]" />} activeFilterCount={search ? 1 : 0} onResetFilters={reset}>
        <div className="rounded-md border border-amber-200 bg-amber-50 px-3 py-2 text-xs text-amber-900"><AlertTriangle className="me-1 inline size-3.5" />لا يوجد مخزن أو رصيد افتتاحي معتمد للعرض حتى الآن.</div>
      </FilterBar>
    </Card>
    <DataTable columns={columns} data={query.data?.items ?? []} isLoading={query.isLoading} error={query.isError ? errorMessage : null} onRetry={() => void query.refetch()} isFiltered={Boolean(search)} onResetFilters={reset} emptyTitle="لا توجد أرصدة مسجلة" emptyDescription="لم يتم اعتماد رصيد افتتاحي أو حركة مخزون لهذا النطاق." filteredEmptyTitle="لا توجد نتائج مطابقة للبحث" filteredEmptyDescription="جرّب تعديل البحث أو مسح الفلتر." onRowClick={(row) => navigate(`/inventory/stock/${row.productId}`)} />
    <Pagination pageIndex={page - 1} pageSize={25} totalCount={query.data?.totalCount ?? 0} onPageChange={(next) => setPage(next + 1)} />
  </div>
}

export function InventoryStockDetailPage() {
  const { id } = useParams<{ id: string }>()
  const query = useInventoryStockDetail(id)
  if (query.isLoading) return <div className="py-16 text-center text-sm text-slate-500">جاري تحميل تفاصيل الرصيد...</div>
  if (query.isError || !query.data) return <div className="rounded-xl border border-rose-200 bg-rose-50 p-6 text-sm text-rose-800">تعذر تحميل تفاصيل الرصيد. ارجع للقائمة وحاول مرة تانية.</div>
  return <div className="space-y-5"><PageHeader title={`تفاصيل رصيد ${query.data.item.nameAr}`} subtitle="البيانات المعروضة توضّح ما تم إثباته وما يحتاج قرارًا قبل اعتماد الرصيد." /><div className="rounded-xl border border-amber-200 bg-amber-50 p-6 text-sm leading-7 text-amber-900"><PackageSearch className="me-2 inline size-5" />لم يتم اعتماد رصيد أو تاريخ حركة لهذا الصنف بعد. راجع هوية الصنف والوحدة ومصدر الرصيد قبل أي تشغيل.</div><div className="grid gap-4 md:grid-cols-3"><div className="rounded-xl border border-slate-200 bg-white p-4 shadow-xs"><p className="text-xs text-slate-500">حالة الرصيد</p><Badge variant="warning" dot>الرصيد غير مُثبت</Badge></div><div className="rounded-xl border border-slate-200 bg-white p-4 shadow-xs"><p className="text-xs text-slate-500">الوحدة</p><p className="mt-2 font-semibold">{query.data.item.unitEvidenceStatus === 'Approved' ? 'معتمدة للاستخدام المحدد' : 'غير محسومة'}</p></div><div className="rounded-xl border border-slate-200 bg-white p-4 shadow-xs"><p className="text-xs text-slate-500">مصدر الدليل</p><p className="mt-2 font-semibold">لا يوجد رصيد افتتاحي معتمد</p></div></div>{query.data.approvedPackaging ? <Card><CardHeader><CardTitle className="flex items-center gap-2"><PackageOpen className="size-4" />لقطة تعريف العبوة المعتمدة</CardTitle></CardHeader><CardContent className="space-y-3"><p className="text-sm text-slate-600">الإصدار المعتمد: <BidiText className="font-bold">v{query.data.approvedPackaging.versionNumber}</BidiText></p><div className="grid gap-3 sm:grid-cols-3">{query.data.approvedPackaging.levels.map((level) => <div key={level.id} className="rounded-lg border border-slate-200 p-3"><p className="text-xs text-slate-500">المستوى {level.levelOrder}</p><p className="font-bold">{level.unit.nameAr}</p><p className="text-xs text-slate-600">المعامل: <BidiText>{String(level.unitsPerReferenceUnit)}</BidiText></p></div>)}</div><p className="text-xs text-slate-500">هذه اللقطة مرجع للتحويل فقط، ولا تثبت وجود رصيد أو حركة مخزون.</p></CardContent></Card> : <Card><CardContent className="p-5 text-sm text-slate-600">لا يوجد تعريف عبوة معتمد لهذا الصنف حتى الآن.</CardContent></Card>}</div>
}
