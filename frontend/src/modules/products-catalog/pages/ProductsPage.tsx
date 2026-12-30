import { useMemo, useState } from 'react'
import { Link, useNavigate } from 'react-router-dom'
import { Plus, Search, Tag } from 'lucide-react'
import { ApiError } from '@/common/api/api-error'
import { Badge, BarcodeScanInput, BidiText, Button, Card, Combobox, DataTable, FilterBar, GlobalBarcodeScannerCapture, PageHeader, Pagination, SearchField } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { useProducts, useResolveProductIdentifier } from '../hooks/use-products'
import { IdentifierResolutionDialog, IdentifierResolutionMessage } from '../components/IdentifierResolutionDialog'
import { QuickProductDialog } from '../components/QuickProductDialog'
import { BulkPriceDialog, LabelQueueDialog } from '../components/ProductOperationsDialogs'
import type { ProductIdentifierResolution, ProductLifecycle, ProductListItem } from '../types/products.types'

const lifecycleLabels: Record<ProductLifecycle, string> = { Draft: 'مسودة', Active: 'نشط', Retired: 'متوقف' }
const lifecycleVariants: Record<ProductLifecycle, 'secondary' | 'success' | 'warning'> = { Draft: 'secondary', Active: 'success', Retired: 'warning' }

