import { describe, expect, it } from 'vitest'
import { buildBarcodeLabelMarkup, buildReceiptMarkup, DEMO_BARCODE_SYMBOLOGY, DEMO_BARCODE_VALUE, renderDemoBarcodeSvg, validateDemoBarcodeValue } from './print-markup'

describe('System Settings print previews', () => {
  it('renders a standards-compliant CODE128 SVG with the sample value', () => {
    const markup = renderDemoBarcodeSvg()

    expect(markup).toContain(`data-symbology="${DEMO_BARCODE_SYMBOLOGY}"`)
    expect(markup).toContain(DEMO_BARCODE_VALUE)
    expect((markup.match(/<rect/g) ?? []).length).toBeGreaterThan(10)
    expect(markup).not.toContain('data-digit-width')
  })

  it('rejects empty, non-ASCII, and oversized demonstration values', () => {
    expect(validateDemoBarcodeValue('')).toBeDefined()
    expect(validateDemoBarcodeValue('باركود')).toBeDefined()
    expect(validateDemoBarcodeValue('A'.repeat(81))).toBeDefined()
    expect(() => renderDemoBarcodeSvg('')).toThrow()
  })

  it('shares escaped printable receipt and label content', () => {
    const receipt = buildReceiptMarkup({
      receiptPharmacyName: '<صيدلية>',
      receiptPharmacyPhone: '01012345678',
      headerText: 'أهلاً\nبكم',
      footerText: 'شكراً',
      copiesPerTransaction: 2,
      printSalesInvoices: true,
    })
    const label = buildBarcodeLabelMarkup('صيدلية النور', '01012345678')

    expect(receipt).toContain('&lt;صيدلية&gt;')
    expect(receipt).toContain('data-printable-kind="receipt"')
    expect(receipt.match(/data-printable-kind="receipt"/g)).toHaveLength(2)
    expect(receipt).toContain('طباعة فواتير البيع تلقائيًا: مفعّلة')
    expect(label).toContain('data-printable-kind="barcode-label"')
    expect(label).toContain(`data-symbology="${DEMO_BARCODE_SYMBOLOGY}"`)
  })
})
