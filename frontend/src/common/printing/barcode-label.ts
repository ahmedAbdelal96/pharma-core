import JsBarcode from 'jsbarcode'
import { escapeHtml } from './print-document'

export type LabelZone = 'Top' | 'Middle' | 'Bottom'
export type LabelAlign = 'Left' | 'Center' | 'Right'
export type MedicineNameLanguage = 'Arabic' | 'English' | 'Both'
export type BarcodeLabelFieldKey =
  | 'pharmacyName' | 'pharmacyPhone' | 'barcode' | 'barcodeText' | 'supplierCode'
  | 'itemCode' | 'productNameAr' | 'productNameEn' | 'unit' | 'publicPrice' | 'expiry' | 'batch'

export interface BarcodeLabelFieldLayout {
  key: BarcodeLabelFieldKey
  visible: boolean
  zone: LabelZone
  align: LabelAlign
  order: number
}

export interface BarcodeLabelLayout {
  widthMm: number
  heightMm: number
  fontScalePercent: number
  barcodeHeightMm: number
  medicineNameLanguage: MedicineNameLanguage
  fields: BarcodeLabelFieldLayout[]
}

/** Ahmed's real label: phone top-left, pharmacy top-right, barcode middle,
 * supplier code + item code + name + expiry + public price along the bottom. */
export const DEFAULT_BARCODE_LABEL_LAYOUT: BarcodeLabelLayout = {
  widthMm: 58,
  heightMm: 25,
  fontScalePercent: 100,
  barcodeHeightMm: 10,
  medicineNameLanguage: 'Arabic',
  fields: [
    { key: 'pharmacyPhone', visible: true, zone: 'Top', align: 'Left', order: 1 },
    { key: 'pharmacyName', visible: true, zone: 'Top', align: 'Right', order: 2 },
    { key: 'barcode', visible: true, zone: 'Middle', align: 'Center', order: 1 },
    { key: 'barcodeText', visible: false, zone: 'Middle', align: 'Center', order: 2 },
    { key: 'supplierCode', visible: true, zone: 'Bottom', align: 'Left', order: 1 },
    { key: 'itemCode', visible: true, zone: 'Bottom', align: 'Left', order: 2 },
    { key: 'productNameAr', visible: true, zone: 'Bottom', align: 'Center', order: 3 },
    { key: 'productNameEn', visible: true, zone: 'Bottom', align: 'Center', order: 4 },
    { key: 'unit', visible: false, zone: 'Bottom', align: 'Center', order: 5 },
    { key: 'expiry', visible: true, zone: 'Bottom', align: 'Right', order: 6 },
    { key: 'publicPrice', visible: true, zone: 'Bottom', align: 'Right', order: 7 },
    { key: 'batch', visible: false, zone: 'Bottom', align: 'Right', order: 8 },
  ],
}

export const BARCODE_LABEL_FIELD_LABELS: Record<BarcodeLabelFieldKey, string> = {
  pharmacyName: 'اسم الصيدلية',
  pharmacyPhone: 'تليفون الصيدلية',
  barcode: 'خطوط الباركود',
  barcodeText: 'قيمة الباركود كنص',
  supplierCode: 'كود المورد',
  itemCode: 'كود الصنف',
  productNameAr: 'اسم الدواء بالعربي',
  productNameEn: 'اسم الدواء بالإنجليزي',
  unit: 'الوحدة',
  publicPrice: 'سعر الجمهور',
  expiry: 'الصلاحية',
  batch: 'رقم التشغيلة',
}

const clamp = (value: unknown, min: number, max: number, fallback: number) => {
  const number = typeof value === 'number' && Number.isFinite(value) ? Math.round(value) : fallback
  return Math.min(max, Math.max(min, number))
}

export function normalizeBarcodeLabelLayout(layout?: Partial<BarcodeLabelLayout> | null): BarcodeLabelLayout {
  const fallback = DEFAULT_BARCODE_LABEL_LAYOUT
  const byKey = new Map((layout?.fields ?? []).map((field) => [field.key, field]))
  const heightMm = clamp(layout?.heightMm, 15, 100, fallback.heightMm)
  return {
    widthMm: clamp(layout?.widthMm, 20, 60, fallback.widthMm),
    heightMm,
    fontScalePercent: clamp(layout?.fontScalePercent, 70, 160, fallback.fontScalePercent),
    barcodeHeightMm: Math.min(heightMm - 1, clamp(layout?.barcodeHeightMm, 5, 40, fallback.barcodeHeightMm)),
    medicineNameLanguage: layout?.medicineNameLanguage === 'English' || layout?.medicineNameLanguage === 'Both'
      ? layout.medicineNameLanguage
      : 'Arabic',
    fields: fallback.fields.map((field) => {
      const saved = byKey.get(field.key)
      if (!saved) return { ...field }
      return {
        key: field.key,
        visible: typeof saved.visible === 'boolean' ? saved.visible : field.visible,
        zone: saved.zone === 'Top' || saved.zone === 'Middle' || saved.zone === 'Bottom' ? saved.zone : field.zone,
        align: saved.align === 'Left' || saved.align === 'Center' || saved.align === 'Right' ? saved.align : field.align,
        order: clamp(saved.order, 1, 99, field.order),
      }
    }),
  }
}

