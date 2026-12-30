import { useEffect, useMemo, useState } from 'react'
import {
  Boxes,
  Check,
  Package,
  Plus,
  Store,
  X,
} from 'lucide-react'
import {
  Badge,
  BidiText,
  Button,
  Combobox,
  ExpiryBadge,
  FormField,
  GlobalBarcodeScannerCapture,
  PackQuantityDisplay,
} from '@/common/components'
import { useInventoryStockDetail, useInventoryStores, useStockIdentities } from '../hooks/use-inventory'
import { inventoryApi } from '../services/inventory.api'
import type { StockIdentity } from '../types/inventory.types'
import { CreateStockPositionDialog } from './CreateStockPositionDialog'

export interface StockPositionSelectorProps {
  readonly value: string // selected stockIdentityId
  readonly onChange: (
    stockIdentityId: string,
    details?: {
      productId: string
      storeId: string
      unitId: string
      unitName?: string
      quantity?: string | null
      quantityDisplay?: string | null
      concurrencyToken?: number
    }
  ) => void
  readonly label?: string
  readonly required?: boolean
  readonly error?: string | null
  readonly hint?: string
  readonly initialProductId?: string
  readonly disabledPositionId?: string
  readonly globalScanner?: boolean
  readonly scannerScope?: 'page' | 'dialog'
}

