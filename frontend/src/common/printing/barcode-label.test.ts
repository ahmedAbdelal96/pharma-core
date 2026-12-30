import { describe, expect, it } from 'vitest'
import {
  DEFAULT_BARCODE_LABEL_LAYOUT,
  barcodeLabelPageSize,
  buildBarcodeLabelLayoutMarkup,
  normalizeBarcodeLabelLayout,
  type BarcodeLabelLayout,
} from './barcode-label'

const data = {
  pharmacyName: 'صيدلية <النور>',
  pharmacyPhone: '01032123699',
  barcodeValue: '622100000001',
  barcodePrintable: true,
  supplierCode: '1',
  itemCode: '7758',
  productNameAr: 'ليبيل 4 مجم 14 كيس',
  productNameEn: 'Lipil 4 mg 14 sachets',
  unitNameAr: 'علبة',
  priceText: '93.00',
  expiryDate: '2029-06-01',
  batchReference: 'B<1>',
}

const withLanguage = (medicineNameLanguage: BarcodeLabelLayout['medicineNameLanguage']): BarcodeLabelLayout => ({
  ...DEFAULT_BARCODE_LABEL_LAYOUT,
  medicineNameLanguage,
})

describe('barcode label layout («التسطيرة»)', () => {
  it('defaults to Ahmed label: supplier/item codes, expiry MM/YY, price, exact size', () => {
    const markup = buildBarcodeLabelLayoutMarkup(data)
    expect(markup).toContain('width:58mm;height:25mm')
    expect(markup).toContain('data-label-field="supplierCode"')
    expect(markup).toContain('>1</span>')
    expect(markup).toContain('7758')
    expect(markup).toContain('06/29')
    expect(markup).toContain('93.00 L.E')
    expect(markup).toContain('صيدلية &lt;النور&gt;')
    expect(markup.indexOf('supplierCode')).toBeLessThan(markup.indexOf('itemCode'))
    expect(markup.indexOf('itemCode')).toBeLessThan(markup.indexOf('medicineName'))
    expect(barcodeLabelPageSize()).toBe('58mm 25mm')
  })

  it('prints Arabic only, English only, or both by explicit language choice', () => {
    const arabic = buildBarcodeLabelLayoutMarkup(data, withLanguage('Arabic'))
    expect(arabic).toContain('ليبيل 4 مجم')
    expect(arabic).not.toContain('Lipil 4 mg')

    const english = buildBarcodeLabelLayoutMarkup(data, withLanguage('English'))
    expect(english).toContain('Lipil 4 mg')
    expect(english).not.toContain('ليبيل 4 مجم')

    const both = buildBarcodeLabelLayoutMarkup(data, withLanguage('Both'))
    expect(both).toContain('ليبيل 4 مجم')
    expect(both).toContain('Lipil 4 mg')
  })

  it('falls back to the recorded other name and never invents a translation', () => {
    const englishChosenArabicOnly = buildBarcodeLabelLayoutMarkup(
      { ...data, productNameEn: null }, withLanguage('English'))
    expect(englishChosenArabicOnly).toContain('ليبيل 4 مجم')

    const arabicChosenEnglishOnly = buildBarcodeLabelLayoutMarkup(
      { ...data, productNameAr: null }, withLanguage('Arabic'))
    expect(arabicChosenEnglishOnly).toContain('Lipil 4 mg')

    const neither = buildBarcodeLabelLayoutMarkup(
      { ...data, productNameAr: null, productNameEn: null }, withLanguage('Both'))
    expect(neither).toContain('اسم الدواء غير مسجل')
  })

  it('honours visibility, zone/order placement, and clamps unsafe sizes', () => {
    const layout = normalizeBarcodeLabelLayout({
      widthMm: 999,
      heightMm: 40,
      fields: DEFAULT_BARCODE_LABEL_LAYOUT.fields.map((field) => {
        if (field.key === 'publicPrice') return { ...field, visible: false }
        if (field.key === 'itemCode') return { ...field, zone: 'Top' as const, order: 1 }
        if (field.key === 'batch') return { ...field, visible: true }
        return field
      }),
    })
    expect(layout.widthMm).toBe(60)
    const markup = buildBarcodeLabelLayoutMarkup(data, layout)
    expect(markup).not.toContain('93.00 L.E')
    expect(markup).toContain('B&lt;1&gt;')
    expect(markup.indexOf('data-label-zone="Top"')).toBeLessThan(markup.indexOf('data-label-zone="Middle"'))
    expect(markup.indexOf('itemCode')).toBeLessThan(markup.indexOf('data-label-zone="Middle"'))
  })

  it('never invents supplier/item codes or a barcode', () => {
    const markup = buildBarcodeLabelLayoutMarkup({
      ...data, supplierCode: null, itemCode: null, barcodeValue: null, barcodePrintable: false,
    })
    expect(markup).not.toContain('data-label-field="supplierCode"')
    expect(markup).not.toContain('7758')
    expect(markup).toContain('مفيش باركود قابل للطباعة')
  })
})
