import { escapeHtml, escapeHtmlWithBreaks, openPrintDocument } from '@/common/printing/print-document'
import type { SaleCheckoutResponse } from '../types/sales.types'
import { normalizeAdditionalCharges, paymentMethodLabel } from './sales-workflow'

export interface ReceiptSnapshot {
  readonly pharmacyName?: string
  readonly pharmacyPhone?: string
  readonly headerText?: string
  readonly footerText?: string
  readonly copiesPerTransaction: number
  readonly printSalesInvoices?: boolean
}

const stringField = (record: Record<string, unknown>, keys: readonly string[]): string | undefined => {
  for (const key of keys) {
    const value = record[key]
    if (typeof value === 'string' && value.trim()) return value.trim()
  }
  return undefined
}

const copiesField = (record: Record<string, unknown>): number => {
  for (const key of ['copiesPerTransaction', 'copies', 'copyCount', 'receiptCopies']) {
    const value = record[key]
    const parsed = typeof value === 'number' ? value : typeof value === 'string' ? Number(value) : NaN
    if (Number.isInteger(parsed) && parsed >= 1 && parsed <= 5) return parsed
  }
  return 1
}

/**
 * The backend snapshot has used both settings-style keys
 * (receiptPharmacyName/receiptPharmacyPhone) and profile-style keys
 * (pharmacyNameAr/phone). Accept both so a posted receipt never loses the
 * pharmacy name or phone because of the key spelling.
 */
export function parseReceiptSnapshot(value: string | null | undefined): ReceiptSnapshot {
  let record: Record<string, unknown> = {}
  if (value) {
    try {
      const parsed = JSON.parse(value) as unknown
      if (parsed && typeof parsed === 'object' && !Array.isArray(parsed)) {
        record = parsed as Record<string, unknown>
      }
    } catch {
      record = {}
    }
  }
  const printFlag = record.printSalesInvoices ?? record.printSaleInvoices ?? record.autoPrintSalesInvoices
  return {
    pharmacyName: stringField(record, [
      'receiptPharmacyName', 'pharmacyNameAr', 'pharmacyName', 'nameAr', 'name',
    ]),
    pharmacyPhone: stringField(record, [
      'receiptPharmacyPhone', 'pharmacyPhone', 'phone', 'telephone', 'mobile',
    ]),
    headerText: stringField(record, ['headerText', 'receiptHeaderText']),
    footerText: stringField(record, ['footerText', 'receiptFooterText']),
    copiesPerTransaction: copiesField(record),
    printSalesInvoices: typeof printFlag === 'boolean' ? printFlag : undefined,
  }
}

export function buildSaleReceiptMarkup(sale: SaleCheckoutResponse): string {
  const snapshot = parseReceiptSnapshot(sale.receiptSnapshotJson)
  const pharmacyName = snapshot.pharmacyName || 'اسم الصيدلية غير مضبوط'
  const charges = normalizeAdditionalCharges(sale.additionalCharges ?? sale.additionalChargesJson)
  const lines = sale.lines.map((line) =>
    `• ${line.productNameAr} [${line.quantityText} ${line.unitNameAr}] = ${line.lineTotalText} ${sale.currency}`,
  )
  const chargeLines = charges.map((charge) => `• ${charge.description} = ${charge.amountText} ${sale.currency}`)
  const allocations = (sale.allocations ?? []).map((allocation) => {
    const account = allocation.accountName ? ` — ${allocation.accountName}` : ''
    return `${paymentMethodLabel(allocation.method)}${account}: ${allocation.amountText} ${sale.currency}`
  })
  const oneCopy = `
    <section class="print-receipt" dir="rtl" style="font-family: sans-serif; padding: 12px; max-width: 300px; margin: 0 auto; text-align: center;">
      <h2 style="font-size: 16px; margin: 0 0 4px 0;">${escapeHtml(pharmacyName)}</h2>
      ${snapshot.pharmacyPhone ? `<p style="font-size: 11px; margin: 0 0 4px 0;" dir="ltr">${escapeHtml(snapshot.pharmacyPhone)}</p>` : ''}
      ${snapshot.headerText ? `<p style="font-size: 11px; margin: 0 0 8px 0; white-space: pre-line;">${escapeHtmlWithBreaks(snapshot.headerText)}</p>` : ''}
      <p style="font-size: 12px; margin: 0 0 8px 0; color: #555;">فاتورة بيع رقم: <strong>#${escapeHtml(String(sale.documentNumber))}</strong></p>
      ${sale.customerNameAr ? `<p style="font-size: 11px; margin: 0 0 8px 0;">العميل: ${escapeHtml(sale.customerNameAr)}</p>` : ''}
      <hr style="border: 0; border-top: 1px dashed #ccc; margin: 8px 0;" />
      <div style="font-size: 11px; text-align: right; line-height: 1.6;">
        ${escapeHtmlWithBreaks([...lines, ...chargeLines].join('\n'))}
      </div>
      ${sale.invoiceDiscountAmountText && sale.invoiceDiscountAmountText !== '0'
        ? `<p style="font-size: 11px; margin: 6px 0 0 0;">خصم الفاتورة: ${escapeHtml(sale.invoiceDiscountAmountText)} ${escapeHtml(sale.currency)}</p>`
        : ''}
      <hr style="border: 0; border-top: 1px dashed #ccc; margin: 8px 0;" />
      <p style="font-size: 14px; font-weight: bold; margin: 8px 0;">الإجمالي: ${escapeHtml(sale.totalText)} ${escapeHtml(sale.currency)}</p>
      ${allocations.length > 0 ? `<p style="font-size: 10px; margin: 4px 0; white-space: pre-line;">${escapeHtmlWithBreaks(allocations.join('\n'))}</p>` : ''}
      ${sale.changeText && sale.changeText !== '0' ? `<p style="font-size: 11px; margin: 4px 0;">الباقي: ${escapeHtml(sale.changeText)} ${escapeHtml(sale.currency)}</p>` : ''}
      <p style="font-size: 10px; color: #777; margin: 4px 0 0 0;">${escapeHtml(snapshot.footerText || 'شكراً لتعاملكم معنا')}</p>
    </section>`
  return Array.from({ length: snapshot.copiesPerTransaction }, (_, index) =>
    index === 0 ? oneCopy : `<div style="break-before: page; page-break-before: always;">${oneCopy}</div>`,
  ).join('')
}

/** Returns false instead of throwing when the browser cannot open printing. */
export function printSaleReceipt(sale: SaleCheckoutResponse): boolean {
  try {
    return openPrintDocument({
      title: `فاتورة بيع ${sale.documentNumber}`,
      content: buildSaleReceiptMarkup(sale),
    }) !== null
  } catch {
    return false
  }
}
