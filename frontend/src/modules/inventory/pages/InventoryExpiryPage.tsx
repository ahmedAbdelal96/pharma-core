import { useMemo, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import {
  Badge,
  BatchDisplay,
  BidiText,
  Button,
  Card,
  Combobox,
  DataTable,
  ExpiryBadge,
  FilterBar,
  PackQuantityDisplay,
  PageHeader,
  Pagination,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useInventoryStores, useStockIdentities } from '../hooks/use-inventory'
import type { BatchIdentityStatus, StockIdentity } from '../types/inventory.types'
import { parseInventoryError } from '../utils/inventory-error'

const batchStatusOptions = [
  { value: '', label: 'كل حالات التشغيلة' },
  { value: 'Verified', label: 'تشغيلة موثقة' },
  { value: 'Absent', label: 'بدون تشغيلة صراحة' },
  { value: 'ExpiryOnly', label: 'تاريخ صلاحية فقط' },
  { value: 'Unknown', label: 'حالة غير محسومة' },
  { value: 'NotSupplied', label: 'غير مسجلة' },
]

export function InventoryExpiryPage() {
  const navigate = useNavigate()

  const [storeLocationId, setStoreLocationId] = useState('')
  const [batchStatus, setBatchStatus] = useState<BatchIdentityStatus | ''>('')
  const [expiryFilter, setExpiryFilter] = useState('')
  const [expiringWithinDays, setExpiringWithinDays] = useState<number | undefined>()
  const [page, setPage] = useState(1)

  const storesQuery = useInventoryStores({ page: 1, pageSize: 100 })
  const identitiesQuery = useStockIdentities({
    page,
    pageSize: 25,
    storeLocationId: storeLocationId || undefined,
    batchIdentityStatus: batchStatus ? (batchStatus as BatchIdentityStatus) : undefined,
    expiryFilter: expiryFilter || undefined,
    expiringWithinDays,
  })

  const storeMap = useMemo(() => {
    const map = new Map<string, string>()
    for (const store of storesQuery.data?.items ?? []) {
      map.set(store.id, `${store.nameAr} (${store.code})`)
    }
    return map
  }, [storesQuery.data?.items])

  const storeOptions = useMemo(() => {
    const list = (storesQuery.data?.items ?? []).map((store) => ({
      value: store.id,
      label: `${store.nameAr} (${store.code})`,
    }))
    return [{ value: '', label: 'كل المخازن' }, ...list]
  }, [storesQuery.data?.items])

  const resetFilters = () => {
    setStoreLocationId('')
    setBatchStatus('')
    setExpiryFilter('')
    setExpiringWithinDays(undefined)
    setPage(1)
  }

  const columns: ColumnDef<StockIdentity>[] = [
    {
      id: 'identity',
      header: 'المخزن والموضع',
      cell: ({ row }) => (
        <div>
          <span className="font-semibold text-xs text-slate-800">
            {storeMap.get(row.storeLocationId) ?? 'المخزن'}
          </span>
          <p className="text-[11px] text-slate-400 font-mono">
            <BidiText>{row.id.slice(0, 12)}...</BidiText>
          </p>
        </div>
      ),
    },
    {
      id: 'expiry',
      header: 'تاريخ الصلاحية',
      cell: ({ row }) => {
        if (!row.expiryDate) {
          return <span className="text-xs text-slate-400">الصلاحية غير مسجلة</span>
        }
        return <ExpiryBadge expiryDate={row.expiryDate} />
      },
    },
    {
      id: 'batch',
      header: 'رقم وحالة التشغيلة',
      cell: ({ row }) => {
        if (row.batchReference) {
          return <BatchDisplay batchNumber={row.batchReference} expiryDate={row.expiryDate ?? undefined} />
        }
        const label =
          row.batchIdentityStatus === 'ExpiryOnly'
            ? 'تاريخ صلاحية فقط، بدون رقم تشغيلة'
            : row.batchIdentityStatus === 'Absent'
            ? 'بدون تشغيلة'
            : row.batchIdentityStatus === 'Unknown'
            ? 'غير محسومة'
            : 'غير مسجلة'
        return <span className="text-xs text-slate-400">{label}</span>
      },
    },
    {
      id: 'quantity',
      header: 'الرصيد الفعلي',
      cell: ({ row }) => (
        <PackQuantityDisplay
          display={row.quantityDisplay}
          quantity={row.quantity}
          exactNumerator={row.exactQuantityNumerator}
          exactDenominator={row.exactQuantityDenominator}
          isUnestablished={row.stockStatus === 'NotEstablished' || row.quantity === null}
          unestablishedMessage="غير مثبت"
        />
      ),
    },
    {
      id: 'provenance',
      header: 'المصدر',
      cell: ({ row }) => (
        <Badge variant={row.provenance === 'MODERN' ? 'success' : 'warning'} size="sm">
          {row.provenance === 'MODERN' ? 'حديث' : 'سجل سابق'}
        </Badge>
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
          className="h-7 text-xs"
          onClick={() => navigate(`/inventory/stock/${row.catalogProductId}`)}
        >
          عرض الصنف
        </Button>
      ),
    },
  ]

  const activeFilterCount = (storeLocationId ? 1 : 0) + (batchStatus ? 1 : 0) + (expiryFilter ? 1 : 0) + (expiringWithinDays ? 1 : 0)
  const parsedError = identitiesQuery.error ? parseInventoryError(identitiesQuery.error) : null

  return (
    <div className="space-y-5">
      <PageHeader
        title="الصلاحية والتشغيلات"
        subtitle="متابعة تواريخ انتهاء الصلاحية الموثقة وأرقام التشغيلات؛ بدون تلفيق تواريخ افتراضية."
      />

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
            <div className="w-48">
              <Combobox
                options={batchStatusOptions}
                value={batchStatus}
                onChange={(val) => {
                  setBatchStatus(val as BatchIdentityStatus | '')
                  setPage(1)
                }}
                placeholder="حالة التشغيلة..."
              />
            </div>
            <div className="w-48"><Combobox options={[{value:'',label:'كل تواريخ الصلاحية'},{value:'Expired',label:'منتهي الصلاحية'},{value:'Unresolved',label:'صلاحية غير محسومة'}]} value={expiryFilter} onChange={value => { setExpiryFilter(value); setExpiringWithinDays(undefined); setPage(1) }} placeholder="حالة الصلاحية" /></div>
            <div className="w-44"><Combobox options={[{value:'',label:'أي موعد'},{value:'30',label:'خلال 30 يوم'},{value:'60',label:'خلال 60 يوم'},{value:'90',label:'خلال 90 يوم'}]} value={expiringWithinDays ? String(expiringWithinDays) : ''} onChange={value => { setExpiringWithinDays(value ? Number(value) : undefined); setExpiryFilter(''); setPage(1) }} placeholder="قرب الصلاحية" /></div>
          </div>
        </FilterBar>
      </Card>

      <DataTable
        columns={columns}
        data={identitiesQuery.data?.items ?? []}
        isLoading={identitiesQuery.isLoading}
        error={parsedError ? parsedError.message : null}
        onRetry={() => void identitiesQuery.refetch()}
        isFiltered={activeFilterCount > 0}
        onResetFilters={resetFilters}
        emptyTitle="لا توجد بيانات صلاحية مسجلة"
        emptyDescription="لم يتم العثور على مواضع مخزون مسجلة لهذا النطاق."
      />

      <Pagination
        pageIndex={page - 1}
        pageSize={25}
        totalCount={identitiesQuery.data?.totalCount ?? 0}
        onPageChange={(next) => setPage(next + 1)}
      />
    </div>
  )
}
