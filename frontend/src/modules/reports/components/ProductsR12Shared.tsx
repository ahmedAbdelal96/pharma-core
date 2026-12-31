import type { ReactNode } from 'react'
import { Card, CardContent, Combobox, GlobalBarcodeScannerCapture } from '@/common/components'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import type { R12UnitQuantity } from '../types/products-r12.types'

export const r12Masked = 'محجوب بالصلاحية'
export const r12Unknown = 'غير محسوم'
export const r12Qty = (quantities?: R12UnitQuantity[] | null) =>
  !quantities?.length ? '—' : quantities.map(x => `${x.quantityText} ${x.unitNameAr}`).join(' · ')

/** Searchable product combobox + hidden scanner capture: scanning a barcode
 * (or typing the item code) selects the product without clicking first. */
export function R12ProductPicker({ idPrefix, filters, update, required = false }: {
  idPrefix: string; filters: ReportFilters
  update: (changes: Partial<ReportFilters>) => void; required?: boolean
}) {
  const onScan = async (barcode: string) => {
    const matches = await reportsApi.productOptions(barcode)
    if (matches.length === 1) update({ productId: matches[0].id })
  }
  return <>
    <GlobalBarcodeScannerCapture onScan={barcode => void onScan(barcode)} />
    <Combobox id={`${idPrefix}-product`} className="w-64" label="الصنف"
      value={filters.productId ?? null}
      onChange={value => update({ productId: value ?? undefined })}
      asyncSearch={async term => (await reportsApi.productOptions(term, filters.productId)).map(product => ({
        value: product.id, label: product.nameAr, description: product.nameEn ?? undefined,
      }))}
      placeholder={required ? 'اختار صنف أو امسح باركود' : 'كل الأصناف'}
      searchPlaceholder="ابحث بالاسم أو كود الصنف أو الباركود"
      emptyMessage="مفيش أصناف مطابقة" />
  </>
}

export function R12Section({ title, hint, children }: {
  title: string; hint?: string; children: ReactNode
}) {
  return <Card><CardContent className="space-y-2 p-4">
    <div>
      <h2 className="text-sm font-bold">{title}</h2>
      {hint && <p className="mt-0.5 text-xs text-muted-foreground">{hint}</p>}
    </div>
    {children}
  </CardContent></Card>
}

export function R12Chips({ items }: { items: ReactNode[] }) {
  if (!items.length) return <p className="text-xs text-muted-foreground">مفيش بيانات في الفترة/الفلاتر دي.</p>
  return <div className="flex flex-wrap gap-1.5">
    {items.map((item, index) =>
      <span key={index} className="rounded-md bg-muted/60 px-2 py-1 text-xs tabular-nums">{item}</span>)}
  </div>
}
