import { escapeHtml, openPrintDocument } from '@/common/printing/print-document'
import { renderDemoBarcodeSvg } from '@/modules/system-settings/components/print-markup'
import type { ProductLabelQueueItem } from '../types/product-operations.types'

export function buildProductLabelsMarkup(items: readonly ProductLabelQueueItem[]): string {
  const labels: string[] = []
  for (const item of items) {
    const quantity = Math.min(1000, Math.max(1, Math.trunc(item.quantity) || 1))
    let barcode = '<p class="print-label__meta"><strong>مفيش باركود قابل للطباعة</strong></p>'
    if (item.barcodeValue && item.barcodePrintable) {
      try { barcode = renderDemoBarcodeSvg(item.barcodeValue) } catch { barcode = `<p class="print-label__meta print-ltr">${escapeHtml(item.barcodeValue)}</p>` }
    } else if (item.barcodeValue) barcode = `<p class="print-label__meta print-ltr">${escapeHtml(item.barcodeValue)}</p>`
    const one = `<article data-printable-kind="product-label" class="print-label print-rtl"><h1 class="print-label__title">${escapeHtml(item.pharmacyName || 'الصيدلية')}</h1>${item.pharmacyPhone ? `<p class="print-label__phone print-ltr">${escapeHtml(item.pharmacyPhone)}</p>` : ''}<p class="print-label__product">${escapeHtml(item.productNameAr)}</p>${item.productNameEn ? `<p class="print-label__meta print-ltr">${escapeHtml(item.productNameEn)}</p>` : ''}${barcode}<p class="print-label__meta">${escapeHtml(item.unitNameAr)} · السعر: <span class="print-ltr">${escapeHtml(item.priceText)}</span> ج.م</p>${item.expiryDate ? `<p class="print-label__meta">الصلاحية: <span class="print-ltr">${escapeHtml(item.expiryDate)}</span></p>` : ''}${item.batchReference ? `<p class="print-label__meta">تشغيلة: <span class="print-ltr">${escapeHtml(item.batchReference)}</span></p>` : ''}</article>`
    for (let index = 0; index < quantity; index++) labels.push(index === 0 && labels.length === 0 ? one : `<div style="break-before: page; page-break-before: always;">${one}</div>`)
  }
  return labels.join('')
}
export function printProductLabels(items: readonly ProductLabelQueueItem[]): boolean {
  if (!items.length) return false
  return openPrintDocument({ title: 'ليبل أسعار الأصناف', content: buildProductLabelsMarkup(items), pageSize: '58mm auto' }) !== null
}
