import type {
  CustomerBalanceResponse,
  HeldSale,
  HeldSaleLine,
  ReturnSearchInvoice,
  ReturnSearchProduct,
  ReturnSearchResponse,
  ReturnUnitOption,
  SaleAdditionalCharge,
  SaleCheckoutResponse,
  SaleSettlementAllocation,
  SaleTenderMethod,
} from '../types/sales.types'
import {
  absoluteExact,
  addExact,
  compareExact,
  isExactDecimalText,
  multiplyExact,
  ratioExactRounded,
  subtractExact,
} from './exact-money'

type RecordValue = Record<string, unknown>

const asRecord = (value: unknown): RecordValue =>
  value && typeof value === 'object' && !Array.isArray(value) ? value as RecordValue : {}

const asArray = (value: unknown): unknown[] => Array.isArray(value) ? value : []

const text = (value: unknown): string | undefined => {
  if (typeof value === 'string' && value.trim()) return value.trim()
  if (typeof value === 'number' && Number.isFinite(value)) return String(value)
  return undefined
}

const decimalText = (value: unknown): string | undefined => {
  const candidate = text(value)
  return candidate && isExactDecimalText(candidate) ? candidate : undefined
}

const firstText = (record: RecordValue, keys: readonly string[]): string | undefined => {
  for (const key of keys) {
    const value = text(record[key])
    if (value) return value
  }
  return undefined
}

const firstDecimal = (record: RecordValue, keys: readonly string[]): string | undefined => {
  for (const key of keys) {
    const value = decimalText(record[key])
    if (value) return value
  }
  return undefined
}

export const paymentMethodLabel = (method: SaleTenderMethod | string | undefined): string => {
  switch (method) {
    case 'CashDrawer': return 'درج النقدية (كاش)'
    case 'InstaPay': return 'Instapay'
    case 'Wallet': return 'محفظة'
    case 'VodafoneCash': return 'Vodafone Cash'
    case 'Credit': return 'آجل على حساب العميل'
    case 'CustomerCredit': return 'من رصيد العميل اللي له'
    default: return method || 'غير محدد'
  }
}

export function normalizePaymentMethod(value: unknown): SaleTenderMethod {
  const raw = text(value)?.toLowerCase().replace(/[\s_-]/g, '') ?? ''
  if (raw === 'instapay') return 'InstaPay'
  if (raw === 'vodafonecash' || raw === 'vodafone') return 'VodafoneCash'
  if (raw === 'wallet') return 'Wallet'
  if (raw === 'customercredit') return 'CustomerCredit'
  if (raw === 'credit' || raw === 'deferred' || raw === 'account') return 'Credit'
  return 'CashDrawer'
}

/**
 * Customer-balance contract used by the POS: positive means the customer owes
 * the pharmacy (عليه), negative means the pharmacy owes the customer (له).
 * Explicit owed/credit fields win over a signed balance alias.
 */
export function normalizeCustomerBalance(raw: unknown): CustomerBalanceResponse {
  const record = asRecord(raw)
  const nested = asRecord(record.balance ?? record.customerBalance ?? record.account)
  const source = Object.keys(nested).length > 0 ? { ...record, ...nested } : record
  const owed = firstDecimal(source, [
    'owedText', 'amountOwedText', 'amountOwedByCustomerText', 'debitBalanceText',
    'outstandingAmountText', 'receivableBalanceText',
  ])
  const credit = firstDecimal(source, [
    'creditText', 'amountDueToCustomerText', 'creditBalanceText', 'customerCreditText',
    'depositBalanceText',
  ])
  let signed: string
  if (owed !== undefined || credit !== undefined) {
    signed = subtractExact(absoluteExact(owed ?? '0'), absoluteExact(credit ?? '0'))
  } else {
    signed = firstDecimal(source, [
      'signedOwedText', 'balanceText', 'netBalanceText', 'outstandingBalanceText',
      'amountText', 'balance', 'netBalance',
    ]) ?? '0'
    const direction = firstText(source, ['direction', 'balanceDirection', 'kind'])?.toUpperCase() ?? ''
    const creditFlag = source.isCredit === true || source.hasCredit === true || source.isCreditor === true
    if ((creditFlag || direction.includes('CREDIT') || direction.includes('DUE_TO_CUSTOMER') || direction === 'له')
      && compareExact(signed, '0') > 0) {
      signed = `-${signed}`
    }
  }
  const comparison = compareExact(signed, '0')
  return {
    customerId: firstText(source, ['customerId', 'id']),
    signedOwedText: signed,
    owedText: comparison > 0 ? signed : '0',
    creditText: comparison < 0 ? absoluteExact(signed) : '0',
    direction: comparison > 0 ? 'OWED_BY_CUSTOMER' : comparison < 0 ? 'CREDIT_FOR_CUSTOMER' : 'ZERO',
    currency: firstText(source, ['currency']) ?? 'EGP',
    creditLimitText: firstDecimal(source, ['creditLimitText', 'maximumBalanceText', 'maxBalanceText']) ?? null,
  }
}

