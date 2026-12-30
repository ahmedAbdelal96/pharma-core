import { compareExact, subtractExact } from '@/common/utils/exact-money'
import type {
  CashierShift,
  CustomerBalance,
  CustomerBalanceDirection,
  FinancialAccount,
  FinancialAccountType,
  SupplierStatement,
} from '../types/cash-financial.types'

export const FINANCIAL_ACCOUNT_TYPE_LABELS: Record<FinancialAccountType, string> = {
  CashDrawer: 'درج الشغل',
  Safe: 'الخزنة',
  InstaPay: 'إنستاباي',
  VodafoneCash: 'فودافون كاش',
  Wallet: 'محفظة ذكية',
  BankAccount: 'حساب بنكي',
  CardSettlement: 'تسوية بطاقات',
  Other: 'حساب آخر',
}

export function financialAccountTypeLabel(type: string): string {
  return FINANCIAL_ACCOUNT_TYPE_LABELS[type as FinancialAccountType] ?? 'حساب آخر'
}

/** وصف اختيار الحساب: النوع بالعربي + الرصيد الحالي، عشان الموظف يشوف الفلوس فين قبل ما يختار. */
export function financialAccountOptionDescription(account: FinancialAccount): string {
  return `${financialAccountTypeLabel(account.type)} · الرصيد ${account.balanceText} ج.م`
}

/** مصادر المصروف العادي: درج الشغل أو الخزنة بس، وكل مصدر باين رصيده. */
export function expenseSourceAccounts(accounts: readonly FinancialAccount[]): FinancialAccount[] {
  return accounts.filter((account) => account.isActive && (account.type === 'CashDrawer' || account.type === 'Safe'))
}

const MONEY_PATTERN = /^-?\d+(?:\.\d{1,4})?$/

export function isValidMoneyText(value: string): boolean {
  return MONEY_PATTERN.test(value.trim())
}

export function isPositiveMoneyText(value: string): boolean {
  return isValidMoneyText(value) && compareExact(value.trim(), '0') > 0
}

export function isNonNegativeMoneyText(value: string): boolean {
  return isValidMoneyText(value) && compareExact(value.trim(), '0') >= 0
}

export interface SignedBalanceDescription {
  readonly direction: CustomerBalanceDirection
  /** المبلغ من غير إشارة. */
  readonly amountText: string
  /** مثال: «عليه 1000 ج.م» أو «له 500 ج.م» أو «خالص». */
  readonly text: string
}

/**
 * signed موجب = عليه، سالب = له، صفر = خالص.
 * owedWord/creditWord تتغير حسب الطرف (عميل: عليه/له، مورد: علينا له/لينا عنده).
 */
export function describeSignedBalance(
  signedBalanceText: string,
  owedWord = 'عليه',
  creditWord = 'له',
): SignedBalanceDescription {
  const signed = signedBalanceText.trim() || '0'
  const comparison = compareExact(signed, '0')
  if (comparison === 0) return { direction: 'Settled', amountText: '0', text: 'خالص' }
  if (comparison > 0) return { direction: 'Owes', amountText: signed, text: `${owedWord} ${signed} ج.م` }
  const amountText = signed.startsWith('-') ? signed.slice(1) : signed
  return { direction: 'Credit', amountText, text: `${creditWord} ${amountText} ج.م` }
}

/** الرصيد بعد تحصيل/توريد مبلغ من العميل: بينقص اللي عليه، والزيادة تبقى له. */
export function balanceAfterCollection(signedBalanceText: string, amountText: string): SignedBalanceDescription {
  return describeSignedBalance(subtractExact(signedBalanceText.trim() || '0', amountText.trim() || '0'))
}

type RawRecord = Record<string, unknown>

function textValue(raw: RawRecord, keys: readonly string[]): string | null {
  for (const key of keys) {
    const value = raw[key]
    if (value === null || value === undefined || value === '') continue
    return String(value)
  }
  return null
}

function normalizeDirection(rawDirection: unknown, signedBalanceText: string): CustomerBalanceDirection {
  const value = String(rawDirection ?? '').trim()
  if (['Owes', 'Debit', 'Owed', 'Due', 'عليه'].includes(value)) return 'Owes'
  if (['Credit', 'Creditor', 'له'].includes(value)) return 'Credit'
  if (['Settled', 'Zero', 'None', 'خالص'].includes(value)) return 'Settled'
  return describeSignedBalance(signedBalanceText).direction
}