export function ProductsPage() {
  const navigate = useNavigate()
  const user = useCurrentUser()
  const permissions = useMemo(() => new Set(user.data?.permissions ?? []), [user.data?.permissions])
  const canCreate = permissions.has('products.create')
  const canManageUnits = permissions.has('products.packaging.view')
  const canEditPrices = permissions.has('products.prices.edit')
  const canManageLabels = permissions.has('products.barcode.manage')
  const canReviewDuplicates = permissions.has('duplicates.review')
  const [search, setSearch] = useState('')
  const [lifecycle, setLifecycle] = useState<ProductLifecycle | undefined>()
  const [page, setPage] = useState(1)
  const [resolution, setResolution] = useState<ProductIdentifierResolution>()
  const [quickAddOpen, setQuickAddOpen] = useState(false)
  const [bulkPricesOpen, setBulkPricesOpen] = useState(false)
  const [labelQueueOpen, setLabelQueueOpen] = useState(false)
  const resolve = useResolveProductIdentifier()
  const query = useProducts({ page, pageSize: 25, search, lifecycle }, search ? 'user' : 'background')

  const scan = (value: string) => {
    resolve.mutate({ value }, { onSuccess: (result) => { if (result.outcome === 'SINGLE_MATCH') navigate(`/products/${result.matches[0].productId}`); else setResolution(result) } })
  }

  const reset = () => { setSearch(''); setLifecycle(undefined); setPage(1) }
  const columns: ColumnDef<ProductListItem>[] = [
    { id: 'name', header: 'الصنف', cell: ({ row }) => <div><p className="font-bold text-slate-900">{row.nameAr}</p><p className="text-xs text-slate-500">{row.nameEn ? <BidiText>{row.nameEn}</BidiText> : 'بدون اسم إنجليزي'}</p></div>, sortable: true },
    { id: 'identifier', header: 'الكود / الباركود', cell: ({ row }) => row.primaryIdentifier ? <BidiText>{row.primaryIdentifier}</BidiText> : <span className="text-xs text-slate-400">بدون معرّف</span> },
    { id: 'scientific', header: 'المادة الفعالة المرشحة', cell: ({ row }) => row.scientificNameCandidate ? <BidiText>{row.scientificNameCandidate}</BidiText> : <span className="text-xs text-slate-400">غير مسجلة</span> },
    { id: 'lifecycle', header: 'حالة الصنف', cell: ({ row }) => <Badge variant={lifecycleVariants[row.lifecycle]} dot>{lifecycleLabels[row.lifecycle]}</Badge> },
    { id: 'evidence', header: 'الصلاحية', cell: ({ row }) => row.isExpiryTracked ? <Badge variant="info">بيتلاحق بالصلاحية</Badge> : <span className="text-xs text-slate-400">بدون صلاحية</span> },
    { id: 'actions', header: 'إجراءات', align: 'end', cell: ({ row }) => <Button asChild size="sm" variant="outline" onClick={(event) => event.stopPropagation()}><Link to={`/products/${row.id}`}>عرض الصنف</Link></Button> },
  ]

  return <div className="space-y-5">
    <GlobalBarcodeScannerCapture onScan={scan} />
    <PageHeader title="الأصناف" subtitle="ابحث في هوية الأصناف ومعرّفاتها من غير تخمين في الباركود أو تحويلات العبوة." primaryAction={canCreate ? { label: 'إضافة صنف جديد', icon: <Plus className="size-4" />, onClick: () => navigate('/products/new') } : undefined} secondaryActions={<span className="flex flex-wrap gap-2">{canCreate && <Button type="button" variant="outline" onClick={() => setQuickAddOpen(true)}>إضافة صنف سريعة</Button>}{canManageUnits && <Button type="button" variant="outline" onClick={() => navigate('/products/units')}>إدارة وحدات الأصناف</Button>}{canEditPrices && <Button type="button" variant="outline" onClick={() => setBulkPricesOpen(true)}>تحديث أسعار الجمهور</Button>}{canManageLabels && <Button type="button" variant="outline" onClick={() => setLabelQueueOpen(true)}>ليبل الأسعار</Button>}{canReviewDuplicates && <Button type="button" variant="outline" onClick={() => navigate('/duplicates?entityType=Product')}>تنضيف المكررات</Button>}</span>} />
    <Card className="border border-slate-200 bg-white p-4 shadow-xs">
      <div className="grid gap-4 lg:grid-cols-[minmax(0,1fr)_minmax(280px,380px)]">
        <FilterBar searchInput={<SearchField value={search} onChange={(value) => { setSearch(value); setPage(1) }} placeholder="ابحث باسم الصنف، المادة الفعالة، أو الباركود... [F2]" />} activeFilterCount={(search ? 1 : 0) + (lifecycle ? 1 : 0)} onResetFilters={reset}>
          <div aria-label="حالة الصنف"><Combobox value={lifecycle ?? null} onChange={(value) => { setLifecycle((value || undefined) as ProductLifecycle | undefined); setPage(1) }} options={[{ value: 'Active', label: 'نشط' }, { value: 'Draft', label: 'مسودة' }, { value: 'Retired', label: 'متوقف' }]} placeholder="كل الحالات" /></div>
        </FilterBar>
        <div className="space-y-2 rounded-xl border border-emerald-200 bg-emerald-50/50 p-3">
          <div className="flex items-center gap-2 text-sm font-bold text-emerald-900"><Tag className="size-4" />بحث سريع بالباركود</div>
          <BarcodeScanInput id="product-barcode-resolve" onScan={scan} placeholder="امسح الباركود أو اكتب المعرّف..." />
          <p className="text-[11px] text-emerald-800">لو المعرّف مرتبط بأكثر من صنف، هتظهر لك الاختيارات بدل اختيار نتيجة عشوائية.</p>
        </div>
      </div>
      <div className="mt-3"><IdentifierResolutionMessage resolution={resolution} /></div>
    </Card>
    <DataTable columns={columns} data={query.data?.items ?? []} isLoading={query.isLoading} error={query.isError ? (query.error instanceof ApiError ? 'تعذر تحميل بيانات الأصناف. جرّب إعادة المحاولة.' : query.error) : null} onRetry={() => void query.refetch()} isFiltered={Boolean(search || lifecycle)} onResetFilters={reset} emptyTitle="لا توجد أصناف مسجلة" emptyDescription="ابدأ بإضافة صنف جديد أو راجع بيانات الاستيراد المرحلي." filteredEmptyTitle="لا توجد نتائج مطابقة للبحث" filteredEmptyDescription="جرّب تعديل البحث أو مسح الفلاتر." onRowClick={(row) => navigate(`/products/${row.id}`)} />
    <Pagination pageIndex={page - 1} pageSize={25} totalCount={query.data?.totalCount ?? 0} onPageChange={(next) => setPage(next + 1)} />
    <BulkPriceDialog open={bulkPricesOpen} onOpenChange={setBulkPricesOpen} /><LabelQueueDialog open={labelQueueOpen} onOpenChange={setLabelQueueOpen} /><QuickProductDialog open={quickAddOpen} onOpenChange={setQuickAddOpen} onCreated={({ product }) => navigate(`/products/${product.id}`)} />
    <IdentifierResolutionDialog resolution={resolution} onClose={() => setResolution(undefined)} onOpenProduct={(id) => { setResolution(undefined); navigate(`/products/${id}`) }} />
    {resolve.isPending && <div className="fixed bottom-5 start-5 rounded-lg bg-slate-900 px-3 py-2 text-xs text-white shadow-lg"><Search className="me-1 inline size-3.5" />جاري البحث عن المعرّف...</div>}
  </div>
}