export function customerBalanceWording(signedOwedText: string): { label: string; amountText: string } {
  const comparison = compareExact(signedOwedText, '0')
  if (comparison > 0) return { label: 'عليه', amountText: signedOwedText }
  if (comparison < 0) return { label: 'له عند الصيدلية', amountText: absoluteExact(signedOwedText) }
  return { label: 'الحساب خالص', amountText: '0' }
}

/** Only the credit allocation changes the customer's account balance. */
export function customerBalanceAfterInvoice(
  signedOwedText: string,
  allocations: readonly SaleSettlementAllocation[],
): string {
  const creditAmount = allocations
    .filter((allocation) => allocation.method === 'Credit' && isExactDecimalText(allocation.amountText))
    .reduce((total, allocation) => addExact(total, allocation.amountText), '0')
  const customerCreditUsed = allocations
    .filter((allocation) => allocation.method === 'CustomerCredit' && isExactDecimalText(allocation.amountText))
    .reduce((total, allocation) => addExact(total, allocation.amountText), '0')
  return subtractExact(addExact(signedOwedText, creditAmount), customerCreditUsed)
}

export interface DiscountLimits {
  readonly maxPercentageText?: string
  readonly maxAmountText?: string
}

export function extractDiscountLimits(user: unknown): DiscountLimits {
  const record = asRecord(user)
  const nested = asRecord(record.discountLimits ?? record.salesDiscountLimits ?? record.limits)
  const source = { ...record, ...nested }
  return {
    maxPercentageText: firstDecimal(source, [
      'maxDiscountPercentageText', 'maximumDiscountPercentageText', 'discountLimitPercentageText',
      'maxSalesDiscountPercentageText', 'salesDiscountMaxPercentageText', 'maxSalesDiscountPercent', 'salesDiscountLimitPercentageText', 'discountPercentageLimitText',
    ]),
    maxAmountText: firstDecimal(source, [
      'maxDiscountAmountText', 'maximumDiscountAmountText', 'discountLimitAmountText',
      'maxSalesDiscountAmountText', 'salesDiscountMaxAmountText', 'maxSalesDiscountAmount', 'salesDiscountLimitAmountText', 'discountAmountLimitText',
    ]),
  }
}

export function discountLimitMessage(
  kind: 'Fixed' | 'Percentage' | '',
  valueText: string,
  limits: DiscountLimits,
): string | undefined {
  if (!kind || !valueText.trim()) return undefined
  if (!isExactDecimalText(valueText) || compareExact(valueText, '0') < 0) {
    return 'اكتب قيمة خصم صحيحة أكبر من أو تساوي صفر.'
  }
  if (kind === 'Percentage' && compareExact(valueText, '100') > 0) {
    return 'نسبة الخصم ما ينفعش تعدي 100%.'
  }
  if (kind === 'Percentage' && limits.maxPercentageText
    && compareExact(valueText, limits.maxPercentageText) > 0) {
    return `الخصم ده عدى الحد المسموح لك: أقصى خصم بالنسبة ${limits.maxPercentageText}%. قلّل النسبة أو كلّم صاحب الصيدلية.`
  }
  if (kind === 'Fixed' && limits.maxAmountText
    && compareExact(valueText, limits.maxAmountText) > 0) {
    return `الخصم ده عدى الحد المسموح لك: أقصى خصم بالجنيه ${limits.maxAmountText} ج.م. قلّل القيمة أو كلّم صاحب الصيدلية.`
  }
  return undefined
}

