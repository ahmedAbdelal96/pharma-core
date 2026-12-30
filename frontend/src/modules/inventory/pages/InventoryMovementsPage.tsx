import { formatFullDateTime } from '@/common/utils/date-formatter'
import { useMemo, useState } from 'react'
import { RotateCcw, SlidersHorizontal, Truck } from 'lucide-react'
import { useNavigate, useSearchParams } from 'react-router-dom'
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
  ExpiryBadge,
  FilterBar,
  FormField,
  Input,
  PageHeader,
  Pagination,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { ProductSearchCombobox } from '../components/ProductSearchCombobox'
import { useInventoryMovements, useInventoryStores, useReverseMovement } from '../hooks/use-inventory'
import type { StockMovement, StockMovementType } from '../types/inventory.types'
import { parseInventoryError } from '../utils/inventory-error'

const movementTypeLabels: Record<StockMovementType, { label: string; variant: 'info' | 'success' | 'warning' | 'destructive' | 'secondary' }> = {
  StockCount: { label: 'جرد', variant: 'info' },
  Receipt: { label: 'استلام / شراء', variant: 'success' },
  Sale: { label: 'صرف / بيع', variant: 'info' },
  PurchaseReturn: { label: 'مرتجع مورد', variant: 'warning' },
  SalesReturn: { label: 'مرتجع مبيعات', variant: 'info' },
  Adjustment: { label: 'تسوية رصيد', variant: 'secondary' },
  TransferOut: { label: 'تحويل صادر', variant: 'warning' },
  TransferIn: { label: 'تحويل وارد', variant: 'success' },
  Opening: { label: 'رصيد بداية', variant: 'secondary' },
}

const typeOptions = [
  { value: '', label: 'كل أنواع الحركات' },
  { value: 'StockCount', label: 'جرد' },
  { value: 'Receipt', label: 'استلام / شراء' },
  { value: 'Sale', label: 'صرف / بيع' },
  { value: 'Adjustment', label: 'تسوية رصيد' },
  { value: 'TransferOut', label: 'تحويل صادر' },
  { value: 'TransferIn', label: 'تحويل وارد' },
  { value: 'SalesReturn', label: 'مرتجع مبيعات' },
  { value: 'PurchaseReturn', label: 'مرتجع مورد' },
  { value: 'Opening', label: 'رصيد بداية' },
]

const lossReasonLabels: Record<NonNullable<StockMovement['lossReason']>, string> = {
  ExpiryWriteOff: 'شطب منتهي الصلاحية',
  DamageWriteOff: 'شطب تالف أو مكسور',
  DestructionWriteOff: 'إتلاف معتمد',
  ShortageWriteOff: 'عجز فعلي',
  OtherAuthorizedLoss: 'خسارة معتمدة أخرى',
  CountCorrection: 'تصحيح جرد',
}