/**
 * يطبع رد رصيد العميل لشكل واحد ثابت مهما اختلفت أسماء الحقول من الـ backend،
 * وكل المبالغ تفضل نصوص عشرية دقيقة من غير ما تعدي على أرقام عشرية في المتصفح.
 */
export function normalizeCustomerBalance(raw: unknown, fallbackCustomerId = ''): CustomerBalance {
  const record = (raw ?? {}) as RawRecord
  const owedAmountText = textValue(record, ['owedAmountText', 'owedText', 'owedAmount', 'owed']) ?? '0'
  const creditAmountText = textValue(record, ['creditAmountText', 'creditText', 'creditAmount', 'credit']) ?? '0'
  const signedBalanceText =
    textValue(record, ['signedBalanceText', 'signedBalance', 'signedAmountText', 'balanceText', 'balance']) ??
    subtractExact(owedAmountText, creditAmountText)
  const described = describeSignedBalance(signedBalanceText)
  return {
    customerId: textValue(record, ['customerId', 'id']) ?? fallbackCustomerId,
    customerNameAr: textValue(record, ['customerNameAr', 'customerName', 'nameAr']),
    signedBalanceText,
    direction: normalizeDirection(record.direction, signedBalanceText),
    owedAmountText: described.direction === 'Owes' ? described.amountText : owedAmountText,
    creditAmountText: described.direction === 'Credit' ? described.amountText : creditAmountText,
    creditLimitText: textValue(record, ['creditLimitText', 'creditLimit', 'limitText', 'maxBalanceText', 'limit']),
  }
}

export function normalizeSupplierStatement(raw: unknown): SupplierStatement {
  const record = (raw ?? {}) as RawRecord
  const totalDueText = textValue(record, ['totalDueText', 'totalDue', 'owedAmountText', 'owed']) ?? '0'
  const creditDueText = textValue(record, ['creditDueText', 'creditDue', 'creditAmountText', 'credit']) ?? '0'
  const signedBalanceText =
    textValue(record, ['signedBalanceText', 'signedBalance', 'balanceText', 'balance']) ??
    subtractExact(totalDueText, creditDueText)
  return {
    supplierId: textValue(record, ['supplierId', 'id']) ?? '',
    supplierNameAr: textValue(record, ['supplierNameAr', 'supplierName', 'nameAr']) ?? '',
    signedBalanceText,
    totalDueText,
    creditDueText,
    maxPayableLimit: textValue(record, ['maxPayableLimit', 'maxPayableLimitText', 'payableLimitText', 'limitText', 'limit']),
    totalItemCount: typeof record.totalItemCount === 'number' ? record.totalItemCount : (Array.isArray(record.items) ? record.items.length : 0),
    page: typeof record.page === 'number' ? record.page : 1,
    pageSize: typeof record.pageSize === 'number' ? record.pageSize : 25,
    items: Array.isArray(record.items) ? (record.items as SupplierStatement['items']) : [],
  }
}

/**
 * آخر وردية مقفولة على الدرج ده اتقفلت من غير ما يتكتب ساب كام في الدرج.
 * دي ملاحظة للمالك بس، ومش بتمنع الموظف اللي بعده يفتح ويكتب اللي لقاه.
 */
export function previousShiftClosedWithoutCount(
  shifts: readonly CashierShift[],
  accountId: string,
): CashierShift | null {
  if (!accountId) return null
  const closed = shifts
    .filter((shift) => shift.accountId === accountId && shift.status !== 'Open')
    .sort((a, b) => (b.closedAtUtc ?? b.openedAtUtc).localeCompare(a.closedAtUtc ?? a.openedAtUtc))
  const latest = closed[0]
  return latest && (latest.countedClosingText === null || latest.countedClosingText === undefined || latest.countedClosingText === '')
    ? latest
    : null
}

export function shiftClosedWithoutCount(shift: CashierShift): boolean {
  return shift.status !== 'Open' && (shift.closedWithoutCount === true || shift.status === 'ClosedWithoutCount' || shift.countedClosingText === null || shift.countedClosingText === undefined || shift.countedClosingText === '')
}