export function saleProfitText(sale: SaleCheckoutResponse | null | undefined): string | undefined {
  if (!sale) return undefined
  const record = sale as unknown as RecordValue
  return firstDecimal(record, ['profitTotalText', 'profitText', 'grossProfitText', 'invoiceProfitText', 'netProfitText', 'profitAmountText', 'grossProfitAmountText'])
}

export function normalizeAdditionalCharges(raw: unknown): SaleAdditionalCharge[] {
  let source = raw
  if (typeof raw === 'string') {
    try { source = JSON.parse(raw) } catch { source = [] }
  }
  return asArray(source).flatMap((item) => {
    const record = asRecord(item)
    const description = firstText(record, ['description', 'nameAr', 'label', 'reason'])
    const amountText = firstDecimal(record, ['amountText', 'amount', 'valueText'])
    return description && amountText ? [{ description, amountText }] : []
  })
}

function normalizeAllocations(raw: unknown): SaleSettlementAllocation[] | undefined {
  const allocations = asArray(raw).flatMap((item) => {
    const record = asRecord(item)
    const amountText = firstDecimal(record, ['amountText', 'amount'])
    if (!amountText) return []
    return [{
      method: normalizePaymentMethod(record.method ?? record.paymentMethod),
      amountText,
      accountId: firstText(record, ['accountId']) ?? null,
      accountName: firstText(record, ['accountName', 'accountNameAr']) ?? null,
      operatorReference: firstText(record, ['operatorReference', 'reference']) ?? null,
    }]
  })
  return allocations.length > 0 ? allocations : undefined
}

function normalizeHeldLine(raw: unknown): HeldSaleLine | undefined {
  const record = asRecord(raw)
  const productId = firstText(record, ['productId', 'catalogProductId', 'itemId'])
  const unitDefinitionId = firstText(record, ['unitDefinitionId', 'unitId'])
  const quantityText = firstDecimal(record, ['quantityText', 'quantity'])
  if (!productId || !unitDefinitionId || !quantityText) return undefined
  const discountKind = firstText(record, ['discountKind'])
  return {
    id: firstText(record, ['id']),
    productId,
    catalogProductId: firstText(record, ['catalogProductId']) ?? productId,
    productNameAr: firstText(record, ['productNameAr', 'productNameArSnapshot', 'nameAr']) ?? 'صنف',
    unitDefinitionId,
    unitNameAr: firstText(record, ['unitNameAr', 'unitNameArSnapshot', 'unitName']),
    quantityText,
    unitPriceText: firstDecimal(record, ['unitPriceText', 'priceText']) ?? null,
    stockIdentityId: firstText(record, ['stockIdentityId']) ?? null,
    priceId: firstText(record, ['priceId', 'productSalePriceId']) ?? null,
    discountKind: discountKind === 'Fixed' || discountKind === 'Percentage' ? discountKind : null,
    discountValueText: firstDecimal(record, ['discountValueText']) ?? null,
    discountReason: firstText(record, ['discountReason']) ?? null,
    priceOverrideText: firstDecimal(record, ['priceOverrideText']) ?? null,
    priceOverrideReason: firstText(record, ['priceOverrideReason']) ?? null,
  }
}

