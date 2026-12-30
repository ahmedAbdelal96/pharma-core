import { openPrintDocument } from '@/common/printing/print-document'
import {
  barcodeLabelPageSize,
  buildBarcodeLabelLayoutMarkup,
  normalizeBarcodeLabelLayout,
  type BarcodeLabelLayout,
} from '@/common/printing/barcode-label'
import type { ProductLabelQueueItem } from '../types/product-operations.types'

export function buildProductLabelsMarkup(
  items: readonly ProductLabelQueueItem[],
  layoutOverride?: BarcodeLabelLayout | null,
): string {
  const labels: string[] = []
  for (const item of items) {
    const quantity = Math.min(1000, Math.max(1, Math.trunc(item.quantity) || 1))
    const layout = normalizeBarcodeLabelLayout(layoutOverride ?? item.layout)
    const one = buildBarcodeLabelLayoutMarkup({
      pharmacyName: item.pharmacyName || 'الصيدلية',
      pharmacyPhone: item.pharmacyPhone,
      barcodeValue: item.barcodeValue,
      barcodePrintable: item.barcodePrintable,
      supplierCode: item.supplierCode,
      itemCode: item.itemCode,
      productNameAr: item.productNameAr,
      productNameEn: item.productNameEn,
      unitNameAr: item.unitNameAr,
      priceText: item.priceText,
      expiryDate: item.expiryDate,
      batchReference: item.batchReference,
    }, layout, 'product-label')
    for (let index = 0; index < quantity; index++) {
      labels.push(index === 0 && labels.length === 0 ? one : `<div style="break-before: page; page-break-before: always;">${one}</div>`)
    }
  }
  return labels.join('')
}

export function printProductLabels(
  items: readonly ProductLabelQueueItem[],
  layoutOverride?: BarcodeLabelLayout | null,
): boolean {
  if (!items.length) return false
  const layout = normalizeBarcodeLabelLayout(layoutOverride ?? items[0].layout)
  return openPrintDocument({
    title: 'ليبل أسعار الأصناف',
    content: buildProductLabelsMarkup(items, layout),
    pageSize: barcodeLabelPageSize(layout),
    pageMargin: '0',
  }) !== null
}