export function InventoryMovementsPage() {
  const navigate = useNavigate()
  const { data: currentUser } = useCurrentUser()
  const permissions = useMemo(() => new Set(currentUser?.permissions ?? []), [currentUser?.permissions])
  const canAdjust = permissions.has('inventory.stock.adjust')

  const [searchParams, setSearchParams] = useSearchParams()
  const [storeLocationId, setStoreLocationId] = useState('')
  const [movementType, setMovementType] = useState<StockMovementType | ''>('')
  const [catalogProductId, setCatalogProductId] = useState(
    () => searchParams.get('catalogProductId') ?? searchParams.get('productId') ?? ''
  )
  const [catalogProductName, setCatalogProductName] = useState(
    () => searchParams.get('productName') ?? searchParams.get('search') ?? ''
  )
  const [page, setPage] = useState(1)
  const [scanError, setScanError] = useState<string | null>(null)

  // Reversal dialog state
  const [reversingMovement, setReversingMovement] = useState<StockMovement | null>(null)
  const [reversalReason, setReversalReason] = useState('')
  const [reversalError, setReversalError] = useState<string | null>(null)
  const [reversalIdempotencyKey, setReversalIdempotencyKey] = useState('')

  const handleOpenReversal = (movement: StockMovement) => {
    setReversingMovement(movement)
    setReversalReason('')
    setReversalError(null)
    setReversalIdempotencyKey(`reversal-${movement.id}-${Date.now()}-${Math.random().toString(36).slice(2, 6)}`)
  }

  const storesQuery = useInventoryStores({ page: 1, pageSize: 100 })
  const movementsQuery = useInventoryMovements({
    page,
    pageSize: 25,
    catalogProductId: catalogProductId || undefined,
    search: !catalogProductId && catalogProductName ? catalogProductName : undefined,
    storeLocationId: storeLocationId || undefined,
    movementType: movementType ? (movementType as StockMovementType) : undefined,
  })

  const reverseMutation = useReverseMovement()

  const storeOptions = useMemo(() => {
    const list = (storesQuery.data?.items ?? []).map((store) => ({
      value: store.id,
      label: store.nameAr,
    }))
    return [{ value: '', label: 'كل المخازن' }, ...list]
  }, [storesQuery.data?.items])

  const resetFilters = () => {
    setStoreLocationId('')
    setMovementType('')
    setCatalogProductId('')
    setCatalogProductName('')
    setSearchParams({})
    setPage(1)
  }

  const handleReverseSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!reversingMovement) return
    setReversalError(null)

    if (!reversalReason.trim()) {
      setReversalError('سبب عكس الحركة مطلوب.')
      return
    }

    const idempotencyKey =
      reversalIdempotencyKey ||
      `reversal-${reversingMovement.id}-${Date.now()}-${Math.random().toString(36).slice(2, 6)}`

    try {
      await reverseMutation.mutateAsync({
        movementId: reversingMovement.id,
        request: {
          reason: reversalReason.trim(),
          idempotencyKey,
        },
      })
      setReversingMovement(null)
      setReversalReason('')
      setReversalIdempotencyKey('')
    } catch (err) {
      const parsed = parseInventoryError(err, 'تعذر عكس الحركة.')
      setReversalError(parsed.message)
    }
  }

  const columns: ColumnDef<StockMovement>[] = [
    {
      id: 'type',
      header: 'نوع الحركة',
      cell: ({ row }) => {
        const conf = movementTypeLabels[row.movementType] ?? { label: row.movementType, variant: 'secondary' }
        return <Badge variant={conf.variant}>{conf.label}</Badge>
      },
    },
    {
      id: 'product',
      header: 'الصنف',
      cell: ({ row }) => (
        <div>
          <span className="text-sm font-semibold text-slate-800">{row.productNameAr ?? 'صنف'}</span>
          {row.productPrimaryIdentifier && (
            <p className="text-[11px] text-slate-500">
              كود: <BidiText className="font-mono">{row.productPrimaryIdentifier}</BidiText>
            </p>
          )}
          {row.unitNameAr && <p className="text-[11px] text-slate-500">الوحدة: {row.unitNameAr}</p>}
        </div>
      ),
    },
    {
      id: 'beforeAfter',
      header: 'كان وبقى',
      cell: ({ row }) => {
        const before = row.beforeQuantityDisplay ?? row.beforeQuantityText
        const after = row.afterQuantityDisplay ?? row.afterQuantityText
        if (!before && !after) return <span className="text-xs text-slate-400">—</span>
        return (
          <span className="text-xs font-semibold text-slate-800">
            كان <BidiText>{before ?? '—'}</BidiText>
            {' ← '}
            بقى <BidiText>{after ?? '—'}</BidiText>
          </span>
        )
      },
    },
    {
      id: 'expiryBatch',
      header: 'الصلاحية والتشغيلة',
      cell: ({ row }) => (
        <div className="space-y-1">
          {row.expiryDate ? (
            <ExpiryBadge expiryDate={row.expiryDate} />
          ) : (
            <span className="text-xs text-slate-400">من غير صلاحية</span>
          )}
          {row.batchReference && (
            <p className="text-[11px] text-slate-500">
              تشغيلة: <BidiText className="font-mono">{row.batchReference}</BidiText>
            </p>
          )}
        </div>
      ),
    },
    {
      id: 'actor',
      header: 'اللي عملها',
      cell: ({ row }) => <span className="text-xs font-medium text-slate-700">{row.actorName ?? '—'}</span>,
    },
    {
      id: 'quantity',
      header: 'الحركة',
      cell: ({ row }) => {
        const raw = row.quantityDisplay ?? row.quantity
        if (!raw) {
          return <span className="text-xs text-slate-400">غير مسجلة</span>
        }
        const isPositive = !raw.startsWith('-')
        return (
          <span
            className={`font-mono text-sm font-bold ${
              isPositive ? 'text-emerald-700' : 'text-rose-700'
            }`}
          >
            <BidiText>{isPositive ? `+${raw}` : raw}</BidiText>
          </span>
        )
      },
    },
    {
      id: 'state',
      header: 'الحالة',
      cell: ({ row }) => {
        const isPosted = row.state === 'Posted'
        const isReversed = row.state === 'Reversed' || Boolean(row.reversalOfMovementId)
        return (
          <Badge variant={isPosted ? 'success' : isReversed ? 'secondary' : 'warning'}>
            {isPosted ? 'مرحّلة' : isReversed ? 'معكوسة' : row.state}
          </Badge>
        )
      },
    },
    {
      id: 'source',
      header: 'المستند المصدر',
      cell: ({ row }) => (
        <div>
          <span className="font-mono text-xs font-semibold text-slate-800">
            <BidiText>{row.sourceDocumentId}</BidiText>
          </span>
          <p className="text-[11px] text-slate-500">{row.sourceModule}</p>
        </div>
      ),
    },
    {
      id: 'transfer',
      header: 'الربط المزدوج',
      cell: ({ row }) => {
        if (row.transferId) {
          return (
            <Badge variant="outline" size="sm" className="bg-blue-50 text-blue-700">
              تحويل مزدوج
            </Badge>
          )
        }
        if (row.returnOfMovementId) {
          return (
            <Badge variant="outline" size="sm" className="bg-amber-50 text-amber-800">
              مرتجع موثق
            </Badge>
          )
        }
        return <span className="text-xs text-slate-400">—</span>
      },
    },
    {
      id: 'effectiveAt',
      header: 'التاريخ والوقت',
      cell: ({ row }) => (
        <span className="text-xs text-slate-500">
          <BidiText>{formatFullDateTime(row.effectiveAtUtc)}</BidiText>
        </span>
      ),
    },
    {
      id: 'reason',
      header: 'السبب / الملاحظات',
      cell: ({ row }) => (
        <div className="text-xs text-slate-600"><span className="line-clamp-1">{row.reason || '—'}</span>{row.lossReason && <Badge variant={row.lossReason === 'CountCorrection' ? 'secondary' : 'warning'} className="mt-1">{lossReasonLabels[row.lossReason]}</Badge>}</div>
      ),
    },
    {
      id: 'actions',
      header: 'إجراءات',
      align: 'end',
      cell: ({ row }) => {
        if (row.state === 'Posted' && !row.reversalOfMovementId && canAdjust) {
          return (
            <Button
              variant="outline"
              size="sm"
              className="h-7 text-xs text-rose-700 hover:bg-rose-50 hover:text-rose-800"
              onClick={() => handleOpenReversal(row)}
            >
              <RotateCcw className="me-1 size-3.5" />
              عكس الحركة
            </Button>
          )
        }
        return <span className="text-xs text-slate-400">—</span>
      },
    },
  ]

  const activeFilterCount = (storeLocationId ? 1 : 0) + (movementType ? 1 : 0) + (catalogProductId || catalogProductName ? 1 : 0)
  const parsedError = movementsQuery.error ? parseInventoryError(movementsQuery.error) : null

  return (
    <div className="space-y-5">
      <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <PageHeader
          title="حركة المخزون"
          subtitle="كل حركة على الصنف: كان كام وبقى كام، ومين عملها، وصلاحيتها وتشغيلتها."
        />
        <div className="flex flex-wrap items-center gap-2">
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
        <FilterBar activeFilterCount={activeFilterCount} onResetFilters={resetFilters}>
          <div className="flex flex-wrap items-center gap-3">
            <div className="w-72">
              <ProductSearchCombobox
                value={catalogProductId}
                globalScanner
                onScanError={setScanError}
                placeholder="ابحث عن صنف عشان تشوف حركته..."
                onSelect={(selection) => {
                  setScanError(null)
                  setCatalogProductId(selection.catalogProductId)
                  setCatalogProductName(selection.productNameAr)
                  setSearchParams({
                    catalogProductId: selection.catalogProductId,
                    ...(selection.productNameAr ? { productName: selection.productNameAr } : {}),
                  })
                  setPage(1)
                }}
              />
            </div>
            {scanError && <p role="alert" className="text-xs font-semibold text-rose-700">{scanError}</p>}
            {(catalogProductId || catalogProductName) && (
              <Badge variant="info" size="lg">
                حركة: {catalogProductName || 'الصنف المختار'}
              </Badge>
            )}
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
                options={typeOptions}
                value={movementType}
                onChange={(val) => {
                  setMovementType(val as StockMovementType | '')
                  setPage(1)
                }}
                placeholder="نوع الحركة..."
              />
            </div>
          </div>
        </FilterBar>
      </Card>

      <DataTable
        columns={columns}
        data={movementsQuery.data?.items ?? []}
        isLoading={movementsQuery.isLoading}
        error={parsedError ? parsedError.message : null}
        onRetry={() => void movementsQuery.refetch()}
        isFiltered={activeFilterCount > 0}
        onResetFilters={resetFilters}
        emptyTitle="مفيش حركات مسجلة"
        emptyDescription="مفيش حركة على الصنف ده في النطاق اللي اخترته."
      />

      <Pagination
        pageIndex={page - 1}
        pageSize={25}
        totalCount={movementsQuery.data?.totalCount ?? 0}
        onPageChange={(next) => setPage(next + 1)}
      />

      {/* Reversal Confirmation Dialog */}
      <Dialog open={Boolean(reversingMovement)} onOpenChange={(open) => !open && setReversingMovement(null)}>
        <DialogContent className="max-w-md">
          <DialogHeader>
            <DialogTitle className="flex items-center gap-2 text-rose-700">
              <RotateCcw className="size-5" />
              عكس حركة المخزون
            </DialogTitle>
            <DialogDescription>
              عكس الحركة سينشئ حركة مقابلة تلغي أثر هذه الحركة في رصيد المخزن المتاح مع توثيق السبب كاملاً.
            </DialogDescription>
          </DialogHeader>

          <form onSubmit={handleReverseSubmit} className="space-y-4 py-2">
            {reversalError && (
              <div className="rounded-md border border-rose-200 bg-rose-50 p-3 text-xs text-rose-800">
                {reversalError}
              </div>
            )}

            {reversingMovement?.transferId && (
              <div className="rounded-md border border-blue-200 bg-blue-50 p-3 text-xs text-blue-900">
                ℹ️ هذه الحركة جزء من عملية تحويل بين مخزنين. عكسها سيقوم تلقائياً بعكس ساقي التحويل المزدوج معاً وحفظ توازن كلا المخزنين.
              </div>
            )}

            <div className="rounded-md border border-slate-200 bg-slate-50 p-3 text-xs text-slate-700">
              <p>المستند: <BidiText className="font-mono font-bold">{reversingMovement?.sourceDocumentId}</BidiText></p>
              <p className="mt-1">الكمية الأصلية: <BidiText className="font-mono">{reversingMovement?.quantityDisplay || reversingMovement?.quantity}</BidiText></p>
            </div>

            <FormField label="سبب عكس الحركة" required hint="سجل سبب الإلغاء أو التراجع في سجل التدقيق">
              <Input
                value={reversalReason}
                onChange={(e) => setReversalReason(e.target.value)}
                placeholder="مثال: إلغاء حركة مسجلة بالخطأ بعد مراجعة الصيدلي..."
                required
              />
            </FormField>

            <DialogFooter className="mt-4">
              <DialogCancelButton onClick={() => setReversingMovement(null)}>
                إلغاء
              </DialogCancelButton>
              <Button type="submit" variant="destructive" disabled={reverseMutation.isPending}>
                {reverseMutation.isPending ? 'جاري العكس...' : 'تأكيد عكس الحركة'}
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>
    </div>
  )
}
