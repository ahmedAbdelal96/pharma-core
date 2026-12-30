import { useMemo, useState } from 'react'
import { ArrowLeftRight, ClipboardCheck, Plus, SlidersHorizontal, Truck } from 'lucide-react'
import { useNavigate } from 'react-router-dom'
import {
  Badge,
  BidiText,
  Button,
  Card,
  Combobox,
  DataTable,
  ExpiryBadge,
  FilterBar,
  GlobalBarcodeScannerCapture,
  PackQuantityDisplay,
  PageHeader,
  Pagination,
  SearchField,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { CreateStockPositionDialog } from '../components/CreateStockPositionDialog'
import { useInventoryStock, useInventoryStores } from '../hooks/use-inventory'
import type { InventoryStockItem, ProductLifecycle } from '../types/inventory.types'
import { parseInventoryError } from '../utils/inventory-error'

const lifecycleOptions = [
  { value: '', label: 'كل الحالات' },
  { value: 'Active', label: 'نشط' },
  { value: 'Draft', label: 'مسودة' },
  { value: 'Retired', label: 'متوقف' },
]

export function InventoryStockPage() {
  const navigate = useNavigate()
  const { data: currentUser } = useCurrentUser()
  const permissions = useMemo(() => new Set(currentUser?.permissions ?? []), [currentUser?.permissions])

  const [search, setSearch] = useState('')
  const [storeLocationId, setStoreLocationId] = useState('')
  const [lifecycle, setLifecycle] = useState<ProductLifecycle | ''>('')
  const [page, setPage] = useState(1)
  const [isCreatePositionOpen, setIsCreatePositionOpen] = useState(false)

  const storesQuery = useInventoryStores({ page: 1, pageSize: 100 })
  const stockQuery = useInventoryStock({
    page,
    pageSize: 25,
    search: search || undefined,
    storeLocationId: storeLocationId || undefined,
    lifecycle: lifecycle ? (lifecycle as ProductLifecycle) : undefined,
  })

  const storeOptions = useMemo(() => {
    const list = (storesQuery.data?.items ?? []).map((store) => ({
      value: store.id,
      label: `${store.nameAr} (${store.code})`,
    }))
    return [{ value: '', label: 'كل المخازن' }, ...list]
  }, [storesQuery.data?.items])

  const resetFilters = () => {
    setSearch('')
    setStoreLocationId('')
    setLifecycle('')
    setPage(1)
  }

  const activeFilterCount = (search ? 1 : 0) + (storeLocationId ? 1 : 0) + (lifecycle ? 1 : 0)

  const columns: ColumnDef<InventoryStockItem>[] = [
    {
      id: 'product',
      header: 'الصنف',
      cell: ({ row }) => (
        <div>
          <p className="font-bold text-slate-900">{row.nameAr}</p>
          <p className="text-xs text-slate-500">
            {row.nameEn ? <BidiText>{row.nameEn}</BidiText> : <span className="text-slate-400">بدون اسم إنجليزي</span>}
          </p>
        </div>
      ),
      sortable: true,
    },
    {
      id: 'identifier',
      header: 'الكود / الباركود',
      cell: ({ row }) =>
        row.primaryIdentifier ? (
          <BidiText className="font-mono text-xs">{row.primaryIdentifier}</BidiText>
        ) : (
          <span className="text-xs text-slate-400">بدون معرّف</span>
        ),
    },
    {
      id: 'store',
      header: 'المخزن',
      cell: ({ row }) =>
        row.storeNameAr ? (
          <span className="text-xs font-semibold text-slate-800">{row.storeNameAr}</span>
        ) : (
          <span className="text-xs text-slate-500">
            {row.storeScopeStatus === 'ALL_STORES' ? 'كل المخازن' : 'غير محدد'}
          </span>
        ),
    },
    {
      id: 'stock',
      header: 'الرصيد الفعلي',
      cell: ({ row }) => {
        const isNotEstablished = row.stockStatus === 'NOT_ESTABLISHED' || row.quantity === null
        return (
          <PackQuantityDisplay
            display={row.quantityDisplay}
            quantity={row.quantity}
            exactNumerator={row.exactQuantityNumerator}
            exactDenominator={row.exactQuantityDenominator}
            isUnestablished={isNotEstablished}
            unestablishedMessage="لم يُعتمد رصيد لهذا الصنف"
          />
        )
      },
    },
    {
      id: 'expiry',
      header: 'الصلاحية والتشغيلة',
      cell: ({ row }) => {
        if (!row.expiryDate && row.batchIdentityStatus === 'NotSupplied') {
          return <span className="text-xs text-slate-400">غير مسجلة</span>
        }
        return (
          <div className="flex flex-col gap-1">
            {row.expiryDate && <ExpiryBadge expiryDate={row.expiryDate} />}
            {row.batchIdentityStatus === 'ExpiryOnly' ? (
              <span className="text-[11px] text-sky-700">صلاحية فقط، بدون رقم تشغيلة</span>
            ) : row.batchIdentityStatus === 'Verified' ? (
              <span className="text-[11px] font-medium text-emerald-700">تشغيلة موثقة</span>
            ) : row.batchIdentityStatus === 'Absent' ? (
              <span className="text-[11px] text-slate-400">بدون تشغيلة</span>
            ) : null}
          </div>
        )
      },
    },
    {
      id: 'lifecycle',
      header: 'حالة الصنف',
      cell: ({ row }) => {
        const variant = row.lifecycle === 'Active' ? 'success' : row.lifecycle === 'Draft' ? 'warning' : 'secondary'
        const label = row.lifecycle === 'Active' ? 'نشط' : row.lifecycle === 'Draft' ? 'مسودة' : 'متوقف'
        return <Badge variant={variant}>{label}</Badge>
      },
    },
    {
      id: 'actions',
      header: 'إجراءات',
      align: 'end',
      cell: ({ row }) => (
        <div className="flex items-center justify-end gap-1.5" onClick={(e) => e.stopPropagation()}>
          <Button
            variant="outline"
            size="sm"
            className="h-7 text-xs"
            onClick={() => navigate(`/inventory/stock/${row.productId}`)}
          >
            عرض التفاصيل
          </Button>
          {permissions.has('inventory.stock.adjust') && (
            <Button
              variant="ghost"
              size="sm"
              className="h-7 text-xs text-slate-600 hover:text-emerald-700"
              onClick={() => navigate(`/inventory/adjustments?productId=${row.productId}`)}
            >
              تعديل
            </Button>
          )}
          {permissions.has('inventory.transfer.create') && (
            <Button
              variant="ghost"
              size="sm"
              className="h-7 text-xs text-slate-600 hover:text-blue-700"
              onClick={() => navigate(`/inventory/transfers?productId=${row.productId}`)}
            >
              تحويل
            </Button>
          )}
        </div>
      ),
    },
  ]

  const parsedError = stockQuery.error ? parseInventoryError(stockQuery.error) : null

  return (
    <div className="space-y-5">
      <GlobalBarcodeScannerCapture onScan={(barcode) => { setSearch(barcode); setPage(1) }} />
      <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <PageHeader
          title="الرصيد والمخزون"
          subtitle="الأرصدة التشغيلية المعتمدة للأدوية مع تجزئة العبوة، التشغيلات، وحالات الإثبات."
        />
        <div className="flex flex-wrap items-center gap-2">
          {permissions.has('inventory.reconcile') && (
            <Button size="sm" onClick={() => setIsCreatePositionOpen(true)} className="gap-1.5">
              <Plus className="size-4" />
              إنشاء موضع مخزون
            </Button>
          )}
          {permissions.has('inventory.history.view') && (
            <Button variant="outline" size="sm" onClick={() => navigate('/inventory/movements')}>
              <ArrowLeftRight className="me-1.5 size-4" />
              حركة المخزون
            </Button>
          )}
          {permissions.has('reports.operational.view') && (
            <Button variant="outline" size="sm" onClick={() => navigate('/reports/stock')}>
              <SlidersHorizontal className="me-1.5 size-4" />
              تقرير الأرصدة
            </Button>
          )}
          {permissions.has('inventory.count.view') && (
            <Button variant="outline" size="sm" onClick={() => navigate('/inventory/counts')}>
              <ClipboardCheck className="me-1.5 size-4" />
              جرد الصيدلية
            </Button>
          )}
          {permissions.has('inventory.stock.adjust') && (
            <Button variant="outline" size="sm" onClick={() => navigate('/inventory/adjustments')}>
              <SlidersHorizontal className="me-1.5 size-4" />
              تعديل الرصيد
            </Button>
          )}
          {permissions.has('inventory.transfer.create') && (
            <Button variant="outline" size="sm" onClick={() => navigate('/inventory/transfers')}>
              <Truck className="me-1.5 size-4" />
              التحويل بين المخازن
            </Button>
          )}
        </div>
      </div>

      <Card className="border border-slate-200 bg-white p-4 shadow-xs">
        <FilterBar
          searchInput={
            <SearchField
              value={search}
              onChange={(value) => {
                setSearch(value)
                setPage(1)
              }}
              placeholder="ابحث باسم الصنف أو الكود أو الباركود... [F2]"
            />
          }
          activeFilterCount={activeFilterCount}
          onResetFilters={resetFilters}
        >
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
            <div className="w-40">
              <Combobox
                options={lifecycleOptions}
                value={lifecycle}
                onChange={(val) => {
                  setLifecycle(val as ProductLifecycle | '')
                  setPage(1)
                }}
                placeholder="حالة الصنف..."
              />
            </div>
          </div>
        </FilterBar>
      </Card>

      <DataTable
        columns={columns}
        data={stockQuery.data?.items ?? []}
        isLoading={stockQuery.isLoading}
        error={parsedError ? parsedError.message : null}
        onRetry={() => void stockQuery.refetch()}
        isFiltered={activeFilterCount > 0}
        onResetFilters={resetFilters}
        emptyTitle="لا توجد أرصدة مسجلة"
        emptyDescription="لم يتم تسجيل رصيد افتتاحي أو حركة مخزون معتمدة لهذا النطاق."
        filteredEmptyTitle="لا توجد نتائج مطابقة للبحث"
        filteredEmptyDescription="جرّب تعديل معايير البحث أو اختيار مخزن آخر."
        onRowClick={(row) => navigate(`/inventory/stock/${row.productId}`)}
      />

      <Pagination
        pageIndex={page - 1}
        pageSize={25}
        totalCount={stockQuery.data?.totalCount ?? 0}
        onPageChange={(next) => setPage(next + 1)}
      />

      <CreateStockPositionDialog
        open={isCreatePositionOpen}
        onOpenChange={setIsCreatePositionOpen}
      />
    </div>
  )
}