export function StockPositionSelector({
  value,
  onChange,
  label = 'موضع المخزون (الصنف والمخزن)',
  required = false,
  error = null,
  hint,
  initialProductId,
  disabledPositionId,
  globalScanner = false,
  scannerScope = 'dialog',
}: StockPositionSelectorProps) {
  const [selectedProductId, setSelectedProductId] = useState<string>(initialProductId ?? '')
  const [isDialogOpen, setIsDialogOpen] = useState(false)
  const [scanError, setScanError] = useState<string | null>(null)

  // Query stores to map storeLocationId -> store name
  const storesQuery = useInventoryStores({ page: 1, pageSize: 100 })
  const storeMap = useMemo(() => {
    const map = new Map<string, string>()
    for (const store of storesQuery.data?.items ?? []) {
      map.set(store.id, `${store.nameAr} (${store.code})`)
    }
    return map
  }, [storesQuery.data?.items])

  // Fallback stock identities query
  const identitiesQuery = useStockIdentities({ page: 1, pageSize: 50 })
  const identityFromQuery = useMemo(() => {
    return (identitiesQuery.data?.items ?? []).find((item) => item.id === value) ?? null
  }, [identitiesQuery.data?.items, value])

  // When value changes from outside, if we don't have selectedProductId, resolve it
  useEffect(() => {
    if (value && !selectedProductId) {
      if (identityFromQuery) {
        setSelectedProductId(identityFromQuery.catalogProductId)
      } else {
        void inventoryApi.stockIdentities({ page: 1, pageSize: 50 }).then((res) => {
          const found = res.items.find((item) => item.id === value)
          if (found) {
            setSelectedProductId(found.catalogProductId)
          }
        })
      }
    }
  }, [value, selectedProductId, identityFromQuery])

  // Sync initialProductId
  useEffect(() => {
    if (initialProductId) setSelectedProductId(initialProductId)
  }, [initialProductId])

  // Query stock detail for selected product (gives approvedPackaging and positions)
  const detailQuery = useInventoryStockDetail(selectedProductId || undefined)
  const detail = detailQuery.data

  // Selected position lookup: prefer detail.positions, fallback to identityFromQuery
  const selectedPosition = useMemo(() => {
    if (detail?.positions && value) {
      const found = detail.positions.find((p) => p.id === value)
      if (found) return found
    }
    return identityFromQuery
  }, [detail?.positions, identityFromQuery, value])

  // When selectedPosition is resolved externally, inform parent if needed
  useEffect(() => {
    if (selectedPosition && value) {
      const unitLevel = detail?.approvedPackaging?.levels?.find(
        (l) => l.unit.id === selectedPosition.unitDefinitionId
      )
      onChange(selectedPosition.id, {
        productId: selectedPosition.catalogProductId,
        storeId: selectedPosition.storeLocationId,
        unitId: selectedPosition.unitDefinitionId,
        unitName: unitLevel?.unit.nameAr,
        quantity: selectedPosition.quantity,
        quantityDisplay: selectedPosition.quantityDisplay,
        concurrencyToken: selectedPosition.concurrencyToken,
      })
    }
  }, [selectedPosition?.id])

  const availablePositions = useMemo(() => {
    if (detail?.positions && detail.positions.length > 0) return detail.positions
    if (selectedProductId) {
      return (identitiesQuery.data?.items ?? []).filter(
        (i) => i.catalogProductId === selectedProductId
      )
    }
    return []
  }, [detail?.positions, identitiesQuery.data?.items, selectedProductId])

  const handleSelectPosition = (pos: StockIdentity) => {
    const unitLevel = detail?.approvedPackaging?.levels?.find((l) => l.unit.id === pos.unitDefinitionId)
    onChange(pos.id, {
      productId: pos.catalogProductId,
      storeId: pos.storeLocationId,
      unitId: pos.unitDefinitionId,
      unitName: unitLevel?.unit.nameAr,
      quantity: pos.quantity,
      quantityDisplay: pos.quantityDisplay,
      concurrencyToken: pos.concurrencyToken,
    })
  }

  const handleClear = () => {
    onChange('')
    setSelectedProductId('')
  }

  const handleScan = async (barcode: string) => {
    setScanError(null)
    try {
      const res = await inventoryApi.stock({ search: barcode, pageSize: 20 })
      const exact = res.items.filter((item) => item.primaryIdentifier?.trim().toLowerCase() === barcode.trim().toLowerCase())
      const candidates = exact.length ? exact : res.items
      const productIds = [...new Set(candidates.map((item) => item.productId))]
      if (productIds.length !== 1) {
        setScanError(productIds.length ? 'الباركود ده مرتبط بأكتر من صنف — اختار الصنف الصح من البحث بالاسم.' : `مش لاقي صنف بالباركود ده: ${barcode}`)
        return
      }
      setSelectedProductId(productIds[0])
      onChange('')
    } catch {
      setScanError('حصلت مشكلة واحنا بندور على الصنف، جرّب تمسح تاني.')
    }
  }

  const handleSearchMedicines = async (query: string) => {
    if (!query.trim()) return []
    try {
      const res = await inventoryApi.stock({ search: query.trim(), pageSize: 20 })
      return res.items.map((item) => ({
        value: item.productId,
        label: item.nameAr,
        description: item.primaryIdentifier ? `كود: ${item.primaryIdentifier}` : undefined,
      }))
    } catch {
      return []
    }
  }

  return (
    <div className="space-y-2">
      {globalScanner && !isDialogOpen && <GlobalBarcodeScannerCapture scope={scannerScope} onScan={handleScan} />}
      {scanError && <p role="alert" className="rounded-lg border border-destructive/30 bg-destructive-muted/40 p-3 text-xs font-bold text-destructive">{scanError}</p>}
      <div className="flex items-center justify-between">
        <label className="text-xs font-semibold text-slate-700">
          {label} {required && <span className="text-rose-500">*</span>}
        </label>
        {selectedProductId && (
          <Button
            type="button"
            variant="ghost"
            size="sm"
            className="h-6 text-[11px] text-emerald-700 hover:text-emerald-800"
            onClick={() => setIsDialogOpen(true)}
          >
            <Plus className="me-1 size-3" />
            إضافة موضع مخزون للصنف
          </Button>
        )}
      </div>

      {/* Selected Position Card View */}
      {selectedPosition ? (
        <div className="relative rounded-xl border border-emerald-200 bg-emerald-50/40 p-3 shadow-2xs">
          <button
            type="button"
            onClick={handleClear}
            className="absolute end-2 top-2 rounded-md p-1 text-slate-400 hover:bg-slate-200/60 hover:text-slate-700"
            title="تغيير الاختيار"
          >
            <X className="size-4" />
          </button>

          <div className="flex items-start gap-3">
            <div className="rounded-lg bg-emerald-600 p-2 text-white shrink-0">
              <Package className="size-5" />
            </div>
            <div className="space-y-1 text-xs">
              <p className="font-bold text-slate-900 text-sm">
                {detail?.item.nameAr ?? 'صنف المخزون المحدد'}
              </p>
              <div className="flex flex-wrap items-center gap-2 text-slate-600">
                <span className="flex items-center gap-1 font-medium">
                  <Store className="size-3 text-slate-400" />
                  {storeMap.get(selectedPosition.storeLocationId) ?? 'المخزن المحدد'}
                </span>
                <span>·</span>
                <span>
                  الوحدة:{' '}
                  <strong>
                    {detail?.approvedPackaging?.levels?.find((l) => l.unit.id === selectedPosition.unitDefinitionId)
                      ?.unit.nameAr ?? 'وحدة معتمدة'}
                  </strong>
                </span>
                {selectedPosition.batchReference && (
                  <>
                    <span>·</span>
                    <span>
                      تشغيلة: <BidiText className="font-mono">{selectedPosition.batchReference}</BidiText>
                    </span>
                  </>
                )}
                {selectedPosition.expiryDate && (
                  <>
                    <span>·</span>
                    <ExpiryBadge expiryDate={selectedPosition.expiryDate} />
                  </>
                )}
              </div>

              <div className="mt-1 flex items-center gap-2 pt-1 border-t border-emerald-200/60">
                <span className="text-slate-500">الرصيد الحالي:</span>
                <PackQuantityDisplay
                  display={selectedPosition.quantityDisplay}
                  quantity={selectedPosition.quantity}
                  exactNumerator={selectedPosition.exactQuantityNumerator}
                  exactDenominator={selectedPosition.exactQuantityDenominator}
                  isUnestablished={
                    selectedPosition.stockStatus === 'NotEstablished' || selectedPosition.quantity === null
                  }
                  unestablishedMessage="الرصيد غير مُثبت"
                />
              </div>
            </div>
          </div>
        </div>
      ) : (
        <div className="space-y-3 rounded-xl border border-slate-200 bg-white p-3 shadow-2xs">
          {/* Step 1: Select Medicine */}
          <FormField label="الصنف" hint="ابحث باسم الدواء، الكود، أو الباركود">
            <Combobox
              value={selectedProductId}
              onChange={(val) => {
                setSelectedProductId(val ?? '')
                onChange('')
              }}
              asyncSearch={handleSearchMedicines}
              placeholder="ابحث واختر الصنف..."
              searchPlaceholder="اكتب اسم الدواء..."
            />
          </FormField>

          {/* Step 2: Show available positions for this medicine */}
          {selectedProductId && (
            <div className="space-y-2 pt-1">
              <span className="text-xs font-semibold text-slate-600 flex items-center justify-between">
                <span>مواضع المخزون المتاحة للصنف:</span>
                <span className="text-[11px] text-slate-400">
                  {detailQuery.isLoading ? 'جاري التحميل...' : `${availablePositions.length} موضع`}
                </span>
              </span>

              {detailQuery.isLoading ? (
                <div className="flex items-center justify-center p-4 text-xs text-slate-500 gap-2">
                  <Boxes className="size-4 animate-spin text-emerald-600" />
                  <span>جاري تحميل مواضع المخزون...</span>
                </div>
              ) : availablePositions.length === 0 ? (
                <div className="rounded-lg border border-dashed border-slate-200 p-4 text-center">
                  <p className="text-xs text-slate-500 mb-2">لا توجد مواضع مخزون مسجلة لهذا الصنف بعد.</p>
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    className="text-xs"
                    onClick={() => setIsDialogOpen(true)}
                  >
                    <Plus className="me-1 size-3.5" />
                    إنشاء موضع مخزون جديد الآن
                  </Button>
                </div>
              ) : (
                <div className="max-h-56 overflow-y-auto space-y-1.5 p-0.5">
                  {availablePositions.map((pos) => {
                    const isDisabled = pos.id === disabledPositionId
                    const isSelected = pos.id === value
                    const unitName =
                      detail?.approvedPackaging?.levels?.find((l) => l.unit.id === pos.unitDefinitionId)?.unit
                        .nameAr ?? 'وحدة معتمدة'
                    const storeName = storeMap.get(pos.storeLocationId) ?? 'المخزن'

                    return (
                      <div
                        key={pos.id}
                        role="button"
                        tabIndex={isDisabled ? -1 : 0}
                        onClick={() => !isDisabled && handleSelectPosition(pos)}
                        onKeyDown={(e) => {
                          if (!isDisabled && (e.key === 'Enter' || e.key === ' ')) {
                            e.preventDefault()
                            handleSelectPosition(pos)
                          }
                        }}
                        className={`flex items-center justify-between rounded-lg border p-2.5 text-xs transition-colors cursor-pointer select-none ${
                          isDisabled
                            ? 'opacity-40 cursor-not-allowed bg-slate-50 border-slate-200'
                            : isSelected
                            ? 'border-emerald-500 bg-emerald-50/80'
                            : 'border-slate-200 bg-white hover:bg-slate-50 hover:border-slate-300'
                        }`}
                      >
                        <div className="space-y-0.5">
                          <div className="flex items-center gap-2">
                            <span className="font-bold text-slate-800">{storeName}</span>
                            <Badge variant="outline" size="sm">
                              {unitName}
                            </Badge>
                            <Badge variant={pos.provenance === 'MODERN' ? 'success' : 'warning'} size="sm">
                              {pos.provenance === 'MODERN' ? 'حديث' : 'سابق'}
                            </Badge>
                          </div>
                          <div className="flex items-center gap-2 text-slate-500 text-[11px]">
                            {pos.expiryDate && (
                              <span>
                                الصلاحية: <BidiText>{pos.expiryDate}</BidiText>
                              </span>
                            )}
                            {pos.batchReference ? (
                              <span>
                                تشغيلة: <BidiText className="font-mono">{pos.batchReference}</BidiText>
                              </span>
                            ) : (
                              <span>بدون تشغيلة</span>
                            )}
                          </div>
                        </div>

                        <div className="flex items-center gap-2">
                          <div className="text-end">
                            <span className="text-[10px] text-slate-400 block">الرصيد:</span>
                            <PackQuantityDisplay
                              display={pos.quantityDisplay}
                              quantity={pos.quantity}
                              exactNumerator={pos.exactQuantityNumerator}
                              exactDenominator={pos.exactQuantityDenominator}
                              isUnestablished={pos.stockStatus === 'NotEstablished' || pos.quantity === null}
                              unestablishedMessage="غير مُثبت"
                            />
                          </div>
                          {isSelected && <Check className="size-4 text-emerald-600" />}
                        </div>
                      </div>
                    )
                  })}
                </div>
              )}
            </div>
          )}
        </div>
      )}

      {error && <p className="text-xs text-rose-600 font-medium">{error}</p>}
      {hint && !error && <p className="text-[11px] text-slate-500">{hint}</p>}

      {/* Create stock position modal */}
      <CreateStockPositionDialog
        open={isDialogOpen}
        onOpenChange={setIsDialogOpen}
        initialProductId={selectedProductId}
        onSuccess={(created) => {
          handleSelectPosition(created)
          setIsDialogOpen(false)
        }}
      />
    </div>
  )
}