export interface BarcodeLabelData {
  pharmacyName?: string | null
  pharmacyPhone?: string | null
  barcodeValue?: string | null
  barcodePrintable?: boolean
  supplierCode?: string | null
  itemCode?: string | null
  productNameAr?: string | null
  productNameEn?: string | null
  unitNameAr?: string | null
  priceText?: string | null
  expiryDate?: string | null
  batchReference?: string | null
}

export function isBarcodePrintable(value?: string | null): boolean {
  return Boolean(value && value.length <= 80 && /^[\x21-\x7e]+$/.test(value))
}

export function renderBarcodeSvg(value: string, heightMm = 10, widthMm = 58): string {
  if (!isBarcodePrintable(value)) throw new Error('قيمة الباركود غير قابلة للطباعة.')
  const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg')
  const ean13 = /^\d{13}$/.test(value)
  JsBarcode(svg, value, {
    format: ean13 ? 'EAN13' : 'CODE128',
    displayValue: false,
    width: Math.max(1, Math.min(2.4, (widthMm * 3.2) / Math.max(40, value.length * 11))),
    height: Math.max(18, Math.round(heightMm * 3.78)),
    margin: 2,
    lineColor: '#0f172a',
    background: '#ffffff',
  })
  svg.setAttribute('role', 'img')
  svg.setAttribute('aria-label', `باركود ${value}`)
  svg.setAttribute('data-symbology', ean13 ? 'EAN13' : 'CODE128')
  svg.setAttribute('style', 'display:block;max-width:100%;height:auto')
  return svg.outerHTML
}

function expiryText(value?: string | null): string | undefined {
  if (!value) return undefined
  const match = /^(\d{4})-(\d{2})-\d{2}/.exec(value)
  return match ? `${match[2]}/${match[1].slice(2)}` : value
}

function fieldHtml(key: BarcodeLabelFieldKey, data: BarcodeLabelData, layout: BarcodeLabelLayout): string | undefined {
  const text = (value?: string | null) => (value?.trim() ? escapeHtml(value.trim()) : undefined)
  switch (key) {
    case 'pharmacyName': return text(data.pharmacyName)
    case 'pharmacyPhone': return text(data.pharmacyPhone) ? `<span class="print-ltr">${text(data.pharmacyPhone)}</span>` : undefined
    case 'barcode': {
      if (data.barcodeValue && (data.barcodePrintable ?? isBarcodePrintable(data.barcodeValue))) {
        try { return renderBarcodeSvg(data.barcodeValue, layout.barcodeHeightMm, layout.widthMm) } catch { /* honest fallback below */ }
      }
      return '<strong>مفيش باركود قابل للطباعة</strong>'
    }
    case 'barcodeText': return data.barcodeValue ? `<span class="print-ltr">${escapeHtml(data.barcodeValue)}</span>` : undefined
    case 'supplierCode': return text(data.supplierCode) ? `<span class="print-ltr">${text(data.supplierCode)}</span>` : undefined
    case 'itemCode': return text(data.itemCode) ? `<span class="print-ltr">${text(data.itemCode)}</span>` : undefined
    case 'productNameAr':
    case 'productNameEn': return undefined // handled by medicine-name language below
    case 'unit': return text(data.unitNameAr)
    case 'publicPrice': return text(data.priceText) ? `<span class="print-ltr">${text(data.priceText)} L.E</span>` : undefined
    case 'expiry': { const value = expiryText(data.expiryDate); return value ? `<span class="print-ltr">${escapeHtml(value)}</span>` : undefined }
    case 'batch': return text(data.batchReference) ? `<span class="print-ltr">${text(data.batchReference)}</span>` : undefined
  }
}

/**
 * Medicine name follows the explicit language choice. A missing chosen name
 * falls back to the recorded other name; nothing is translated or invented,
 * and a label never silently lacks a medicine name.
 */
