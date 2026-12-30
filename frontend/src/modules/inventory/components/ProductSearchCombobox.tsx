import { useState } from 'react'
import { BarcodeScanInput, Combobox, GlobalBarcodeScannerCapture } from '@/common/components'
import { inventoryApi } from '../services/inventory.api'

export interface ProductSearchSelection {
  catalogProductId: string
  productNameAr: string
  primaryIdentifier?: string | null
}

const searchProducts = async (query: string) => {
  const trimmed = query.trim()
  if (!trimmed) return []
  const res = await inventoryApi.stock({ search: trimmed, page: 1, pageSize: 20 })
  const seen = new Set<string>()
  return res.items
    .filter((item) => {
      if (seen.has(item.productId)) return false
      seen.add(item.productId)
      return true
    })
    .slice(0, 20)
    .map((item) => ({
      value: item.productId,
      label: item.nameAr,
      description: item.primaryIdentifier ? `كود: ${item.primaryIdentifier}` : undefined,
    }))
}

/** Resolves a scanned barcode to exactly one product, or an Arabic error. */
export async function resolveScannedProduct(
  barcode: string,
): Promise<{ selection?: ProductSearchSelection; error?: string }> {
  const res = await inventoryApi.stock({ search: barcode, page: 1, pageSize: 20 })
  const exact = res.items.filter(
    (item) => item.primaryIdentifier?.trim().toLowerCase() === barcode.trim().toLowerCase(),
  )
  const candidates = exact.length > 0 ? exact : res.items
  const uniqueIds = [...new Set(candidates.map((item) => item.productId))]
  if (uniqueIds.length === 1) {
    const item = candidates[0]
    return {
      selection: {
        catalogProductId: item.productId,
        productNameAr: item.nameAr,
        primaryIdentifier: item.primaryIdentifier,
      },
    }
  }
  return {
    error: uniqueIds.length === 0
      ? `مش لاقي صنف بالباركود ده: ${barcode}`
      : 'الباركود ده طلع أكتر من صنف، اختار الصنف الصح من البحث بالاسم.',
  }
}

export function ProductSearchCombobox({
  value,
  onSelect,
  placeholder = 'اكتب حرف أو اتنين من اسم الصنف...',
  disabled = false,
  globalScanner = false,
  onScanError,
}: {
  readonly value?: string
  readonly onSelect: (selection: ProductSearchSelection) => void
  readonly placeholder?: string
  readonly disabled?: boolean
  /** Capture scans from anywhere on the screen, not only this combobox. */
  readonly globalScanner?: boolean
  readonly onScanError?: (message: string) => void
}) {
  const [labels, setLabels] = useState<Record<string, string>>({})
  const handleGlobalScan = async (barcode: string) => {
    try {
      const { selection, error } = await resolveScannedProduct(barcode)
      if (selection) {
        setLabels((current) => ({ ...current, [selection.catalogProductId]: selection.productNameAr }))
        onSelect(selection)
      } else if (error) onScanError?.(error)
    } catch {
      onScanError?.('حصلت مشكلة واحنا بندور على الصنف، جرّب تمسح تاني.')
    }
  }
  return (
    <>
      {globalScanner && (
        <GlobalBarcodeScannerCapture onScan={handleGlobalScan} enabled={!disabled} />
      )}
    <Combobox
      value={value ?? ''}
      disabled={disabled}
      onChange={(productId) => {
        if (!productId) return
        onSelect({ catalogProductId: productId, productNameAr: labels[productId] ?? '' })
      }}
      asyncSearch={async (query) => {
        const options = await searchProducts(query)
        setLabels((current) => {
          const next = { ...current }
          for (const option of options) next[option.value] = option.label
          return next
        })
        return options
      }}
      placeholder={placeholder}
      searchPlaceholder="اكتب اسم الصنف أو الكود..."
      emptyMessage="مش لاقي صنف بالاسم ده"
      clearable={false}
      debounceMs={150}
    />
    </>
  )
}

/**
 * بحث الجرد السريع: مسح الباركود يفتح الصنف على طول،
 * أو كتابة حرف/اتنين في الـ combobox وتختار من حوالي 20 نتيجة.
 */
export function CountProductSearch({
  onSelect,
  disabled = false,
  searchKey = 0,
}: {
  readonly onSelect: (selection: ProductSearchSelection) => void
  readonly disabled?: boolean
  /** غيّر الرقم ده عشان التركيز يرجع لحقل المسح بعد حفظ صنف */
  readonly searchKey?: number
}) {
  const [scanError, setScanError] = useState<string | null>(null)
  const [isScanning, setIsScanning] = useState(false)

  const handleScan = async (barcode: string) => {
    setScanError(null)
    setIsScanning(true)
    try {
      const { selection, error } = await resolveScannedProduct(barcode)
      if (selection) onSelect(selection)
      else setScanError(error ?? 'مش لاقي صنف بالباركود ده.')
    } catch {
      setScanError('حصلت مشكلة واحنا بندور على الصنف، جرّب تمسح تاني.')
    } finally {
      setIsScanning(false)
    }
  }

  return (
    <div className="space-y-2">
      {/* Hidden capture: scan from anywhere on the count screen. */}
      <GlobalBarcodeScannerCapture onScan={handleScan} enabled={!disabled} />
      <div className="grid gap-3 md:grid-cols-2">
        <BarcodeScanInput
          key={searchKey}
          onScan={(barcode) => void handleScan(barcode)}
          placeholder="امسح باركود العلبة وهيفتح الصنف على طول..."
          autoFocus={!disabled}
        />
        <ProductSearchCombobox onSelect={onSelect} disabled={disabled} />
      </div>
      {isScanning && <p className="text-xs text-slate-500">جاري فتح الصنف...</p>}
      {scanError && (
        <p role="alert" className="rounded-md border border-rose-200 bg-rose-50 p-2.5 text-xs font-medium text-rose-800">
          {scanError}
        </p>
      )}
    </div>
  )
}