export function normalizeHeldSale(raw: unknown): HeldSale | undefined {
  const record = asRecord(raw)
  const nested = asRecord(record.heldSale ?? record.sale ?? record.document)
  const source = Object.keys(nested).length > 0 ? { ...record, ...nested } : record
  const id = firstText(source, ['id', 'heldSaleId'])
  if (!id) return undefined
  let chargesRaw: unknown = source.additionalCharges
  if (typeof source.additionalChargesJson === 'string') {
    try { chargesRaw = JSON.parse(source.additionalChargesJson) } catch { chargesRaw = [] }
  }
  const discountKind = firstText(source, ['invoiceDiscountKind', 'discountKind'])
  const lines = asArray(source.lines ?? source.items)
    .flatMap((line) => {
      const normalized = normalizeHeldLine(line)
      return normalized ? [normalized] : []
    })
  const charges = normalizeAdditionalCharges(chargesRaw)
  const computedTotal = lines.length > 0 && lines.every((line) => line.unitPriceText)
    ? (() => {
        const itemsTotal = lines.reduce(
          (total, line) => addExact(total, multiplyExact(line.quantityText, line.unitPriceText!)),
          '0',
        )
        const discountValue = firstDecimal(source, ['invoiceDiscountValueText', 'discountValueText'])
        const discountAmount = discountKind === 'Fixed' && discountValue
          ? discountValue
          : discountKind === 'Percentage' && discountValue
            ? ratioExactRounded(itemsTotal, discountValue, '100')
            : '0'
        const chargesTotal = charges.reduce((total, charge) => addExact(total, charge.amountText), '0')
        return addExact(subtractExact(itemsTotal, discountAmount), chargesTotal)
      })()
    : undefined
  return {
    id,
    storeLocationId: firstText(source, ['storeLocationId', 'storeId']) ?? null,
    storeNameAr: firstText(source, ['storeNameAr', 'storeName']) ?? null,
    customerId: firstText(source, ['customerId']) ?? null,
    customerNameAr: firstText(source, ['customerNameAr', 'customerName']) ?? null,
    status: firstText(source, ['status']) ?? 'Held',
    paymentMethod: normalizePaymentMethod(source.paymentMethod ?? source.method),
    notes: firstText(source, ['notes', 'note']) ?? null,
    invoiceDiscountKind: discountKind === 'Fixed' || discountKind === 'Percentage' ? discountKind : null,
    invoiceDiscountValueText: firstDecimal(source, ['invoiceDiscountValueText', 'discountValueText']) ?? null,
    invoiceDiscountReason: firstText(source, ['invoiceDiscountReason', 'discountReason']) ?? null,
    additionalCharges: charges,
    allocations: normalizeAllocations(source.allocations),
    totalText: firstDecimal(source, ['totalText', 'estimatedTotalText', 'totalAmountText', 'total']) ?? computedTotal ?? null,
    lineCount: typeof source.lineCount === 'number' ? source.lineCount : lines.length,
    lines,
    createdAtUtc: firstText(source, ['createdAtUtc', 'heldAtUtc', 'createdAt']) ?? null,
    updatedAtUtc: firstText(source, ['updatedAtUtc', 'updatedAt']) ?? null,
    createdByNameAr: firstText(source, ['createdByNameAr', 'createdByName', 'heldByNameAr']) ?? null,
    updatedByNameAr: firstText(source, ['updatedByNameAr', 'updatedByName']) ?? null,
  }
}

export function normalizeHeldSales(raw: unknown): HeldSale[] {
  const record = asRecord(raw)
  const items = Array.isArray(raw)
    ? raw
    : asArray(record.items ?? record.heldSales ?? record.results ?? record.data)
  return items.flatMap((item) => {
    const held = normalizeHeldSale(item)
    return held && held.status.toLowerCase() !== 'cancelled' && held.status.toLowerCase() !== 'completed'
      ? [held]
      : []
  })
}

export function normalizeReturnUnits(raw: unknown): ReturnUnitOption[] {
  return asArray(raw).flatMap((item) => {
    const record = asRecord(item)
    const unitDefinitionId = firstText(record, ['unitDefinitionId', 'unitId', 'id'])
    if (!unitDefinitionId) return []
    return [{
      unitDefinitionId,
      unitNameAr: firstText(record, ['unitNameAr', 'nameAr', 'unitName', 'label']) ?? 'وحدة',
      unitsPerReferenceUnitText: firstDecimal(record, [
        'unitsPerReferenceUnitText', 'unitsPerReferenceUnit', 'factorText', 'factor',
        'conversionFactorText', 'quantityPerReferenceUnitText',
      ]) ?? null,
      priceText: firstDecimal(record, ['priceText', 'unitPriceText', 'salePriceText']) ?? null,
      refundUnitPriceText: firstDecimal(record, [
        'refundUnitPriceText', 'refundPriceText', 'netUnitPriceText', 'paidUnitPriceText',
      ]) ?? null,
    }]
  })
}