export function medicineNameHtml(data: BarcodeLabelData, layout: BarcodeLabelLayout): string {
  const ar = data.productNameAr?.trim()
  const en = data.productNameEn?.trim()
  const arHtml = ar ? `<span data-medicine-name="ar">${escapeHtml(ar)}</span>` : undefined
  const enHtml = en ? `<span data-medicine-name="en" class="print-ltr">${escapeHtml(en)}</span>` : undefined
  if (layout.medicineNameLanguage === 'Both') {
    if (arHtml && enHtml) return `${arHtml} <span aria-hidden="true">·</span> ${enHtml}`
    return arHtml ?? enHtml ?? '<strong data-medicine-name="missing">اسم الدواء غير مسجل</strong>'
  }
  if (layout.medicineNameLanguage === 'English') {
    return enHtml ?? arHtml ?? '<strong data-medicine-name="missing">اسم الدواء غير مسجل</strong>'
  }
  return arHtml ?? enHtml ?? '<strong data-medicine-name="missing">اسم الدواء غير مسجل</strong>'
}

function medicineNameFieldHtml(
  key: 'productNameAr' | 'productNameEn',
  data: BarcodeLabelData,
  layout: BarcodeLabelLayout,
): string | undefined {
  const ar = data.productNameAr?.trim()
  const en = data.productNameEn?.trim()
  const arHtml = ar ? `<span data-medicine-name="ar">${escapeHtml(ar)}</span>` : undefined
  const enHtml = en ? `<span data-medicine-name="en" class="print-ltr">${escapeHtml(en)}</span>` : undefined
  if (layout.medicineNameLanguage === 'Both') {
    // Each language keeps its own «تسطيرة» placement; a missing one simply
    // does not print, the recorded other name still does.
    if (key === 'productNameAr') return arHtml ?? (enHtml ? undefined : '<strong data-medicine-name="missing">اسم الدواء غير مسجل</strong>')
    return enHtml
  }
  if (layout.medicineNameLanguage === 'Arabic' && key === 'productNameAr') {
    return arHtml ?? enHtml ?? '<strong data-medicine-name="missing">اسم الدواء غير مسجل</strong>'
  }
  if (layout.medicineNameLanguage === 'English' && key === 'productNameEn') {
    return enHtml ?? arHtml ?? '<strong data-medicine-name="missing">اسم الدواء غير مسجل</strong>'
  }
  return undefined
}

const alignStyle: Record<LabelAlign, string> = { Left: 'left', Center: 'center', Right: 'right' }

export function buildBarcodeLabelLayoutMarkup(
  data: BarcodeLabelData,
  rawLayout?: Partial<BarcodeLabelLayout> | null,
  kind = 'product-label',
): string {
  const layout = normalizeBarcodeLabelLayout(rawLayout)
  const fontPt = (base: number) => `${((base * layout.fontScalePercent) / 100).toFixed(1)}pt`
  const zones: LabelZone[] = ['Top', 'Middle', 'Bottom']
  const zoneHtml = zones.map((zone) => {
    const fields = layout.fields
      .filter((field) => field.zone === zone)
      .sort((a, b) => a.order - b.order)
    const parts: string[] = []
    for (const field of fields) {
      if (field.key === 'productNameAr' || field.key === 'productNameEn') {
        const nameHtml = medicineNameFieldHtml(field.key, data, layout)
        if (!nameHtml) continue
        parts.push(`<span data-label-field="medicineName" style="flex:1 1 auto;text-align:${alignStyle[field.align]};font-weight:700;font-size:${fontPt(8)}">${nameHtml}</span>`)
        continue
      }
      if (!field.visible) continue
      const html = fieldHtml(field.key, data, layout)
      if (!html) continue
      const grow = field.key === 'barcode' ? 'flex:1 1 100%' : 'flex:0 1 auto'
      const weight = field.key === 'publicPrice' || field.key === 'pharmacyName' ? 'font-weight:700;' : ''
      parts.push(`<span data-label-field="${field.key}" style="${grow};text-align:${alignStyle[field.align]};${weight}font-size:${fontPt(field.key === 'pharmacyName' ? 8 : 7)}">${html}</span>`)
    }
    if (!parts.length) return ''
    return `<div data-label-zone="${zone}" style="display:flex;align-items:center;gap:1.5mm;width:100%">${parts.join('')}</div>`
  }).join('')
  return `<article data-printable-kind="${kind}" class="print-label print-rtl" style="width:${layout.widthMm}mm;height:${layout.heightMm}mm;max-width:${layout.widthMm}mm;overflow:hidden;display:flex;flex-direction:column;justify-content:space-between;gap:0.5mm;padding:1mm 1.5mm;margin:0 auto;background:#fff;color:#0f172a;line-height:1.15">${zoneHtml}</article>`
}

export function barcodeLabelPageSize(rawLayout?: Partial<BarcodeLabelLayout> | null): string {
  const layout = normalizeBarcodeLabelLayout(rawLayout)
  return `${layout.widthMm}mm ${layout.heightMm}mm`
}
