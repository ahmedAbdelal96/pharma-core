import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import {
  AlertCircle,
  AlertTriangle,
  CheckCircle2,
  ClipboardList,
  Contact,
  Loader2,
  Minus,
  PauseCircle,
  Plus,
  Printer,
  RefreshCw,
  Search,
  ShoppingCart,
  Settings2,
  Trash2,
} from 'lucide-react'
import { ApiError } from '@/common/api/api-error'
import {
  Badge,
  BidiText,
  Button,
  Card,
  CardContent,
  CardHeader,
  CardTitle,
  Combobox,
  type ComboboxOption,
  ConfirmDialog,
  DataTable,
  EmptyState,
  ErrorState,
  GlobalBarcodeScannerCapture,
  Input,
  MoneyDisplay,
  PageHeader,
  PackQuantityDisplay,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import {
  customersApi,
  useCustomers,
  type Customer,
} from '@/modules/customers/public'
import { useReceiptPrintConfig } from '@/modules/system-settings'
import { salesApi } from '../services/sales.api'
import {
  useCancelHeldSale,
  useCheckout,
  useCreateHeldSale,
  useCustomerBalance,
  useHeldSales,
  usePosContext,
  useResolveIdentifier,
  useUpdateHeldSale,
} from '../hooks/use-sales'
import type {
  CheckoutRequest,
  HeldSale,
  HeldSaleRequest,
  PosProductSearchResponse,
  SaleAdditionalCharge,
  SaleCheckoutResponse,
  SaleSettlementAllocation,
  SaleTenderMethod,
} from '../types/sales.types'
import { addExact, compareExact, isExactDecimalText, multiplyExact, percentageExact, subtractExact, sumExact } from '../utils/exact-money'
import {
  customerBalanceAfterInvoice,
  customerBalanceWording,
  discountLimitMessage,
  extractDiscountLimits,
  saleProfitText,
} from '../utils/sales-workflow'
import { parseReceiptSnapshot, printSaleReceipt } from '../utils/receipt-print'
import { PaymentPanel } from '../components/PaymentPanel'
import { PosProductSearchDialog } from '../components/PosProductSearchDialog'
import { SalesProductCombobox } from '../components/SalesProductCombobox'
import { ReceiptModal } from '../components/ReceiptModal'
import { SaleLineAdjustmentDialog } from '../components/SaleLineAdjustmentDialog'
import { HeldSalesDialog } from '../components/HeldSalesDialog'
import { PosAlternativesDialog, type PosAlternativesSource } from '../components/PosAlternativesDialog'
import { addAlternativeToCart, replaceCartLineWithAlternative } from '../utils/cart-alternatives'
import type { PosAlternativeItem, PosAlternativeUnit } from '../types/sales.types'
import { inventoryApi } from '@/modules/inventory'

interface CartLine {
  key: string
  item: PosProductSearchResponse
  quantityText: string
  priceId: string | null
  unitDefinitionId: string | null
  stockIdentityId: string | null
  discountKind?: 'Fixed' | 'Percentage'
  discountValueText?: string
  discountReason?: string
  priceOverrideText?: string
  priceOverrideReason?: string
}

const STORAGE_IN_FLIGHT_KEY = 'pharmacore_pos_checkout_in_flight'
const cartLineGrossText = (line: CartLine) => {
  const price = line.item.prices.find((candidate) => candidate.id === line.priceId)
  const unitPrice = line.priceOverrideText?.trim() || price?.priceText
  if (!unitPrice) return '0'
  try { return multiplyExact(line.quantityText, unitPrice) } catch { return '0' }
}
const cartLineDiscountAmount = (line: CartLine) => {
  if (!line.discountKind || !line.discountValueText?.trim()) return '0'
  try { return line.discountKind === 'Fixed' ? line.discountValueText.trim() : percentageExact(cartLineGrossText(line), line.discountValueText.trim()) } catch { return '0' }
}
type PosCheckoutStage =
  | { stage: 'EditableCart' }
  | { stage: 'CheckoutInProgress'; request: CheckoutRequest }
  | { stage: 'ConfirmedSuccess'; response: SaleCheckoutResponse }
  | { stage: 'KnownRejection'; error: string }
  | { stage: 'UnknownNetworkResult'; recoveryKey: string; request?: CheckoutRequest; message: string }
  | { stage: 'RecoveryInProgress'; recoveryKey: string; request?: CheckoutRequest }

export function SalesPage() {
  const context = usePosContext()
  const user = useCurrentUser()
  const resolve = useResolveIdentifier()
  const checkout = useCheckout()

  const [cart, setCart] = useState<CartLine[]>([])
  const [customer, setCustomer] = useState<Customer>()
  const [searchOpen, setSearchOpen] = useState(false)
  const [scannerError, setScannerError] = useState<string>()
  const [allocations, setAllocations] = useState<SaleSettlementAllocation[]>([])
  const [cashReceivedText, setCashReceivedText] = useState<string | null>(null)
  const [isAllocationsValid, setIsAllocationsValid] = useState(true)
  const [notes, setNotes] = useState('')
  const [invoiceDiscountKind, setInvoiceDiscountKind] = useState<'Fixed' | 'Percentage' | ''>('')
  const [invoiceDiscountValueText, setInvoiceDiscountValueText] = useState('')
  const [invoiceDiscountReason, setInvoiceDiscountReason] = useState('')
  const [receiptOpen, setReceiptOpen] = useState(false)
  const [lastSale, setLastSale] = useState<SaleCheckoutResponse | null>(null)
  const [successMessage, setSuccessMessage] = useState<string>()
  const [additionalCharges, setAdditionalCharges] = useState<SaleAdditionalCharge[]>([])
  const [heldSaleId, setHeldSaleId] = useState<string | null>(null)
  const [heldListOpen, setHeldListOpen] = useState(false)
  const [heldBusyId, setHeldBusyId] = useState<string | null>(null)
  const [pendingHeldOpen, setPendingHeldOpen] = useState<HeldSale | null>(null)
  const [cancelOpenHeldConfirm, setCancelOpenHeldConfirm] = useState(false)
  const [preferredPayment, setPreferredPayment] = useState<{ method: SaleTenderMethod; nonce: number }>({
    method: 'CashDrawer',
    nonce: 0,
  })
  const [adjustingLine, setAdjustingLine] = useState<CartLine | null>(null)
  const [alternativesSource, setAlternativesSource] = useState<PosAlternativesSource | null>(null)
  const receiptSettings = useReceiptPrintConfig()
  const heldSalesQuery = useHeldSales()
  const createHeldSale = useCreateHeldSale()
  const updateHeldSale = useUpdateHeldSale()
  const cancelHeldSale = useCancelHeldSale()

  // Customer search and receivables state
  const [customerQueryText] = useState('')
  const customersList = useCustomers({
    page: 1,
    pageSize: 50,
    search: customerQueryText,
  })

  // Cache customer entities by ID so when an option is selected from Combobox we have full Customer object
  const [customersMap, setCustomersMap] = useState<Map<string, Customer>>(new Map())

  useEffect(() => {
    if (customersList.data?.items) {
      setCustomersMap((prev) => {
        const next = new Map(prev)
        for (const item of customersList.data!.items) {
          next.set(item.id, item)
        }
        return next
      })
    }
  }, [customersList.data?.items])

  const handleCustomerAsyncSearch = useCallback(async (query: string): Promise<ComboboxOption[]> => {
    try {
      const res = await customersApi.list({ page: 1, pageSize: 50, search: query.trim() })
      setCustomersMap((prev) => {
        const next = new Map(prev)
        for (const item of res.items ?? []) {
          next.set(item.id, item)
        }
        return next
      })
      return (res.items ?? []).map((c) => ({
        value: c.id,
        label: `${c.nameAr} (${c.code})`,
        description: `كود: ${c.code}${c.phone ? ` · هاتف: ${c.phone}` : ''}`,
        badge: c.creditEligible ? 'مؤهل للآجل' : 'نقدي فقط',
      }))
    } catch {
      return []
    }
  }, [])

  const customerOptions = useMemo(() => {
    const items = customersList.data?.items ?? []
    const list: ComboboxOption[] = items.map((c) => ({
      value: c.id,
      label: `${c.nameAr} (${c.code})`,
      description: `كود: ${c.code}${c.phone ? ` · هاتف: ${c.phone}` : ''}`,
      badge: c.creditEligible ? 'مؤهل للآجل' : 'نقدي فقط',
    }))
    if (customer && !list.some((o) => o.value === customer.id)) {
      list.unshift({
        value: customer.id,
        label: `${customer.nameAr} (${customer.code})`,
        description: `كود: ${customer.code}${customer.phone ? ` · هاتف: ${customer.phone}` : ''}`,
        badge: customer.creditEligible ? 'مؤهل للآجل' : 'نقدي فقط',
      })
    }
    return list
  }, [customersList.data?.items, customer])

  const handleSelectCustomer = useCallback(
    async (customerId: string | null) => {
      if (!customerId) {
        setCustomer(undefined)
        // No customer = cash in the drawer by default.
        setPreferredPayment((current) => ({ method: 'CashDrawer', nonce: current.nonce + 1 }))
        resetIdempotencyKey()
        setCheckoutState({ stage: 'EditableCart' })
        return
      }
      let selected = customersMap.get(customerId)
      if (!selected) {
        try {
          selected = await customersApi.get(customerId)
          setCustomersMap((prev) => new Map(prev).set(selected!.id, selected!))
        } catch {
          return
        }
      }
      if (selected) {
        setCustomer(selected)
        // Choosing a customer almost always means a credit sale; the
        // employee can still switch back to cash for monthly history.
        setPreferredPayment((current) => ({ method: 'Credit', nonce: current.nonce + 1 }))
        resetIdempotencyKey()
        setCheckoutState({ stage: 'EditableCart' })
      }
    },
    [customersMap]
  )

  // The balance endpoint is authoritative for عليه/له; never infer it from
  // one page of receivables (that hid customer credit/deposits).
  const customerBalanceQuery = useCustomerBalance(customer?.id)

  // State machine
  const [checkoutState, setCheckoutState] = useState<PosCheckoutStage>({ stage: 'EditableCart' })
  const idempotencyKey = useRef<string>(crypto.randomUUID())
  const isCheckoutLocked = checkoutState.stage === 'CheckoutInProgress' || checkoutState.stage === 'RecoveryInProgress' || checkoutState.stage === 'UnknownNetworkResult'

  // Recover in-flight checkout from sessionStorage on mount
  useEffect(() => {
    try {
      const stored = sessionStorage.getItem(STORAGE_IN_FLIGHT_KEY)
      if (stored) {
        const parsed = JSON.parse(stored) as { storeLocationId: string; recoveryKey: string }
        if (parsed?.storeLocationId && parsed?.recoveryKey) {
          idempotencyKey.current = parsed.recoveryKey
          setCheckoutState({
            stage: 'UnknownNetworkResult',
            recoveryKey: parsed.recoveryKey,
            message: 'تم رصد عملية بيع غير مؤكدة بعد إعادة تحميل الصفحة. جاري التحقق من النتيجة الأصلية من الخادم.',
          })
          void salesApi.recoveryStatus(parsed.recoveryKey, parsed.storeLocationId).then((result) => {
            if (result.status === 'POSTED' && result.sale) {
              sessionStorage.removeItem(STORAGE_IN_FLIGHT_KEY)
              setLastSale(result.sale)
              setSuccessMessage(`اتأكد حفظ فاتورة البيع رقم ${result.sale.documentNumber}.`)
              setCheckoutState({ stage: 'EditableCart' })
            } else if (result.status === 'REJECTED' || result.status === 'ABANDONED') {
              sessionStorage.removeItem(STORAGE_IN_FLIGHT_KEY)
              setCheckoutState({ stage: 'KnownRejection', error: result.message })
            } else {
              setCheckoutState({ stage: 'UnknownNetworkResult', recoveryKey: parsed.recoveryKey, message: result.message })
            }
          }).catch(() => {
            setCheckoutState({ stage: 'UnknownNetworkResult', recoveryKey: parsed.recoveryKey, message: 'تعذر التحقق من النتيجة الآن. العملية ما زالت مقفولة حتى يتوفر اتصال بالخادم.' })
          })
        }
      }
    } catch {
      // Ignore corrupted sessionStorage
    }
  }, [])

  const storeId = context.data?.storeLocationId ?? ''
  const canResolveRecovery = user.data?.permissions.includes('sales.recovery.resolve') ?? false

  const subtotalText = useMemo(() => sumExact(cart.map(cartLineGrossText)), [cart])
  const lineDiscountTotalText = useMemo(() => sumExact(cart.map(cartLineDiscountAmount)), [cart])
  const invoiceBaseText = useMemo(() => subtractExact(subtotalText, lineDiscountTotalText), [subtotalText, lineDiscountTotalText])
  const canDiscount = user.data?.permissions.includes('sales.discount.standard') ?? false
  const invoiceDiscountAmountText = useMemo(() => {
    if (!invoiceDiscountKind || !invoiceDiscountValueText.trim()) return '0'
    try {
      return invoiceDiscountKind === 'Fixed' ? invoiceDiscountValueText.trim() : percentageExact(invoiceBaseText, invoiceDiscountValueText.trim())
    } catch {
      return '0'
    }
  }, [invoiceDiscountKind, invoiceDiscountValueText, invoiceBaseText])
  const additionalChargesTotalText = useMemo(
    () => sumExact(additionalCharges.map((charge) => isExactDecimalText(charge.amountText) ? charge.amountText.trim() : '0')),
    [additionalCharges],
  )
  const totalText = useMemo(
    () => addExact(subtractExact(invoiceBaseText, invoiceDiscountAmountText), additionalChargesTotalText),
    [invoiceBaseText, invoiceDiscountAmountText, additionalChargesTotalText],
  )
  const discountLimits = useMemo(() => extractDiscountLimits(user.data), [user.data])
  const invoiceDiscountLimitError = discountLimitMessage(invoiceDiscountKind, invoiceDiscountValueText, discountLimits)
  const customerBalanceAfterText = customerBalanceQuery.data
    ? customerBalanceAfterInvoice(customerBalanceQuery.data.signedOwedText, allocations)
    : undefined

  const totalPiecesCount = useMemo(() => {
    return sumExact(cart.map((line) => line.quantityText || '0'))
  }, [cart])

  const resetIdempotencyKey = () => {
    idempotencyKey.current = crypto.randomUUID()
  }

  const updateCart = (updater: (lines: CartLine[]) => CartLine[]) => {
    if (isCheckoutLocked) {
      return
    }
    setCart(updater)
    setSuccessMessage(undefined)
    setLastSale(null)
    resetIdempotencyKey()
    if (checkoutState.stage !== 'EditableCart') {
      setCheckoutState({ stage: 'EditableCart' })
    }
  }

  const addProduct = useCallback(
    (item: PosProductSearchResponse) => {
      if (item.stock.item.stockStatus.toUpperCase() !== 'AVAILABLE') {
        setScannerError('الصنف موجود لكن رصيده غير جاهز للبيع أو غير مثبت. شوف البدائل الموثقة المتاحة.')
        setAlternativesSource({ productId: item.product.id, productNameAr: item.product.nameAr, mode: 'add' })
        return false
      }
      if (item.prices.length === 0) {
        setScannerError('الصنف موجود لكن لا يوجد له سعر بيع معتمد. شوف البدائل الموثقة المتاحة.')
        setAlternativesSource({ productId: item.product.id, productNameAr: item.product.nameAr, mode: 'add' })
        return false
      }
      const selectedPrice = item.prices.length === 1 ? item.prices[0] : undefined
      const selectedStock =
        item.stock.item.stockIdentityId ??
        ((item.stock.positions?.length ?? 0) === 1 ? item.stock.positions![0].id : null)

      const key = `${item.product.id}:${selectedPrice?.id ?? 'default'}:${selectedStock ?? 'default'}`
      // Resolve the current cart line inside the functional state update.
      // Rapid scanner events can overlap before React renders the first
      // addition; a render-time cart lookup would create duplicate lines.
      updateCart((lines) => {
        const existing = lines.find((line) => line.key === key)
        if (existing) {
          return lines.map((line) =>
            line.key === key ? { ...line, quantityText: addExact(line.quantityText, '1') } : line
          )
        }
        return [
          ...lines,
          {
            key,
            item,
            quantityText: '1',
            priceId: selectedPrice?.id ?? null,
            unitDefinitionId: selectedPrice?.unitDefinitionId ?? null,
            stockIdentityId: selectedStock,
          },
        ]
      })
      setScannerError(undefined)
      return true
    },
    [updateCart]
  )

  const scan = async (value: string) => {
    if (!storeId) return false
    setScannerError(undefined)
    try {
      const resolution = await resolve.mutateAsync({ value })
      if (resolution.outcome === 'AMBIGUOUS_MATCHES') {
        setScannerError('الباركود مرتبط بأكثر من صنف. اختر الصنف المطلوب من نافذة البحث.')
        setSearchOpen(true)
        return false
      }
      if (resolution.outcome !== 'SINGLE_MATCH' || resolution.matches.length === 0) {
        setScannerError(`لم يتم العثور على صنف بالباركود: ${value}`)
        return false
      }

      // Direct exact lookup by ProductId without 50-limit search guesswork
      const targetProductId = resolution.matches[0].productId
      const page = await salesApi.products({
        storeLocationId: storeId,
        productId: targetProductId,
        page: 1,
        pageSize: 1,
      })

      const item = page.items.find((c) => c.product.id === targetProductId) ?? page.items[0]
      if (item) {
        return addProduct(item)
      } else {
        setScannerError('الصنف غير مسجل في هذا المخزن أو لا توجد أسعار بيع معتمدة.')
        return false
      }
    } catch {
      setScannerError('حدث خطأ أثناء فحص الباركود في الخادم.')
      return false
    }
  }

  const handleNewSale = () => {
    setCart([])
    setCustomer(undefined)
    setPreferredPayment((current) => ({ method: 'CashDrawer', nonce: current.nonce + 1 }))
    setNotes('')
    setInvoiceDiscountKind('')
    setInvoiceDiscountValueText('')
    setInvoiceDiscountReason('')
    setAdditionalCharges([])
    setHeldSaleId(null)
    setAllocations([])
    setCashReceivedText(null)
    setScannerError(undefined)
    resetIdempotencyKey()
    setCheckoutState({ stage: 'EditableCart' })
    sessionStorage.removeItem(STORAGE_IN_FLIGHT_KEY)
  }

  const printSaleBestEffort = useCallback((sale: SaleCheckoutResponse): boolean => {
    const printed = printSaleReceipt(sale)
    void salesApi.printAttempt(
      sale.id,
      printed ? 'PRINT_REQUESTED' : 'PRINT_UNAVAILABLE',
      `pos:${crypto.randomUUID()}`,
    ).catch(() => undefined)
    return printed
  }, [])

  const handleCheckoutSuccess = useCallback((
    result: SaleCheckoutResponse,
    printIntent: 'auto' | 'print' | 'none' = 'auto',
  ) => {
    sessionStorage.removeItem(STORAGE_IN_FLIGHT_KEY)
    setLastSale(result)
    const snapshot = parseReceiptSnapshot(result.receiptSnapshotJson)
    const shouldPrint = printIntent === 'print'
      || (printIntent === 'auto' && (result.printSalesInvoices ?? snapshot.printSalesInvoices ?? receiptSettings.data?.printSalesInvoices ?? false))
    let printNote = ''
    if (shouldPrint) {
      // Printing happens only after the sale is saved, and a disconnected
      // printer/browser failure never turns the saved sale into an error.
      printNote = printSaleBestEffort(result)
        ? ' واتفتح أمر الطباعة.'
        : ' الطباعة ما فتحتش، بس الفاتورة اتحفظت عادي وتقدر تطبعها من زرار الطباعة.'
    }
    const profitText = saleProfitText(result)
    setSuccessMessage(
      `اتحفظت فاتورة البيع رقم ${result.documentNumber} بإجمالي ${result.totalText} ج.م.${profitText ? ` ربح الفاتورة ${profitText} ج.م.` : ''}${printNote}`,
    )
    setScannerError(undefined)
    // Ready for the next customer immediately; no mandatory receipt modal.
    handleNewSale()
  }, [printSaleBestEffort, receiptSettings.data?.printSalesInvoices])

  const currentPaymentMethod = (): SaleTenderMethod => allocations[0]?.method ?? 'CashDrawer'

  const buildHeldSaleRequest = (): HeldSaleRequest | undefined => {
    if (!storeId || cart.length === 0) return undefined
    const missingUnit = cart.find((line) => !line.unitDefinitionId)
    if (missingUnit) {
      setScannerError(`اختار وحدة الصنف ${missingUnit.item.product.nameAr} قبل تعليق الفاتورة.`)
      return undefined
    }
    const invalidCharge = additionalCharges.find(
      (charge) => !charge.description.trim() || !isExactDecimalText(charge.amountText) || compareExact(charge.amountText, '0') <= 0,
    )
    if (invalidCharge) {
      setScannerError('راجع الرسوم الإضافية: كل رسم لازم له وصف وقيمة أكبر من صفر.')
      return undefined
    }
    if (invoiceDiscountLimitError) {
      setScannerError(invoiceDiscountLimitError)
      return undefined
    }
    return {
      storeLocationId: storeId,
      customerId: customer?.id ?? null,
      paymentMethod: currentPaymentMethod(),
      notes: notes.trim() || null,
      invoiceDiscountKind: invoiceDiscountKind || null,
      invoiceDiscountValueText: invoiceDiscountKind ? invoiceDiscountValueText.trim() || null : null,
      invoiceDiscountReason: invoiceDiscountKind ? invoiceDiscountReason.trim() || null : null,
      additionalCharges: additionalCharges.map((charge) => ({
        description: charge.description.trim(),
        amountText: charge.amountText.trim(),
      })),
      allocations: allocations.length > 0
        ? allocations.map((allocation) => ({
            ...allocation,
            accountId: allocation.method === 'CashDrawer' || allocation.method === 'Credit' ? null : allocation.accountId,
          }))
        : undefined,
      idempotencyKey: crypto.randomUUID(),
      lines: cart.map((line) => {
        const price = line.item.prices.find((candidate) => candidate.id === line.priceId)
        return {
          productId: line.item.product.id,
          catalogProductId: line.item.product.id,
          productNameAr: line.item.product.nameAr,
          productNameArSnapshot: line.item.product.nameAr,
          unitDefinitionId: line.unitDefinitionId!,
          unitNameAr: price?.unitNameAr,
          unitNameArSnapshot: price?.unitNameAr,
          quantityText: line.quantityText,
          unitPriceText: line.priceOverrideText?.trim() || price?.priceText || null,
          stockIdentityId: line.stockIdentityId,
          priceId: line.priceId,
          discountKind: line.discountKind ?? null,
          discountValueText: line.discountKind ? line.discountValueText?.trim() || null : null,
          discountReason: line.discountKind ? line.discountReason?.trim() || null : null,
          priceOverrideText: line.priceOverrideText?.trim() || null,
          priceOverrideReason: line.priceOverrideText?.trim() ? line.priceOverrideReason?.trim() || null : null,
        }
      }),
    }
  }

  const holdInvoice = async () => {
    if (isCheckoutLocked) return
    const request = buildHeldSaleRequest()
    if (!request) return
    setHeldBusyId(heldSaleId ?? 'new')
    try {
      if (heldSaleId) {
        await updateHeldSale.mutateAsync({ id: heldSaleId, request })
        setLastSale(null)
        setSuccessMessage('اتحفظت تعديلات الفاتورة المعلقة. لسه مفيش بيع ولا خصم مخزون لحد ما تدوس حفظ.')
      } else {
        await createHeldSale.mutateAsync(request)
        setLastSale(null)
        setSuccessMessage('اتعلقت فاتورة البيع. هتلاقيها في «الفواتير المعلقة» وتقدر تفتحها وتكمّلها أو تلغيها.')
        handleNewSale()
      }
      setScannerError(undefined)
    } catch (err) {
      setScannerError(err instanceof ApiError ? err.message : 'تعذر تعليق الفاتورة. السلة زي ما هي، جرّب تاني.')
    } finally {
      setHeldBusyId(null)
    }
  }

  const openHeldSale = async (summary: HeldSale, forceReplaceCart = false) => {
    if (isCheckoutLocked) return
    if (!forceReplaceCart && cart.length > 0 && heldSaleId !== summary.id) {
      setPendingHeldOpen(summary)
      return
    }
    setHeldBusyId(summary.id)
    try {
      const held = await salesApi.heldSale(summary.id)
      const hydrated: CartLine[] = []
      for (const line of held.lines) {
        const page = await salesApi.products({
          storeLocationId: held.storeLocationId || storeId,
          productId: line.productId,
          page: 1,
          pageSize: 1,
        })
        const item = page.items.find((candidate) => candidate.product.id === line.productId) ?? page.items[0]
        if (!item) throw new Error(`الصنف ${line.productNameAr} مش متاح دلوقتي في مخزن البيع.`)
        const price = item.prices.find((candidate) => candidate.id === line.priceId)
          ?? item.prices.find((candidate) => candidate.unitDefinitionId === line.unitDefinitionId)
          ?? (item.prices.length === 1 ? item.prices[0] : undefined)
        const positions = item.stock.positions ?? []
        const stockIdentityId = line.stockIdentityId && positions.some((position) => position.id === line.stockIdentityId)
          ? line.stockIdentityId
          : item.stock.item.stockIdentityId ?? (positions.length === 1 ? positions[0].id : null)
        hydrated.push({
          key: `${line.productId}:${price?.id ?? line.unitDefinitionId}:${stockIdentityId ?? 'held'}:${hydrated.length}`,
          item,
          quantityText: line.quantityText,
          priceId: price?.id ?? line.priceId ?? null,
          unitDefinitionId: price?.unitDefinitionId ?? line.unitDefinitionId,
          stockIdentityId,
          discountKind: line.discountKind ?? undefined,
          discountValueText: line.discountValueText ?? undefined,
          discountReason: line.discountReason ?? undefined,
          priceOverrideText: line.priceOverrideText ?? undefined,
          priceOverrideReason: line.priceOverrideReason ?? undefined,
        })
      }
      let heldCustomer: Customer | undefined
      if (held.customerId) {
        heldCustomer = customersMap.get(held.customerId) ?? await customersApi.get(held.customerId)
      }
      setCart(hydrated)
      setCustomer(heldCustomer)
      setPreferredPayment((current) => ({ method: held.paymentMethod, nonce: current.nonce + 1 }))
      setNotes(held.notes ?? '')
      setInvoiceDiscountKind(held.invoiceDiscountKind ?? '')
      setInvoiceDiscountValueText(held.invoiceDiscountValueText ?? '')
      setInvoiceDiscountReason(held.invoiceDiscountReason ?? '')
      setAdditionalCharges(held.additionalCharges)
      setHeldSaleId(held.id)
      setHeldListOpen(false)
      setPendingHeldOpen(null)
      setLastSale(null)
      setSuccessMessage('اتفتحت الفاتورة المعلقة. عدّل عليها وبعدين دوس «حفظ» للإكمال، أو «حفظ تعديلات المعلقة» لو لسه هتستنى.')
      setScannerError(undefined)
      resetIdempotencyKey()
      setCheckoutState({ stage: 'EditableCart' })
    } catch (err) {
      setScannerError(err instanceof ApiError ? err.message : err instanceof Error ? err.message : 'تعذر فتح الفاتورة المعلقة.')
    } finally {
      setHeldBusyId(null)
    }
  }

  const cancelHeld = async (held: Pick<HeldSale, 'id'>) => {
    setHeldBusyId(held.id)
    try {
      await cancelHeldSale.mutateAsync(held.id)
      if (heldSaleId === held.id) handleNewSale()
      setLastSale(null)
      setSuccessMessage('اتلغت الفاتورة المعلقة واتسجل الإلغاء.')
      setScannerError(undefined)
    } catch (err) {
      setScannerError(err instanceof ApiError ? err.message : 'تعذر إلغاء الفاتورة المعلقة.')
    } finally {
      setHeldBusyId(null)
    }
  }

  const executeCheckout = async (
    requestToSubmit: CheckoutRequest,
    printIntent: 'auto' | 'print' | 'none' = 'auto',
    heldUpdateRequest?: HeldSaleRequest,
  ) => {
    setCheckoutState({ stage: 'CheckoutInProgress', request: requestToSubmit })
    sessionStorage.setItem(
      STORAGE_IN_FLIGHT_KEY,
      JSON.stringify({ storeLocationId: requestToSubmit.storeLocationId, recoveryKey: requestToSubmit.idempotencyKey })
    )

    try {
      // Complete reads lines/charges/discount from the held invoice, so save
      // the employee's edits first (PUT), then complete with payment only.
      if (requestToSubmit.heldSaleId && heldUpdateRequest) {
        await updateHeldSale.mutateAsync({ id: requestToSubmit.heldSaleId, request: heldUpdateRequest })
      }
      const prepared = await salesApi.prepareRecoveryAttempt(requestToSubmit)
      if (prepared.status === 'POSTED' && prepared.sale) {
        handleCheckoutSuccess(prepared.sale, printIntent)
        return
      }
      const result = requestToSubmit.heldSaleId
        ? await salesApi.completeHeldSale(requestToSubmit.heldSaleId, {
            idempotencyKey: requestToSubmit.idempotencyKey,
            customerId: requestToSubmit.customerId,
            notes: requestToSubmit.notes,
            cashReceivedText: requestToSubmit.cashReceivedText,
            allocations: requestToSubmit.allocations,
          })
        : await checkout.mutateAsync(requestToSubmit)
      handleCheckoutSuccess(result, printIntent)
    } catch (err) {
      if (err instanceof ApiError && err.status >= 400 && err.status < 500) {
        // Business rejection (e.g. out of stock, credit limit exceeded)
        sessionStorage.removeItem(STORAGE_IN_FLIGHT_KEY)
        setCheckoutState({ stage: 'KnownRejection', error: err.message })
        setScannerError(err.message)
      } else {
        // Network drop or 5xx server error: keep in-flight for recovery
        setCheckoutState({
          stage: 'UnknownNetworkResult',
          recoveryKey: requestToSubmit.idempotencyKey,
          request: requestToSubmit,
          message: 'انقطع الاتصال بالخادم أثناء اعتماد الفاتورة. لم يتم إلغاء السلة. اضغط أدناه للتحقق من استكمال العملية بأمان.',
        })
      }
    }
  }

  const checkoutNow = async (printIntent: 'auto' | 'print' = 'auto') => {
    if (!storeId || cart.length === 0) return
    if (isCheckoutLocked) {
      return
    }

    // Validation
    const invalidLine = cart.find(
      (line) =>
        !line.priceId ||
        !line.unitDefinitionId ||
        !line.stockIdentityId ||
        !line.quantityText.trim() ||
        line.quantityText.startsWith('-') ||
        compareExact(line.quantityText, '0') <= 0
    )

    if (invalidLine) {
      setScannerError('راجع الوحدة والسعر ورصيد المخزون وتأكد أن الكمية موجبة لكل صنف قبل التأكيد.')
      return
    }

    if (!isAllocationsValid) {
      setScannerError('توزيع السداد غير متطابق مع إجمالي الفاتورة أو تنقصه بيانات الحساب.')
      return
    }
    if (invoiceDiscountKind && (!canDiscount || !invoiceDiscountValueText.trim())) {
      setScannerError('لازم تدخل قيمة الخصم قبل حفظ الفاتورة.')
      return
    }
    if (invoiceDiscountLimitError) {
      setScannerError(invoiceDiscountLimitError)
      return
    }
    const invalidCharge = additionalCharges.find(
      (charge) => !charge.description.trim() || !isExactDecimalText(charge.amountText) || compareExact(charge.amountText, '0') <= 0,
    )
    if (invalidCharge) {
      setScannerError('راجع الرسوم الإضافية: كل رسم لازم له وصف وقيمة أكبر من صفر، زي حقنة أو خدمة.')
      return
    }
    if (compareExact(totalText, '0') < 0) {
      setScannerError('الخصم أكبر من قيمة الأصناف والرسوم. قلّل الخصم قبل الحفظ.')
      return
    }

    const request: CheckoutRequest = {
      storeLocationId: storeId,
      customerId: customer?.id ?? null,
      idempotencyKey: idempotencyKey.current,
      notes: notes.trim() || null,
      cashReceivedText,
      invoiceDiscountKind: invoiceDiscountKind || null,
      invoiceDiscountValueText: invoiceDiscountKind ? invoiceDiscountValueText.trim() : null,
      invoiceDiscountReason: invoiceDiscountKind ? invoiceDiscountReason.trim() || null : null,
      additionalCharges: additionalCharges.map((charge) => ({
        description: charge.description.trim(),
        amountText: charge.amountText.trim(),
      })),
      heldSaleId,
      lines: cart.map((line) => ({
        productId: line.item.product.id,
        unitDefinitionId: line.unitDefinitionId!,
        quantityText: line.quantityText,
        stockIdentityId: line.stockIdentityId,
        priceId: line.priceId,
        discountKind: line.discountKind ?? null,
        discountValueText: line.discountKind ? line.discountValueText?.trim() || null : null,
        discountReason: line.discountKind ? line.discountReason?.trim() || null : null,
        priceOverrideText: line.priceOverrideText?.trim() || null,
        priceOverrideReason: line.priceOverrideText?.trim() ? line.priceOverrideReason?.trim() || null : null,
      })),
      allocations:
        allocations.length > 0
          ? allocations.map((a) => ({
              ...a,
              accountId: a.method === 'CashDrawer' || a.method === 'Credit' ? null : a.accountId,
            }))
          : undefined,
    }

    const heldUpdateRequest = heldSaleId ? buildHeldSaleRequest() : undefined
    if (heldSaleId && !heldUpdateRequest) return
    await executeCheckout(request, printIntent, heldUpdateRequest)
  }

  // The F9 listener is installed by a passive effect. Keep its checkout target
  // current so a payment-mode change followed immediately by F9 cannot submit
  // the preceding render's tender allocations.
  const checkoutNowRef = useRef(checkoutNow)
  checkoutNowRef.current = checkoutNow

  const handleRecover = async () => {
    if (checkoutState.stage !== 'UnknownNetworkResult') return
    const { request, recoveryKey } = checkoutState
    setCheckoutState({ stage: 'RecoveryInProgress', recoveryKey, request })

    try {
      if (!request) {
        const result = await salesApi.recoveryStatus(recoveryKey, storeId)
        if (result.status === 'POSTED' && result.sale) {
          handleCheckoutSuccess(result.sale, 'none')
        } else if (result.status === 'REJECTED' || result.status === 'ABANDONED') {
          sessionStorage.removeItem(STORAGE_IN_FLIGHT_KEY)
          setCheckoutState({ stage: 'KnownRejection', error: result.message })
        } else {
          setCheckoutState({ stage: 'UnknownNetworkResult', recoveryKey, message: result.message })
        }
        return
      }
      const result = request.heldSaleId
        ? await salesApi.completeHeldSale(request.heldSaleId, {
            idempotencyKey: request.idempotencyKey,
            customerId: request.customerId,
            notes: request.notes,
            cashReceivedText: request.cashReceivedText,
            allocations: request.allocations,
          })
        : await checkout.mutateAsync(request)
      handleCheckoutSuccess(result, 'none')
    } catch (err) {
      if (err instanceof ApiError && err.status >= 400 && err.status < 500) {
        sessionStorage.removeItem(STORAGE_IN_FLIGHT_KEY)
        setCheckoutState({ stage: 'KnownRejection', error: err.message })
        setScannerError(err.message)
      } else {
        setCheckoutState({
          stage: 'UnknownNetworkResult',
          recoveryKey,
          request,
          message: 'ما زال الاتصال بالخادم غير متاح. أعد المحاولة عند استقرار الشبكة.',
        })
      }
    }
  }

  const resolveUnknownAttempt = async () => {
    if (checkoutState.stage !== 'UnknownNetworkResult' || !canResolveRecovery) return
    try {
      const result = await salesApi.resolveRecovery(checkoutState.recoveryKey, storeId, 'مراجعة مشغل مصرح بها بعد انتهاء مهلة الاستعادة')
      if (result.status === 'POSTED' && result.sale) {
        handleCheckoutSuccess(result.sale, 'none')
      } else if (result.status === 'ABANDONED') {
        sessionStorage.removeItem(STORAGE_IN_FLIGHT_KEY)
        setCheckoutState({ stage: 'KnownRejection', error: result.message })
        setScannerError(result.message)
      }
    } catch (err) {
      setScannerError(err instanceof ApiError ? err.message : 'تعذر تحرير محاولة البيع. ما زالت الشاشة مقفولة بأمان.')
    }
  }

  // Global F9 keyboard shortcut for 1-click checkout
  useEffect(() => {
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'F9' || (event.ctrlKey && event.key === 'Enter')) {
        event.preventDefault()
        if (document.querySelector('[role="dialog"]')) return
        void checkoutNowRef.current()
      }
    }
    window.addEventListener('keydown', onKeyDown)
    return () => window.removeEventListener('keydown', onKeyDown)
  }, [])

  const handlePaymentChange = useCallback((
    newAllocations: SaleSettlementAllocation[],
    isValid: boolean,
    receivedText?: string | null,
  ) => {
    setAllocations(newAllocations)
    setIsAllocationsValid(isValid)
    setCashReceivedText(receivedText ?? null)
  }, [])

  const columns: ColumnDef<CartLine>[] = [
    {
      id: 'product',
      header: 'الصنف',
      cell: ({ row }) => (
        <div>
          <p className="font-bold text-slate-900 dark:text-slate-100">{row.item.product.nameAr}</p>
          <p className="text-xs text-muted-foreground">
            {row.item.product.primaryIdentifier ? (
              <BidiText>{row.item.product.primaryIdentifier}</BidiText>
            ) : (
              'بدون باركود'
            )}
          </p>
        </div>
      ),
    },
    {
      id: 'unit',
      header: 'الوحدة والسعر',
      width: '190px',
      cell: ({ row }) => (
        <Combobox
          value={row.priceId}
          onChange={(value) =>
            updateCart((lines) =>
              lines.map((line) => {
                if (line.key !== row.key) return line
                const price = line.item.prices.find((p) => p.id === value)
                return {
                  ...line,
                  priceId: value,
                  unitDefinitionId: price?.unitDefinitionId ?? null,
                }
              })
            )
          }
          options={row.item.prices.map((price) => ({
            value: price.id,
            label: `${price.unitNameAr} — ${price.priceText} ج.م`,
          }))}
          placeholder="اختر الوحدة والسعر"
          clearable={false}
          searchable={row.item.prices.length > 4}
          disabled={isCheckoutLocked}
        />
      ),
    },
    {
      id: 'quantity',
      header: 'الكمية',
      cell: ({ row }) => (
        <div className="flex items-center gap-1">
          <Button
            type="button"
            variant="outline"
            size="sm"
            className="size-8 p-0"
            onClick={() => {
              if (compareExact(row.quantityText, '1') <= 0) return
              updateCart((lines) =>
                lines.map((line) =>
                  line.key === row.key ? { ...line, quantityText: addExact(line.quantityText, '-1') } : line
                )
              )
            }}
            disabled={compareExact(row.quantityText, '1') <= 0 || isCheckoutLocked}
            aria-label="تقليل الكمية"
          >
            <Minus className="size-3.5" />
          </Button>

          <Input
            className="w-20 text-center font-bold font-mono text-sm"
            value={row.quantityText}
            onChange={(e) => {
              const val = e.target.value
              updateCart((lines) =>
                lines.map((line) => (line.key === row.key ? { ...line, quantityText: val } : line))
              )
            }}
            inputMode="decimal"
            disabled={isCheckoutLocked}
          />

          <Button
            type="button"
            variant="outline"
            size="sm"
            className="size-8 p-0"
            onClick={() =>
              updateCart((lines) =>
                lines.map((line) =>
                  line.key === row.key ? { ...line, quantityText: addExact(line.quantityText, '1') } : line
                )
              )
            }
            disabled={isCheckoutLocked}
            aria-label="زيادة الكمية"
          >
            <Plus className="size-3.5" />
          </Button>
        </div>
      ),
    },
    {
      id: 'stock',
      header: 'دفعة / مخزون البيع',
      width: '190px',
      cell: ({ row }) => {
        const positions = row.item.stock.positions ?? []
        if (positions.length > 1) {
          return (
            <Combobox
              value={row.stockIdentityId}
              onChange={(value) =>
                updateCart((lines) =>
                  lines.map((line) => (line.key === row.key ? { ...line, stockIdentityId: value } : line))
                )
              }
              options={positions.filter((stock) => stock.stockStatus.toUpperCase() === 'AVAILABLE').map((stock) => ({
                value: stock.id,
                label: stock.batchReference
                  ? `تشغيلة: ${stock.batchReference} · ${stock.quantity ?? 'غير محدد'}`
                  : `رصيد: ${stock.quantity ?? 'غير محدد'}`,
                description: stock.expiryDate ? `صلاحية: ${stock.expiryDate}` : undefined,
              }))}
              placeholder="اختر رصيد البيع"
              clearable={false}
              searchable={positions.length > 4}
              disabled={isCheckoutLocked}
            />
          )
        }
        return (
          <PackQuantityDisplay
            quantity={row.item.stock.item.quantity}
            display={row.item.stock.item.quantityDisplay}
            isUnestablished={!row.stockIdentityId}
            unestablishedMessage="اختر رصيد البيع"
          />
        )
      },
    },
    {
      id: 'subtotal',
      header: 'الإجمالي',
      align: 'end',
      cell: ({ row }) => {
        const price = row.item.prices.find((candidate) => candidate.id === row.priceId)
        return price ? (
          <MoneyDisplay value={multiplyExact(row.quantityText, price.priceText)} currency={price.currency} />
        ) : (
          <span className="text-warning text-xs font-bold">حدد السعر</span>
        )
      },
    },
    {
      id: 'remove',
      header: '',
      align: 'end',
      cell: ({ row }) => (
        <div className="flex justify-end gap-1">
        <Button type="button" variant="outline" size="sm" className="h-8 px-2 text-[11px] font-bold" onClick={() => setAlternativesSource({ productId: row.item.product.id, productNameAr: row.item.product.nameAr, mode: 'replace', replaceKey: row.key })} disabled={isCheckoutLocked}>بدائل</Button>
        <Button type="button" variant="outline" size="sm" className="size-8 p-0" onClick={() => setAdjustingLine(row)} disabled={isCheckoutLocked} aria-label="خصم أو سعر خاص للصنف">
          <Settings2 className="size-3.5" />
        </Button>
        <Button
          type="button"
          variant="ghost"
          size="sm"
          className="size-8 p-0 text-destructive hover:bg-destructive/10"
          onClick={() => updateCart((lines) => lines.filter((line) => line.key !== row.key))}
          disabled={isCheckoutLocked}
          aria-label="حذف الصنف"
        >
          <Trash2 className="size-4" />
        </Button>
        </div>
      ),
    },
  ]

  if (context.isLoading) {
    return <div className="p-8 text-sm text-muted-foreground">جاري فحص وتجهيز نقطة البيع...</div>
  }

  if (context.isError) {
    return (
      <ErrorState
        title="تعذر تجهيز شاشة البيع"
        message="راجع جلسة الدخول واتصال قاعدة البيانات ثم أعد المحاولة."
        onRetry={() => void context.refetch()}
      />
    )
  }

  // Handle Blocked POS Context
  if (context.data?.status !== 'READY' || !storeId) {
    return (
      <div className="space-y-5" dir="rtl">
        <PageHeader title="شاشة البيع (كاشير)" subtitle="الشاشة متوقفة لحين تعيين مخزن الصيدلية الأساسي." />
        <Card className="border-warning/40 bg-warning-muted/30">
          <CardContent className="flex items-start gap-3 p-6">
            <AlertTriangle className="mt-0.5 size-5 text-warning shrink-0" />
            <div>
              <h2 className="font-bold">نقطة البيع غير مهيأة</h2>
              <p className="mt-1 text-sm text-muted-foreground">{context.data?.message}</p>
              <Link className="mt-4 inline-flex text-sm font-bold text-primary underline" to="/inventory/stores">
                فتح دليل المخازن
              </Link>
            </div>
          </CardContent>
        </Card>
      </div>
    )
  }

  return (
    <div className="space-y-5" dir="rtl">
      {/* Hidden scanner capture: scanning anywhere on this screen adds the item. */}
      <GlobalBarcodeScannerCapture onScan={scan} enabled={Boolean(storeId) && !isCheckoutLocked} />
      <PageHeader
        title="شاشة البيع (كاشير)"
        subtitle={`مخزن البيع: ${context.data.storeNameAr} (${context.data.storeCode})`}
        primaryAction={{
          label: 'سجل الفواتير السابقة',
          icon: <ClipboardList className="size-4" />,
          onClick: () => {
            window.location.href = '/sales/invoices'
          },
        }}
      />

      {successMessage && (
        <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-emerald-200 bg-emerald-50 p-3.5 text-sm font-bold text-emerald-900">
          <span className="flex items-center gap-2">
            <CheckCircle2 className="size-5 shrink-0 text-emerald-600" />
            {successMessage}
          </span>
          {lastSale && (
            <span className="flex gap-2">
              <Button type="button" size="sm" variant="outline" className="gap-1.5 font-bold" onClick={() => setReceiptOpen(true)}>
                عرض الفاتورة
              </Button>
              <Button
                type="button"
                size="sm"
                variant="outline"
                className="gap-1.5 font-bold"
                onClick={() => {
                  const printed = printSaleBestEffort(lastSale)
                  if (!printed) setSuccessMessage('الفاتورة محفوظة، بس المتصفح ما قدرش يفتح الطباعة. جرّب تاني لما الطابعة تبقى جاهزة.')
                }}
              >
                <Printer className="size-3.5" />
                طباعة
              </Button>
            </span>
          )}
        </div>
      )}

      {heldSaleId && (
        <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-amber-300 bg-amber-50 p-3.5 text-sm font-bold text-amber-950">
          <span className="flex items-center gap-2">
            <PauseCircle className="size-5 shrink-0 text-amber-600" />
            دي فاتورة معلقة مفتوحة للتعديل. «حفظ» هيكمّل البيع، و«حفظ تعديلات المعلقة» هيخليها معلقة زي ما هي.
          </span>
          <Button
            type="button"
            size="sm"
            variant="outline"
            className="font-bold text-destructive hover:bg-destructive/10"
            disabled={isCheckoutLocked || heldBusyId === heldSaleId}
            onClick={() => setCancelOpenHeldConfirm(true)}
          >
            إلغاء الفاتورة المعلقة
          </Button>
        </div>
      )}

      {/* Network / Unknown Result Recovery Alert */}
      {checkoutState.stage === 'UnknownNetworkResult' && (
        <div className="rounded-xl border border-amber-300 bg-amber-50 dark:border-amber-900/60 dark:bg-amber-950/40 p-4 space-y-3">
          <div className="flex items-start gap-3">
            <AlertCircle className="size-5 text-amber-600 dark:text-amber-400 shrink-0 mt-0.5" />
            <div className="space-y-1">
              <h4 className="text-sm font-bold text-amber-900 dark:text-amber-200">
                حالة عملية البيع غير مؤكدة (Network Recovery)
              </h4>
              <p className="text-xs text-amber-800 dark:text-amber-300">
                {checkoutState.message}
              </p>
            </div>
          </div>
          <div className="flex items-center gap-3">
            <Button
              type="button"
              className="font-bold text-xs gap-1.5 bg-amber-600 hover:bg-amber-700 text-white"
              onClick={handleRecover}
            >
              <RefreshCw className="size-3.5" />
              <span>استعادة النتيجة وتأكيد الاعتماد بأمان</span>
            </Button>
            {canResolveRecovery && checkoutState.message.includes('مراجعة مصرح') && (
              <Button
                type="button"
                variant="outline"
                className="font-bold text-xs"
                onClick={() => void resolveUnknownAttempt()}
              >
                تحرير بعد المراجعة
              </Button>
            )}
          </div>
        </div>
      )}

      <div className="grid gap-5 xl:grid-cols-[minmax(0,1fr)_380px]">
        {/* Main Column: Scanner + Cart Table */}
        <div className="space-y-5">
          <Card className="shadow-xs">
            <CardHeader className="pb-3">
              <CardTitle className="flex items-center justify-between">
                <span className="flex items-center gap-2 text-base font-bold">
                  <Search className="size-4.5 text-primary" />
                  <span>مسح وإضافة الأصناف</span>
                </span>
                <span className="flex gap-2">
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    onClick={() => setHeldListOpen(true)}
                    className="text-xs font-bold gap-1.5"
                    disabled={isCheckoutLocked}
                  >
                    <PauseCircle className="size-3.5" />
                    <span>الفواتير المعلقة</span>
                    {(heldSalesQuery.data?.length ?? 0) > 0 && (
                      <Badge variant="info">{heldSalesQuery.data!.length}</Badge>
                    )}
                  </Button>
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    onClick={() => setSearchOpen(true)}
                    className="text-xs font-semibold gap-1.5"
                    disabled={isCheckoutLocked}
                  >
                    <Search className="size-3.5" />
                    <span>بحث في الدليل</span>
                  </Button>
                </span>
              </CardTitle>
            </CardHeader>
            <CardContent>
              <SalesProductCombobox
                storeLocationId={storeId}
                onSelectProduct={addProduct}
                onBarcodeSubmit={scan}
                busy={resolve.isPending}
                error={scannerError}
                autoFocus={checkoutState.stage === 'EditableCart'}
                disabled={isCheckoutLocked}
              />
              <div className="mt-3 flex flex-wrap items-center gap-2 text-xs text-muted-foreground">
                <Badge variant="info">F9 حفظ الفاتورة</Badge>
                <Badge variant="secondary">F2 الرجوع للماسح</Badge>
                <Badge variant="secondary">Ctrl + Enter</Badge>
                <span className="text-[11px]">الماسح يحتفظ بالبيانات ولا يحذف السلة عند الخطأ.</span>
              </div>
            </CardContent>
          </Card>

          <Card className="shadow-xs">
            <CardHeader className="pb-3">
              <CardTitle className="flex items-center justify-between">
                <span className="flex items-center gap-2 text-base font-bold">
                  <ShoppingCart className="size-5 text-primary" />
                  <span>سلة الأصناف</span>
                </span>
                <div className="flex items-center gap-2">
                  <Badge variant="secondary" className="font-bold">
                    {cart.length} {cart.length === 1 ? 'صنف' : 'أصناف'} ({totalPiecesCount} قطعة)
                  </Badge>
                  {cart.length > 0 && (
                    <Button
                      type="button"
                      variant="ghost"
                      size="sm"
                      className="text-xs text-destructive h-7 px-2"
                      onClick={() => updateCart(() => [])}
                      disabled={isCheckoutLocked}
                    >
                      تفريغ السلة
                    </Button>
                  )}
                </div>
              </CardTitle>
            </CardHeader>
            <CardContent className="p-0">
              {cart.length > 0 ? (
                <DataTable
                  columns={columns}
                  data={cart}
                  keyExtractor={(line) => line.key}
                  density="normal"
                  stickyHeader
                  containerClassName="min-h-[420px] max-h-[calc(100vh-310px)] overflow-y-auto rounded-none border-0 border-t border-border shadow-none"
                />
              ) : (
                <EmptyState
                  className="min-h-[420px] justify-center border-0 rounded-none"
                  icon={<ShoppingCart className="size-7 text-muted-foreground" />}
                  title="سلة البيع فارغة"
                  description="امسح باركود الصنف أو اضغط بحث في الدليل لإضافة أول صنف."
                />
              )}
            </CardContent>
          </Card>
        </div>

        {/* Sidebar Column: Customer + Tender + Final Checkout */}
        <div className="space-y-5">
          {/* Customer Selection Card */}
          <Card className="shadow-xs">
            <CardHeader className="pb-3">
              <CardTitle className="flex items-center justify-between text-base font-bold">
                <span className="flex items-center gap-2">
                  <Contact className="size-4.5 text-primary" />
                  <span>بيانات العميل</span>
                </span>
                {customer && (
                  <Button
                    type="button"
                    variant="ghost"
                    size="sm"
                    className="text-xs text-rose-600 hover:text-rose-700 hover:bg-rose-50 dark:hover:bg-rose-950/40 h-7 px-2 font-bold gap-1 cursor-pointer"
                    onClick={() => handleSelectCustomer(null)}
                    disabled={isCheckoutLocked}
                  >
                    <Trash2 className="size-3" />
                    <span>مسح</span>
                  </Button>
                )}
              </CardTitle>
            </CardHeader>
            <CardContent className="space-y-3">
              {/* Inline Searchable Combobox */}
              <div className="space-y-1.5">
                <Combobox
                  value={customer?.id ?? null}
                  onChange={handleSelectCustomer}
                  options={customerOptions}
                  asyncSearch={handleCustomerAsyncSearch}
                  isLoading={customersList.isLoading}
                  placeholder="ابحث واختر العميل (كود أو اسم أو هاتف)..."
                  searchPlaceholder="اكتب اسم العميل، الكود، أو رقم التليفون..."
                  emptyMessage="لا يوجد عميل مطابق للبحث"
                  startIcon={<Contact className="size-4 text-primary" />}
                  clearable={true}
                  disabled={isCheckoutLocked}
                  className="w-full"
                />
              </div>

              {customer ? (
                <div className="rounded-xl border border-primary/20 bg-primary-muted/15 p-3.5 space-y-3 animate-in fade-in zoom-in-95">
                  <div className="flex items-start justify-between gap-2">
                    <div className="space-y-1 min-w-0">
                      <h4 className="font-extrabold text-sm text-slate-900 dark:text-slate-100 flex items-center gap-1.5 truncate">
                        <span>{customer.nameAr}</span>
                      </h4>
                      <div className="flex flex-wrap items-center gap-2 text-xs">
                        <span className="font-mono font-bold bg-slate-100 dark:bg-slate-800 px-2 py-0.5 rounded text-slate-700 dark:text-slate-300">
                          كود: <BidiText>{customer.code}</BidiText>
                        </span>
                        {customer.phone && (
                          <span className="font-mono text-muted-foreground" dir="ltr">
                            <BidiText>{customer.phone}</BidiText>
                          </span>
                        )}
                      </div>
                    </div>
                    <Badge
                      variant={customer.creditEligible ? 'info' : 'secondary'}
                      className="text-[11px] shrink-0 font-bold"
                    >
                      {customer.creditEligible ? 'مؤهل للبيع الآجل' : 'نقدي فقط'}
                    </Badge>
                  </div>

                  {customerBalanceQuery.isLoading ? (
                    <div className="rounded-lg border border-slate-200 bg-white/70 p-2.5 flex items-center gap-2 text-xs text-muted-foreground">
                      <Loader2 className="size-4 animate-spin text-primary shrink-0" />
                      <span>جاري جلب رصيد العميل...</span>
                    </div>
                  ) : customerBalanceQuery.isError || !customerBalanceQuery.data ? (
                    <div className="rounded-xl border border-amber-200 bg-amber-50 p-3 text-xs font-bold text-amber-900">
                      مش قادرين نجيب رصيد العميل دلوقتي، فمش هنعرض صفر من عندنا.
                      <button type="button" className="ms-2 underline" onClick={() => void customerBalanceQuery.refetch()}>
                        حاول تاني
                      </button>
                    </div>
                  ) : (() => {
                    const current = customerBalanceWording(customerBalanceQuery.data.signedOwedText)
                    const after = customerBalanceAfterText
                      ? customerBalanceWording(customerBalanceAfterText)
                      : current
                    const owes = compareExact(customerBalanceQuery.data.signedOwedText, '0') > 0
                    const hasCredit = compareExact(customerBalanceQuery.data.signedOwedText, '0') < 0
                    return (
                      <div className={`rounded-xl border p-3 space-y-2 shadow-xs ${owes ? 'border-rose-200 bg-rose-50/80' : 'border-emerald-200 bg-emerald-50/80'}`}>
                        <div className="flex items-center justify-between gap-2">
                          <span className={`text-xs font-bold flex items-center gap-1.5 ${owes ? 'text-rose-800' : 'text-emerald-800'}`}>
                            {owes ? <AlertCircle className="size-4 shrink-0" /> : <CheckCircle2 className="size-4 shrink-0" />}
                            رصيد العميل دلوقتي: {current.label}
                          </span>
                          <MoneyDisplay value={current.amountText} currency="EGP" size="md" className="font-black" />
                        </div>
                        <div className="flex items-center justify-between gap-2 border-t border-current/10 pt-2 text-xs">
                          <span className="font-semibold text-slate-700">
                            بعد الفاتورة دي: {after.label}
                            {hasCredit && allocations.some((allocation) => allocation.method === 'Credit')
                              ? ' (هيتخصم من رصيده اللي له)'
                              : ''}
                          </span>
                          <MoneyDisplay value={after.amountText} currency="EGP" size="sm" className="font-extrabold" />
                        </div>
                        <p className="text-[11px] text-muted-foreground">
                          البيع اتظبط آجل تلقائيًا عشان اخترت عميل. لو هيدفع دلوقتي، غيّر طريقة الدفع لكاش أو Instapay أو Vodafone Cash والفاتورة هتفضل متسجلة باسمه.
                        </p>
                      </div>
                    )
                  })()}

                  {customer.creditEligible && customer.creditLimitText && (
                    <div className="flex items-center justify-between text-xs text-muted-foreground px-1">
                      <span>الحد الائتماني المسموح:</span>
                      <MoneyDisplay value={customer.creditLimitText} currency="EGP" size="sm" />
                    </div>
                  )}

                  <div className="flex justify-end pt-1">
                    <Button
                      type="button"
                      size="sm"
                      variant="ghost"
                      className="text-xs h-8 text-rose-600 hover:text-rose-700 hover:bg-rose-50 dark:hover:bg-rose-950/40 font-bold gap-1 cursor-pointer"
                      onClick={() => handleSelectCustomer(null)}
                      disabled={isCheckoutLocked}
                    >
                      <Trash2 className="size-3.5" />
                      <span>تغيير / مسح العميل</span>
                    </Button>
                  </div>
                </div>
              ) : (
                <p className="text-[11px] text-muted-foreground leading-relaxed">
                  من غير عميل، البيع كاش على درج النقدية. لو اخترت عميل، هيتحول آجل على طول ويظهر رصيده عليه ولا له.
                </p>
              )}
            </CardContent>
          </Card>

          {/* Payment & Settlement Panel */}
          <PaymentPanel
            storeId={storeId}
            customerId={customer?.id}
            customerName={customer?.nameAr}
            customerCreditEligible={customer?.creditEligible}
            totalText={totalText}
            onChange={handlePaymentChange}
            preferredMethod={preferredPayment}
            disabled={cart.length === 0 || isCheckoutLocked}
          />

          {/* Summary & Final Confirm Card */}
          <Card className="shadow-sm border-primary/30">
            <CardContent className="space-y-4 p-5">
              <div className="flex items-center justify-between text-xs text-muted-foreground">
                <span>إجمالي الأصناف قبل الخصم</span>
                <MoneyDisplay value={subtotalText} currency="EGP" size="sm" />
              </div>
              {canDiscount && <div className="grid gap-2 rounded-lg border border-dashed p-3">
                <label className="grid gap-1 text-xs font-semibold">
                  <span>خصم الفاتورة</span>
                  <Combobox value={invoiceDiscountKind || null} onChange={(value) => { setInvoiceDiscountKind((value as 'Fixed' | 'Percentage') ?? ''); setInvoiceDiscountValueText(''); setInvoiceDiscountReason(''); resetIdempotencyKey() }} options={[{ value: 'Fixed', label: 'خصم بالجنيه' }, { value: 'Percentage', label: 'خصم بالنسبة %' }]} placeholder="بدون خصم" clearable />
                </label>
                {invoiceDiscountKind && <>
                  <Input aria-label="قيمة خصم الفاتورة" inputMode="decimal" value={invoiceDiscountValueText} onChange={(event) => { setInvoiceDiscountValueText(event.target.value); resetIdempotencyKey() }} placeholder={invoiceDiscountKind === 'Percentage' ? 'النسبة %' : 'قيمة الخصم بالجنيه'} disabled={isCheckoutLocked} />
                  <Input aria-label="سبب خصم الفاتورة" value={invoiceDiscountReason} onChange={(event) => { setInvoiceDiscountReason(event.target.value); resetIdempotencyKey() }} placeholder="سبب الخصم (اختياري)" disabled={isCheckoutLocked} />
                  <div className="flex items-center justify-between text-xs"><span>قيمة الخصم المحسوبة</span><MoneyDisplay value={invoiceDiscountAmountText} currency="EGP" size="sm" /></div>
                  {(discountLimits.maxPercentageText || discountLimits.maxAmountText) && (
                    <p className="text-[11px] text-muted-foreground">
                      الحد المسموح لك{discountLimits.maxPercentageText ? `: ${discountLimits.maxPercentageText}%` : ''}{discountLimits.maxAmountText ? ` أو ${discountLimits.maxAmountText} ج.م` : ''}.
                    </p>
                  )}
                  {invoiceDiscountLimitError && (
                    <p className="rounded-lg border border-rose-200 bg-rose-50 p-2 text-[11px] font-bold text-rose-800">{invoiceDiscountLimitError}</p>
                  )}
                </>}
              </div>}
              {compareExact(invoiceDiscountAmountText, '0') > 0 && <div className="flex items-center justify-between text-xs font-semibold text-emerald-700"><span>خصم الفاتورة</span><MoneyDisplay value={invoiceDiscountAmountText} currency="EGP" size="sm" /> </div>}
              <div className="grid gap-2 rounded-lg border border-dashed p-3">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <span className="text-xs font-bold">رسوم إضافية</span>
                  <span className="flex gap-1.5">
                    {['حقنة', 'خدمة'].map((description) => (
                      <Button
                        key={description}
                        type="button"
                        size="sm"
                        variant="outline"
                        className="h-7 text-[11px] font-bold"
                        disabled={isCheckoutLocked}
                        onClick={() => {
                          setAdditionalCharges((current) => [...current, { description, amountText: '' }])
                          resetIdempotencyKey()
                        }}
                      >
                        <Plus className="size-3" />
                        {description}
                      </Button>
                    ))}
                    <Button
                      type="button"
                      size="sm"
                      variant="ghost"
                      className="h-7 text-[11px] font-bold"
                      disabled={isCheckoutLocked}
                      onClick={() => {
                        setAdditionalCharges((current) => [...current, { description: '', amountText: '' }])
                        resetIdempotencyKey()
                      }}
                    >
                      رسم تاني
                    </Button>
                  </span>
                </div>
                {additionalCharges.length === 0 ? (
                  <p className="text-[11px] text-muted-foreground">زي حقنة أو خدمة بـ20 أو 30 جنيه، بتتزود على إجمالي الفاتورة.</p>
                ) : additionalCharges.map((charge, index) => (
                  <div key={index} className="grid grid-cols-[1fr_110px_32px] gap-2">
                    <Input
                      aria-label={`وصف الرسم الإضافي ${index + 1}`}
                      value={charge.description}
                      onChange={(event) => {
                        setAdditionalCharges((current) => current.map((item, itemIndex) => itemIndex === index ? { ...item, description: event.target.value } : item))
                        resetIdempotencyKey()
                      }}
                      placeholder="حقنة / خدمة"
                      disabled={isCheckoutLocked}
                    />
                    <Input
                      aria-label={`قيمة الرسم الإضافي ${index + 1}`}
                      inputMode="decimal"
                      value={charge.amountText}
                      onChange={(event) => {
                        setAdditionalCharges((current) => current.map((item, itemIndex) => itemIndex === index ? { ...item, amountText: event.target.value } : item))
                        resetIdempotencyKey()
                      }}
                      placeholder="جنيه"
                      disabled={isCheckoutLocked}
                    />
                    <Button
                      type="button"
                      variant="ghost"
                      size="sm"
                      className="size-9 p-0 text-destructive"
                      aria-label="حذف الرسم الإضافي"
                      disabled={isCheckoutLocked}
                      onClick={() => {
                        setAdditionalCharges((current) => current.filter((_, itemIndex) => itemIndex !== index))
                        resetIdempotencyKey()
                      }}
                    >
                      <Trash2 className="size-4" />
                    </Button>
                  </div>
                ))}
                {compareExact(additionalChargesTotalText, '0') > 0 && (
                  <div className="flex items-center justify-between text-xs font-semibold">
                    <span>إجمالي الرسوم الإضافية</span>
                    <MoneyDisplay value={additionalChargesTotalText} currency="EGP" size="sm" />
                  </div>
                )}
              </div>
              <div className="flex items-center justify-between border-b pb-3">
                <span className="text-sm font-bold text-slate-700 dark:text-slate-300">الإجمالي النهائي</span>
                <MoneyDisplay value={totalText} currency="EGP" size="xl" />
              </div>

              <label className="block space-y-1 text-xs font-semibold">
                <span>ملاحظات الفاتورة (اختياري)</span>
                <Input
                  value={notes}
                  onChange={(e) => {
                    setNotes(e.target.value)
                    resetIdempotencyKey()
                  }}
                  placeholder="ملاحظة داخلية للكاشير"
                  disabled={isCheckoutLocked}
                />
              </label>

              <div className="grid grid-cols-2 gap-2">
                <Button
                  type="button"
                  className="h-12 text-base font-extrabold bg-primary hover:bg-primary-hover text-white shadow-md cursor-pointer"
                  onClick={() => void checkoutNow('auto')}
                  disabled={isCheckoutLocked || cart.length === 0 || !isAllocationsValid || Boolean(invoiceDiscountLimitError)}
                >
                  {checkoutState.stage === 'CheckoutInProgress' ? (
                    <span className="flex items-center gap-2">
                      <RefreshCw className="size-4 animate-spin" />
                      جاري الحفظ...
                    </span>
                  ) : (
                    <span>حفظ — F9</span>
                  )}
                </Button>
                <Button
                  type="button"
                  variant="outline"
                  className="h-12 text-base font-extrabold gap-2 cursor-pointer"
                  onClick={() => void checkoutNow('print')}
                  disabled={isCheckoutLocked || cart.length === 0 || !isAllocationsValid || Boolean(invoiceDiscountLimitError)}
                >
                  <Printer className="size-4" />
                  حفظ وطباعة
                </Button>
              </div>
              <p className="text-center text-[11px] text-muted-foreground">
                {receiptSettings.isError || receiptSettings.isLoading
                  ? '«حفظ» هيطبع تلقائيًا لو «طباعة فواتير البيع» مفعّلة في الإعدادات، و«حفظ وطباعة» هيطبع الفاتورة دي على طول.'
                  : receiptSettings.data?.printSalesInvoices
                    ? 'طباعة فواتير البيع مفعّلة من الإعدادات: «حفظ» هيطبع تلقائيًا بعد نجاح البيع.'
                    : 'طباعة فواتير البيع مش مفعّلة من الإعدادات: «حفظ» مش هيطبع، و«حفظ وطباعة» هيطبع الفاتورة دي بس.'}
              </p>
              <Button
                type="button"
                variant="secondary"
                className="h-10 w-full font-extrabold gap-2"
                onClick={() => void holdInvoice()}
                disabled={isCheckoutLocked || cart.length === 0 || heldBusyId !== null}
              >
                <PauseCircle className="size-4" />
                {heldBusyId !== null
                  ? 'جاري التعليق...'
                  : heldSaleId
                    ? 'حفظ تعديلات المعلقة'
                    : 'تعليق فاتورة البيع'}
              </Button>
            </CardContent>
          </Card>
        </div>
      </div>

      {/* Dialogs */}
      <PosProductSearchDialog
        open={searchOpen}
        storeId={storeId}
        onOpenChange={setSearchOpen}
        onSelect={addProduct}
        onRequestAlternatives={(item) => setAlternativesSource({ productId: item.product.id, productNameAr: item.product.nameAr, mode: 'add' })}
        onRequestShortage={(item, quantityText) => {
          const unit = item.prices.find(price => item.approvedPackaging?.levels.some(level => level.unit.id === price.unitDefinitionId && level.sellable))
          if (!storeId || !unit) { window.alert('الصنف محتاج وحدة بيع معتمدة قبل تسجيل النقص.'); return }
            void inventoryApi.createPosShortage({ productId: item.product.id, storeId, unitDefinitionId: unit.unitDefinitionId, requestedQuantityText: quantityText, idempotencyKey: crypto.randomUUID(), notes: 'تسجيل سريع من شاشة البيع' })
            .then(() => window.alert('اتسجل الصنف في النواقص، من غير إنشاء فاتورة أو تغيير المخزون.'))
            .catch(() => window.alert('ماقدرناش نسجل النقص. راجع الصلاحية والاتصال وحاول تاني.'))
        }}
      />

      <PosAlternativesDialog
        source={alternativesSource}
        storeId={storeId}
        onClose={() => setAlternativesSource(null)}
        onChoose={(item: PosAlternativeItem, unit: PosAlternativeUnit, source) => {
          updateCart((lines) => source.mode === 'replace' && source.replaceKey
            ? replaceCartLineWithAlternative(lines, source.replaceKey, item, unit)
            : addAlternativeToCart(lines, item, unit))
          setScannerError(undefined)
          setSuccessMessage(source.mode === 'replace' ? `اتبدل الصنف بـ ${item.product.product.nameAr} بنفس الكمية.` : `اتضاف ${item.product.product.nameAr} للسلة.`)
        }}
      />
      <ReceiptModal
        open={receiptOpen}
        sale={lastSale}
        onOpenChange={setReceiptOpen}
        onNewSale={handleNewSale}
      />
      <HeldSalesDialog
        open={heldListOpen}
        heldSales={heldSalesQuery.data ?? []}
        isLoading={heldSalesQuery.isLoading}
        error={heldSalesQuery.isError ? 'تعذر تحميل الفواتير المعلقة من الخادم.' : undefined}
        busyId={heldBusyId}
        onOpenChange={setHeldListOpen}
        onOpenHeld={(held) => void openHeldSale(held)}
        onCancelHeld={(held) => void cancelHeld(held)}
        onRetry={() => void heldSalesQuery.refetch()}
      />
      <ConfirmDialog
        open={Boolean(pendingHeldOpen)}
        onOpenChange={(open) => !open && setPendingHeldOpen(null)}
        title="تفتح الفاتورة المعلقة بدل السلة الحالية؟"
        message="السلة الحالية فيها أصناف لسه ما اتحفظتش ولا اتعلقت. لو فتحت الفاتورة المعلقة دلوقتي، السلة الحالية هتتشال من الشاشة."
        confirmLabel="افتح المعلقة"
        cancelLabel="خليك في السلة"
        variant="primary"
        onConfirm={() => {
          const held = pendingHeldOpen
          setPendingHeldOpen(null)
          if (held) void openHeldSale(held, true)
        }}
      />
      <ConfirmDialog
        open={cancelOpenHeldConfirm}
        onOpenChange={setCancelOpenHeldConfirm}
        title="إلغاء الفاتورة المعلقة؟"
        message="هتلغي الفاتورة المعلقة المفتوحة نهائيًا وده هيتسجل. مفيش مخزون أو حساب عميل هيتأثر لأن البيع لسه ما اتحفظش."
        confirmLabel="أيوه، إلغاء الفاتورة"
        cancelLabel="رجوع"
        isLoading={heldBusyId === heldSaleId}
        onConfirm={() => {
          setCancelOpenHeldConfirm(false)
          if (heldSaleId) void cancelHeld({ id: heldSaleId })
        }}
      />
      <SaleLineAdjustmentDialog
        open={Boolean(adjustingLine)}
        lineName={adjustingLine?.item.product.nameAr ?? ''}
        discountKind={adjustingLine?.discountKind ?? ''}
        discountValueText={adjustingLine?.discountValueText ?? ''}
        discountReason={adjustingLine?.discountReason ?? ''}
        priceOverrideText={adjustingLine?.priceOverrideText ?? ''}
        priceOverrideReason={adjustingLine?.priceOverrideReason ?? ''}
        canEditDiscount={canDiscount}
        canOverridePrice={user.data?.permissions.includes('sales.price.override') ?? false}
        onOpenChange={(open) => !open && setAdjustingLine(null)}
        onSave={(values) => {
          if (!adjustingLine) return
          updateCart((lines) => lines.map((line) => line.key === adjustingLine.key ? { ...line, ...values } : line))
          resetIdempotencyKey()
          setAdjustingLine(null)
        }}
      />
    </div>
  )
}
