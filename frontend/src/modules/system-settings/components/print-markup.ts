import JsBarcode from 'jsbarcode'
import { escapeHtml, escapeHtmlWithBreaks } from '@/common/printing/print-document'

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
  const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg')
  drawDemoBarcode(svg, value)
  return svg.outerHTML
}

export function drawDemoBarcode(svg: SVGSVGElement, value: string = DEMO_BARCODE_VALUE): void {
  const error = validateDemoBarcodeValue(value)
  if (error) throw new Error(error)
  JsBarcode(svg, value, {
    format: DEMO_BARCODE_SYMBOLOGY,
    displayValue: false,
    width: 1.8,
    height: 52,
    margin: 4,
    fontSize: 12,
    textMargin: 4,
    lineColor: '#0f172a',
    background: '#ffffff',
  })
  const width = Number(svg.getAttribute('width') ?? 0)
  svg.setAttribute('height', '76')
  const text = document.createElementNS('http://www.w3.org/2000/svg', 'text')
  text.setAttribute('x', String(width / 2))
  text.setAttribute('y', '70')
  text.setAttribute('text-anchor', 'middle')
  text.setAttribute('font-family', 'Arial, sans-serif')
  text.setAttribute('font-size', '12')
  text.setAttribute('direction', 'ltr')
  text.textContent = value
  svg.appendChild(text)
  svg.setAttribute('role', 'img')
  svg.setAttribute('aria-label', `باركود ${value}`)
  svg.setAttribute('data-symbology', DEMO_BARCODE_SYMBOLOGY)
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

export function buildBarcodeLabelMarkup(pharmacyName = '', pharmacyPhone = '', barcodeValue = DEMO_BARCODE_VALUE): string {
  const barcodeSvg = renderDemoBarcodeSvg(barcodeValue)
  return `<article data-printable-kind="barcode-label" class="print-label print-rtl"><h1 class="print-label__title">${escapeHtml(pharmacyName || 'اسم الصيدلية')}</h1><p class="print-label__phone print-ltr">${escapeHtml(pharmacyPhone || 'رقم التليفون')}</p><p class="print-label__product">باراسيتامول 500 مجم — عينة</p>${barcodeSvg}<p class="print-label__meta">الصلاحية: <span class="print-ltr">10/2027</span> · السعر: <span class="print-ltr">15.00</span> ج.م</p></article>`
}
