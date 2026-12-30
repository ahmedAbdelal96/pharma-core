import { describe, expect, it } from 'vitest'
import {
  balanceAfterCollection,
  describeSignedBalance,
  expenseSourceAccounts,
  financialAccountTypeLabel,
  normalizeCustomerBalance,
  normalizeSupplierStatement,
  previousShiftClosedWithoutCount,
  shiftClosedWithoutCount,
} from '../utils/financial-labels'
import type { CashierShift, FinancialAccount } from '../types/cash-financial.types'

describe('financial account labels', () => {
  it('uses the exact Arabic labels Ahmed asked for', () => {
    expect(financialAccountTypeLabel('Safe')).toBe('الخزنة')
    expect(financialAccountTypeLabel('VodafoneCash')).toBe('فودافون كاش')
    expect(financialAccountTypeLabel('CashDrawer')).toBe('درج الشغل')
    expect(financialAccountTypeLabel('InstaPay')).toBe('إنستاباي')
  })

  it('expense sources are only the working drawer and the safe, with their balances kept', () => {
    const accounts = [
      { id: 'drawer', type: 'CashDrawer', isActive: true, balanceText: '2500' },
      { id: 'safe', type: 'Safe', isActive: true, balanceText: '10000' },
      { id: 'vodafone', type: 'VodafoneCash', isActive: true, balanceText: '700' },
      { id: 'old-safe', type: 'Safe', isActive: false, balanceText: '1' },
    ] as FinancialAccount[]
    expect(expenseSourceAccounts(accounts).map((account) => [account.id, account.balanceText])).toEqual([
      ['drawer', '2500'],
      ['safe', '10000'],
    ])
  })
})

describe('customer signed balance', () => {
  it('reads عليه / له / خالص from the signed balance', () => {
    expect(describeSignedBalance('1000')).toEqual({ direction: 'Owes', amountText: '1000', text: 'عليه 1000 ج.م' })
    expect(describeSignedBalance('-500')).toEqual({ direction: 'Credit', amountText: '500', text: 'له 500 ج.م' })
    expect(describeSignedBalance('0')).toEqual({ direction: 'Settled', amountText: '0', text: 'خالص' })
  })

  it('any collection amount works: partial, full, overpay, and deposit on a settled account', () => {
    expect(balanceAfterCollection('1000', '100').text).toBe('عليه 900 ج.م')
    expect(balanceAfterCollection('1000', '1000').text).toBe('خالص')
    expect(balanceAfterCollection('1000', '1500').text).toBe('له 500 ج.م')
    expect(balanceAfterCollection('0', '1000').text).toBe('له 1000 ج.م')
    expect(balanceAfterCollection('-500', '200').text).toBe('له 700 ج.م')
  })

  it('normalizes the balance contract and keeps amounts as exact strings', () => {
    expect(
      normalizeCustomerBalance(
        { customerId: 'c1', signedBalanceText: '1000.50', direction: 'Owes', owedAmountText: '1000.50', creditAmountText: '0', creditLimitText: '10000' },
        'c1',
      ),
    ).toEqual({
      customerId: 'c1',
      customerNameAr: null,
      signedBalanceText: '1000.50',
      direction: 'Owes',
      owedAmountText: '1000.50',
      creditAmountText: '0',
      creditLimitText: '10000',
    })
    // حد فاضي = مفيش حد، والاتجاه بيتحسب من الإشارة لو مش جاي
    const settled = normalizeCustomerBalance({ signedBalance: 0, owed: 0, credit: 0, limit: null }, 'c2')
    expect(settled.direction).toBe('Settled')
    expect(settled.creditLimitText).toBeNull()
    const credit = normalizeCustomerBalance({ owedAmountText: '0', creditAmountText: '500' }, 'c3')
    expect(credit.signedBalanceText).toBe('-500')
    expect(credit.direction).toBe('Credit')
  })
})

describe('supplier statement balance and limit', () => {
  it('normalizes signed balance and optional payable limit', () => {
    const statement = normalizeSupplierStatement({
      supplierId: 's1',
      supplierNameAr: 'المؤسسين',
      signedBalanceText: '100000',
      totalDueText: '100000',
      creditDueText: '0',
      maxPayableLimit: '100000',
      items: [],
    })
    expect(statement.signedBalanceText).toBe('100000')
    expect(statement.maxPayableLimit).toBe('100000')
    expect(describeSignedBalance(statement.signedBalanceText, 'علينا له', 'لينا عنده').text).toBe('علينا له 100000 ج.م')

    const open = normalizeSupplierStatement({ supplierId: 's2', supplierNameAr: 'مورد', totalDueText: '0', creditDueText: '250', items: [] })
    expect(open.signedBalanceText).toBe('-250')
    expect(open.maxPayableLimit).toBeNull()
  })
})

describe('cashier shift drawer counts', () => {
  const shift = (partial: Partial<CashierShift>): CashierShift => ({
    id: 'shift-1',
    accountId: 'drawer-1',
    accountName: 'درج الشغل',
    cashierUserId: 'u1',
    cashierDisplayName: 'أحمد',
    businessDate: '2026-12-30',
    openingCountText: '1000',
    countedClosingText: '1000',
    status: 'Closed',
    closeReason: null,
    openedAtUtc: '2026-12-30T08:00:00Z',
    closedAtUtc: '2026-12-30T16:00:00Z',
    ...partial,
  })

  it('flags a previous shift closed without a count so the owner can see it', () => {
    const withoutCount = shift({ id: 'old', countedClosingText: null })
    expect(shiftClosedWithoutCount(withoutCount)).toBe(true)
    expect(previousShiftClosedWithoutCount([withoutCount], 'drawer-1')?.id).toBe('old')
    expect(previousShiftClosedWithoutCount([withoutCount], 'drawer-2')).toBeNull()
  })

  it('a counted closing clears the warning, and an open shift is never flagged', () => {
    const counted = shift({ id: 'counted', countedClosingText: '950', closedAtUtc: '2026-12-30T20:00:00Z' })
    const withoutCount = shift({ id: 'old', countedClosingText: null })
    expect(previousShiftClosedWithoutCount([withoutCount, counted], 'drawer-1')).toBeNull()
    expect(shiftClosedWithoutCount(shift({ status: 'Open', countedClosingText: null, closedAtUtc: null }))).toBe(false)
  })
})
