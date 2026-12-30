import { escapeHtml, escapeHtmlWithBreaks } from '@/common/printing/print-document'
import { buildBarcodeLabelLayoutMarkup, renderBarcodeSvg, type BarcodeLabelLayout } from '@/common/printing/barcode-label'

export const DEMO_BARCODE_SYMBOLOGY = 'CODE128'
export const DEMO_BARCODE_VALUE = 'PHARMA-TEST-001'

export function validateDemoBarcodeValue(value: string): string | undefined {
  if (!value.trim()) return 'قيمة الباركود التجريبية مطلوبة.'
  if (value.length > 80) return 'قيمة الباركود التجريبية طويلة جدًا.'
  if (!/^[\x20-\x7e]+$/.test(value)) return 'معاينة CODE128 التجريبية تقبل حروف وأرقام ASCII فقط.'
  return undefined
}

export function renderDemoBarcodeSvg(value: string = DEMO_BARCODE_VALUE): string {
  const error = validateDemoBarcodeValue(value)
  if (error) throw new Error(error)
  const svg = renderBarcodeSvg(value)
  return svg.replace('</svg>', `<text x="50%" y="92%" text-anchor="middle" font-family="Arial, sans-serif" font-size="12" direction="ltr">${escapeHtml(value)}</text></svg>`)
}

export function drawDemoBarcode(svg: SVGSVGElement, value: string = DEMO_BARCODE_VALUE): void {
  const error = validateDemoBarcodeValue(value)
  if (error) throw new Error(error)
  const template = document.createElement('template')
  template.innerHTML = renderDemoBarcodeSvg(value)
  const rendered = template.content.firstElementChild
  if (rendered) svg.replaceWith(rendered)
}

export interface ReceiptPrintFormValues {
  readonly receiptPharmacyName: string
  readonly receiptPharmacyPhone: string
  readonly headerText: string
  readonly footerText: string
  readonly copiesPerTransaction: number
  readonly printSalesInvoices?: boolean
}

export function buildReceiptMarkup(form: ReceiptPrintFormValues): string {
  const copies = Number.isInteger(form.copiesPerTransaction)
    ? Math.min(5, Math.max(1, form.copiesPerTransaction))
    : 1
  const oneCopy = `<article data-printable-kind="receipt" class="print-receipt print-rtl"><h1 class="print-receipt__title">${escapeHtml(form.receiptPharmacyName || 'اسم الصيدلية')}</h1><p class="print-receipt__phone print-ltr">${escapeHtml(form.receiptPharmacyPhone || 'رقم التليفون')}</p><hr class="print-receipt__rule"><p class="print-receipt__sample">${escapeHtmlWithBreaks(form.headerText || 'أهلاً وسهلاً بكم')}<br>عينة فاتورة — ليست عملية بيع حقيقية<br>${escapeHtmlWithBreaks(form.footerText || 'شكراً لزيارتكم')}</p><p class="print-receipt__meta">عدد النسخ: <span class="print-ltr">${copies}</span> · طباعة فواتير البيع تلقائيًا: ${form.printSalesInvoices ? 'مفعّلة' : 'غير مفعّلة'}</p></article>`
  return Array.from({ length: copies }, (_, index) =>
    index === 0 ? oneCopy : `<div style="break-before: page; page-break-before: always;">${oneCopy}</div>`,
  ).join('')
}

export function buildBarcodeLabelMarkup(
  pharmacyName = '',
  pharmacyPhone = '',
  barcodeValue = DEMO_BARCODE_VALUE,
  layout?: BarcodeLabelLayout | null,
): string {
  return buildBarcodeLabelLayoutMarkup({
    pharmacyName: pharmacyName || 'اسم الصيدلية',
    pharmacyPhone: pharmacyPhone || '0100 000 0000',
    barcodeValue,
    barcodePrintable: true,
    supplierCode: '1',
    itemCode: '7758',
    productNameAr: 'ليبيل 4 مجم 14 كيس',
    productNameEn: 'Lipil 4 mg 14 sachets',
    unitNameAr: 'علبة',
    priceText: '93.00',
    expiryDate: '2029-06-01',
    batchReference: 'B-001',
  }, layout, 'barcode-label')
}
