import { describe, expect, it } from 'vitest'
import type { SaleCheckoutResponse } from '../types/sales.types'
import { buildSaleReceiptMarkup, parseReceiptSnapshot } from './receipt-print'

const sale = (receiptSnapshotJson: string): SaleCheckoutResponse => ({
  id: 'sale-1',
  documentNumber: 7,
  storeLocationId: 'store-1',
  status: 'Posted',
  totalText: '120',
  currency: 'EGP',
  lines: [{
    id: 'line-1',
    lineNumber: 1,
    productId: 'p1',
    productNameAr: 'ديكانست',
    unitDefinitionId: 'box',
    unitNameAr: 'علبة',
    stockIdentityId: 'stock-1',
    quantityText: '1',
    exactQuantityNumerator: '1',
    exactQuantityDenominator: '1',
    unitPriceText: '100',
    lineTotalText: '100',
    packagingDefinitionId: 'pack-1',
    packagingVersionNumber: 1,
  }],
  allocations: [{ method: 'VodafoneCash', amountText: '120', accountId: 'a1', accountName: 'Vodafone Cash الصيدلية' }],
  financialMovementIds: [],
  inventoryStatus: 'Posted',
  financialStatus: 'Posted',
  changeText: '0',
  receiptSnapshotJson,
  receiptAvailable: true,
  recoveryKey: 'key-1',
  postedAtUtc: '2026-12-30T00:00:00Z',
  additionalCharges: [{ description: 'حقنة', amountText: '20' }],
})

describe('receipt snapshot', () => {
  it('reads settings-style name/phone/copies/print flag', () => {
    const snapshot = parseReceiptSnapshot(JSON.stringify({
      receiptPharmacyName: 'صيدلية النور',
      receiptPharmacyPhone: '01012345678',
      copiesPerTransaction: 2,
      printSalesInvoices: true,
    }))
    expect(snapshot).toMatchObject({
      pharmacyName: 'صيدلية النور',
      pharmacyPhone: '01012345678',
      copiesPerTransaction: 2,
      printSalesInvoices: true,
    })
  })

  it('also reads profile-style pharmacyNameAr/phone keys', () => {
    const snapshot = parseReceiptSnapshot(JSON.stringify({
      pharmacyNameAr: 'صيدلية الشفا',
      phone: '01112345678',
      copies: 3,
    }))
    expect(snapshot.pharmacyName).toBe('صيدلية الشفا')
    expect(snapshot.pharmacyPhone).toBe('01112345678')
    expect(snapshot.copiesPerTransaction).toBe(3)
  })

  it('prints the configured number of copies with charges and account name', () => {
    const markup = buildSaleReceiptMarkup(sale(JSON.stringify({
      receiptPharmacyName: 'صيدلية النور',
      receiptPharmacyPhone: '01012345678',
      copiesPerTransaction: 2,
    })))
    expect(markup.match(/فاتورة بيع رقم/g)).toHaveLength(2)
    expect(markup).toContain('صيدلية النور')
    expect(markup).toContain('01012345678')
    expect(markup).toContain('حقنة = 20 EGP')
    expect(markup).toContain('Vodafone Cash — Vodafone Cash الصيدلية')
  })
})