function normalizeReturnProduct(raw: unknown): ReturnSearchProduct | undefined {
  const record = asRecord(raw)
  const nested = asRecord(record.product ?? record.item)
  const source = Object.keys(nested).length > 0 ? { ...record, ...nested } : record
  const productId = firstText(source, ['productId', 'catalogProductId', 'id'])
  if (!productId) return undefined
  const units = normalizeReturnUnits(source.units ?? source.availableUnits ?? source.returnUnits ?? source.unitOptions ?? source.packagingLevels ?? source.prices)
  const singleUnitId = firstText(source, ['unitDefinitionId', 'unitId'])
  if (units.length === 0 && singleUnitId) {
    units.push({
      unitDefinitionId: singleUnitId,
      unitNameAr: firstText(source, ['unitNameAr', 'unitName']) ?? 'الوحدة الكاملة',
      unitsPerReferenceUnitText: firstDecimal(source, ['unitsPerReferenceUnitText', 'unitsPerReferenceUnit']) ?? '1',
      priceText: firstDecimal(source, ['priceText', 'unitPriceText']) ?? null,
      refundUnitPriceText: firstDecimal(source, ['refundUnitPriceText']) ?? null,
    })
  }
  return {
    productId,
    productNameAr: firstText(source, ['productNameAr', 'nameAr', 'name']) ?? 'صنف',
    primaryIdentifier: firstText(source, ['primaryIdentifier', 'barcode', 'identifier']) ?? null,
    units,
  }
}

function normalizeReturnInvoice(raw: unknown): ReturnSearchInvoice | undefined {
  const record = asRecord(raw)
  const nested = asRecord(record.sale ?? record.invoice ?? record.document)
  const source = Object.keys(nested).length > 0 ? { ...record, ...nested } : record
  const saleId = firstText(source, ['saleId', 'originalSaleId', 'id'])
  if (!saleId) return undefined
  const rawLines = asArray(source.lines ?? source.items ?? source.saleLines)
  const lineSources = rawLines.length > 0 ? rawLines : [source]
  const lines = lineSources.flatMap((lineRaw) => {
    const line = asRecord(lineRaw)
    const productId = firstText(line, ['productId', 'catalogProductId'])
      ?? firstText(source, ['productId', 'catalogProductId'])
    if (!productId) return []
    const units = normalizeReturnUnits(line.units ?? line.availableUnits ?? line.returnUnits ?? line.unitOptions
      ?? source.units ?? source.availableUnits ?? source.returnUnits ?? source.unitOptions)
    return [{
      saleLineId: firstText(line, ['saleLineId', 'originalSaleLineId', 'lineId', 'id']) ?? null,
      productId,
      productNameAr: firstText(line, ['productNameAr', 'nameAr']) ?? firstText(source, ['productNameAr', 'nameAr']) ?? 'صنف',
      unitDefinitionId: firstText(line, ['unitDefinitionId', 'unitId']) ?? null,
      unitNameAr: firstText(line, ['unitNameAr', 'unitName']) ?? null,
      soldQuantityText: firstDecimal(line, ['soldQuantityText', 'quantityText', 'quantity']) ?? null,
      remainingQuantityText: firstDecimal(line, ['remainingQuantityText', 'returnableQuantityText']) ?? null,
      unitPriceText: firstDecimal(line, ['unitPriceText', 'priceText']) ?? null,
      maximumRefundText: firstDecimal(line, ['maximumRefundText', 'maxRefundText']) ?? null,
      netLineTotalText: firstDecimal(line, ['netLineTotalText', 'paidAmountText', 'lineTotalText']) ?? null,
      units,
    }]
  })
  const documentNumber = source.documentNumber ?? source.invoiceNumber ?? source.number
  return {
    saleId,
    documentNumber: typeof documentNumber === 'number' || typeof documentNumber === 'string' ? documentNumber : null,
    storeLocationId: firstText(source, ['storeLocationId', 'storeId']) ?? null,
    customerId: firstText(source, ['customerId']) ?? null,
    customerNameAr: firstText(source, ['customerNameAr', 'customerName']) ?? null,
    cashierNameAr: firstText(source, ['cashierNameAr', 'cashierName', 'sellerNameAr', 'createdByNameAr']) ?? null,
    createdAtUtc: firstText(source, ['createdAtUtc', 'postedAtUtc', 'soldAtUtc', 'createdAt']) ?? null,
    totalText: firstDecimal(source, ['totalText', 'totalAmountText', 'total']) ?? null,
    lines,
  }
}

