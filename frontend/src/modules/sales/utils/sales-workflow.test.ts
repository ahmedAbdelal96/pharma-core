import { describe, expect, it } from 'vitest'
import {
  customerBalanceAfterInvoice,
  customerBalanceWording,
  discountLimitMessage,
  estimateReturnRefund,
  extractDiscountLimits,
  normalizeCustomerBalance,
  normalizeHeldSales,
  normalizeReturnSearch,
  remainingInSelectedUnit,
} from './sales-workflow'

describe('customer balance عليه/له', () => {
  it('treats a positive signed balance as money the customer owes', () => {
    const balance = normalizeCustomerBalance({ customerId: 'c1', balanceText: '1000' })
    expect(balance).toMatchObject({ signedOwedText: '1000', owedText: '1000', creditText: '0' })
    expect(customerBalanceWording(balance.signedOwedText)).toEqual({ label: 'عليه', amountText: '1000' })
  })

  it('shows deposits/overpayment as credit for the customer, not zero', () => {
    const balance = normalizeCustomerBalance({ owedText: '0', creditText: '500' })
    expect(balance.signedOwedText).toBe('-500')
    expect(customerBalanceWording(balance.signedOwedText)).toEqual({
      label: 'له عند الصيدلية',
      amountText: '500',
    })
  })

  it('adds only the credit allocation to the balance after this invoice', () => {
    expect(customerBalanceAfterInvoice('-500', [{ method: 'Credit', amountText: '100' }])).toBe('-400')
    expect(customerBalanceAfterInvoice('1000', [{ method: 'CashDrawer', amountText: '100' }])).toBe('1000')
    expect(customerBalanceAfterInvoice('1000', [
      { method: 'InstaPay', amountText: '40', accountId: 'a1' },
      { method: 'Credit', amountText: '60' },
    ])).toBe('1060')
  })
})

describe('sales discount limits', () => {
  const limits = extractDiscountLimits({
    maxDiscountPercentageText: '10',
    maxDiscountAmountText: '50',
  })

  it('rejects a percentage above the user limit with a clear message', () => {
    expect(discountLimitMessage('Percentage', '30', limits)).toContain('أقصى خصم بالنسبة 10%')
    expect(discountLimitMessage('Percentage', '10', limits)).toBeUndefined()
  })

  it('rejects a fixed amount above the user limit with a clear message', () => {
    expect(discountLimitMessage('Fixed', '100', limits)).toContain('أقصى خصم بالجنيه 50 ج.م')
    expect(discountLimitMessage('Fixed', '20', limits)).toBeUndefined()
  })
})

describe('held sales normalization', () => {
  it('reads held invoices with charges and snapshot line names', () => {
    const held = normalizeHeldSales({
      items: [{
        id: 'held-1',
        storeLocationId: 'store-1',
        customerId: 'c1',
        customerNameAr: 'أحمد',
        status: 'Held',
        paymentMethod: 'Credit',
        additionalCharges: [{ description: 'حقنة', amountText: '20' }],
        lines: [{
          catalogProductId: 'p1',
          productNameArSnapshot: 'ديكانست',
          unitDefinitionId: 'box',
          unitNameArSnapshot: 'علبة',
          quantityText: '2',
          unitPriceText: '100',
        }],
      }],
    })
    expect(held).toHaveLength(1)
    expect(held[0]).toMatchObject({
      id: 'held-1',
      paymentMethod: 'Credit',
      totalText: '220',
      additionalCharges: [{ description: 'حقنة', amountText: '20' }],
    })
    expect(held[0].lines[0].productNameAr).toBe('ديكانست')
  })
})

describe('return search and smaller-unit refund', () => {
  it('normalizes invoices containing the searched item plus product units', () => {
    const result = normalizeReturnSearch({
      product: {
        productId: 'p1',
        productNameAr: 'ديكانست',
        units: [
          { unitDefinitionId: 'box', unitNameAr: 'علبة', unitsPerReferenceUnit: '1', priceText: '100' },
          { unitDefinitionId: 'strip', unitNameAr: 'شريط', unitsPerReferenceUnit: '2', priceText: '50' },
        ],
      },
      invoices: [{
        saleId: 's1',
        documentNumber: 12,
        customerNameAr: 'أحمد',
        totalText: '90',
        lines: [{
          saleLineId: 'l1',
          productId: 'p1',
          productNameAr: 'ديكانست',
          unitDefinitionId: 'box',
          unitNameAr: 'علبة',
          soldQuantityText: '1',
          remainingQuantityText: '1',
          maximumRefundText: '90',
        }],
      }],
    })
    expect(result.product?.units).toHaveLength(2)
    expect(result.invoices[0].documentNumber).toBe(12)
  })

  it('returns one strip at 45 EGP when the two-strip box was paid at 90 EGP', () => {
    expect(estimateReturnRefund({
      quantityText: '1',
      selectedUnit: { unitDefinitionId: 'strip', unitNameAr: 'شريط', unitsPerReferenceUnitText: '2' },
      originalUnitDefinitionId: 'box',
      originalUnitsPerReferenceUnitText: '1',
      soldQuantityText: '1',
      remainingQuantityText: '1',
      maximumRefundText: '90',
    })).toBe('45')
  })

  it('converts remaining boxes to strips for validation', () => {
    expect(remainingInSelectedUnit('1', '1', {
      unitDefinitionId: 'strip',
      unitNameAr: 'شريط',
      unitsPerReferenceUnitText: '2',
    })).toBe('2')
  })
})