export function normalizeReturnSearch(raw: unknown): ReturnSearchResponse {
  const record = asRecord(raw)
  const invoiceSources = Array.isArray(raw)
    ? raw
    : asArray(record.invoices ?? record.sales ?? record.matches ?? record.items ?? record.results)
  const productLike = (item: unknown) => {
    const candidate = asRecord(item)
    return !candidate.saleId && !candidate.originalSaleId && !candidate.documentNumber
      && !candidate.lines && Boolean(candidate.units ?? candidate.availableUnits ?? candidate.unitOptions)
      && Boolean(candidate.productId ?? candidate.catalogProductId)
  }
  const invoices = invoiceSources.filter((item) => !productLike(item)).flatMap((item) => {
    const invoice = normalizeReturnInvoice(item)
    return invoice ? [invoice] : []
  })
  const productSources = [
    ...asArray(record.products ?? record.itemsFound),
    ...invoiceSources.filter(productLike),
  ]
  const products = productSources.flatMap((item) => {
    const product = normalizeReturnProduct(item)
    return product ? [product] : []
  })
  const directProduct = normalizeReturnProduct(record.product ?? record.item ?? record)
  if (directProduct && !products.some((product) => product.productId === directProduct.productId)) {
    // A bare invoice list also has an id; only trust the root as a product when
    // the API explicitly nested it or returned unit choices for no-invoice returns.
    if (record.product || record.item || directProduct.units.length > 0) products.unshift(directProduct)
  }
  if (products.length === 0 && invoices.length > 0) {
    const firstLine = invoices[0].lines[0]
    if (firstLine) {
      products.push({
        productId: firstLine.productId,
        productNameAr: firstLine.productNameAr,
        units: firstLine.units,
      })
    }
  }
  return { product: products[0] ?? null, products, invoices }
}

export interface ReturnRefundEstimateInput {
  readonly quantityText: string
  readonly selectedUnit?: ReturnUnitOption
  readonly originalUnitDefinitionId?: string | null
  readonly originalUnitsPerReferenceUnitText?: string | null
  readonly soldQuantityText?: string | null
  readonly remainingQuantityText?: string | null
  readonly maximumRefundText?: string | null
  readonly netLineTotalText?: string | null
}

/**
 * Display estimate only. The posted refund is calculated by the backend from
 * the amount actually paid, including invoice discount allocation.
 */
export function estimateReturnRefund(input: ReturnRefundEstimateInput): string | undefined {
  const quantity = input.quantityText.trim()
  if (!isExactDecimalText(quantity) || compareExact(quantity, '0') <= 0) return undefined
  const selected = input.selectedUnit
  if (selected?.refundUnitPriceText) {
    try { return multiplyExact(quantity, selected.refundUnitPriceText) } catch { return undefined }
  }
  const selectedFactor = selected?.unitsPerReferenceUnitText ?? undefined
  const originalFactor = input.originalUnitsPerReferenceUnitText
    ?? (selected && selected.unitDefinitionId === input.originalUnitDefinitionId ? selectedFactor : undefined)
    ?? '1'
  try {
    if (input.maximumRefundText && input.remainingQuantityText && selectedFactor) {
      // maximumRefund covers remainingQuantity in the original unit.
      // return reference qty = quantity / selectedFactor;
      // remaining reference qty = remaining / originalFactor.
      return ratioExactRounded(
        input.maximumRefundText,
        multiplyExact(quantity, originalFactor),
        multiplyExact(input.remainingQuantityText, selectedFactor),
      )
    }
    if (input.netLineTotalText && input.soldQuantityText && selectedFactor) {
      return ratioExactRounded(
        input.netLineTotalText,
        multiplyExact(quantity, originalFactor),
        multiplyExact(input.soldQuantityText, selectedFactor),
      )
    }
    if (selected?.priceText) return multiplyExact(quantity, selected.priceText)
  } catch {
    return undefined
  }
  return undefined
}

export function remainingInSelectedUnit(
  remainingQuantityText: string,
  originalUnitsPerReferenceUnitText: string | null | undefined,
  selectedUnit: ReturnUnitOption | undefined,
): string | undefined {
  if (!selectedUnit?.unitsPerReferenceUnitText) return undefined
  try {
    return ratioExactRounded(
      remainingQuantityText,
      selectedUnit.unitsPerReferenceUnitText,
      originalUnitsPerReferenceUnitText ?? '1',
      4,
    )
  } catch {
    return undefined
  }
}
