import { formatFullDateTime } from '@/common/utils/date-formatter'
import { useMemo, useRef, useState } from 'react'
import {
  AlertCircle,
  Banknote,
  CheckCircle2,
  CreditCard,
  PackageSearch,
  RotateCcw,
  WalletCards,
} from 'lucide-react'
import { useQuery } from '@tanstack/react-query'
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
  DataTable,
  GlobalBarcodeScannerCapture,
  Input,
  MoneyDisplay,
  PageHeader,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { customersApi, type Customer } from '@/modules/customers/public'
import { useCreateSalesReturn, usePosContext, useReturnEligibility, useSales } from '../hooks/use-sales'
import { salesApi } from '../services/sales.api'
import type {
  CreateSalesReturnRequest,
  ReturnDisposition,
  ReturnEligibilityLineResponse,
  ReturnSearchInvoice,
  ReturnSearchResponse,
  ReturnUnitOption,
  SaleSummaryResponse,
  SaleTenderMethod,
} from '../types/sales.types'
import { compareExact, isExactDecimalText, sumExact } from '../utils/exact-money'
import {
  estimateReturnRefund,
  paymentMethodLabel,
  remainingInSelectedUnit,
} from '../utils/sales-workflow'

const dispositionOptions: { value: ReturnDisposition; label: string }[] = [
  { value: 'Available', label: 'صالح للبيع (يرجع على الرف)' },
  { value: 'Quarantine', label: 'حجر / فحص صيدلي' },
  { value: 'Rejected', label: 'تالف / منتهي الصلاحية' },
]

const refundMethods: { value: SaleTenderMethod; label: string; icon: typeof Banknote }[] = [
  { value: 'CashDrawer', label: 'درج النقدية', icon: Banknote },
  { value: 'InstaPay', label: 'Instapay', icon: CreditCard },
  { value: 'VodafoneCash', label: 'Vodafone Cash', icon: WalletCards },
  { value: 'Credit', label: 'على حساب العميل', icon: CreditCard },
]

type ReturnMode = 'invoice' | 'no-invoice'

export function SalesReturnsPage() {
  const posContext = usePosContext()
  const [itemSearch, setItemSearch] = useState('')
  const [searchResult, setSearchResult] = useState<ReturnSearchResponse | null>(null)
  const [searching, setSearching] = useState(false)
  const [selectedProductId, setSelectedProductId] = useState<string | null>(null)
  const [mode, setMode] = useState<ReturnMode | null>(null)
  const [selectedInvoice, setSelectedInvoice] = useState<ReturnSearchInvoice | null>(null)
  const [showRecent, setShowRecent] = useState(false)
  const [reason, setReason] = useState('مرتجع عميل')
  const [quantities, setQuantities] = useState<Record<string, string>>({})
  const [unitSelections, setUnitSelections] = useState<Record<string, string>>({})
  const [noRefund, setNoRefund] = useState<Record<string, boolean>>({})
  const [dispositions, setDispositions] = useState<Record<string, ReturnDisposition>>({})
  const [noInvoiceQuantity, setNoInvoiceQuantity] = useState('1')
  const [noInvoiceUnitId, setNoInvoiceUnitId] = useState<string | null>(null)
  const [noInvoiceDisposition, setNoInvoiceDisposition] = useState<ReturnDisposition>('Quarantine')
  const [noInvoiceCustomer, setNoInvoiceCustomer] = useState<Customer | undefined>()
  const [noInvoiceExpiry, setNoInvoiceExpiry] = useState('')
  const [customersMap, setCustomersMap] = useState<Map<string, Customer>>(new Map())
  const [refundMethod, setRefundMethod] = useState<SaleTenderMethod>('CashDrawer')
  const [refundAccountId, setRefundAccountId] = useState<string | null>(null)
  const [successMessage, setSuccessMessage] = useState<string>()
  const [errorMessage, setErrorMessage] = useState<string>()
  const searchRequestId = useRef(0)

  const recentSales = useSales({ page: 1, pageSize: 8 })
  const eligibility = useReturnEligibility(mode === 'invoice' ? selectedInvoice?.saleId : undefined)
  const createReturn = useCreateSalesReturn()

  const selectedProduct = useMemo(
    () => searchResult?.products.find((product) => product.productId === selectedProductId)
      ?? searchResult?.product
      ?? null,
    [searchResult, selectedProductId],
  )

  const matchingInvoices = useMemo(() => {
    const invoices = searchResult?.invoices ?? []
    if (!selectedProduct) return invoices
    const filtered = invoices.filter((invoice) =>
      invoice.lines.some((line) => line.productId === selectedProduct.productId))
    return filtered.length > 0 ? filtered : invoices
  }, [searchResult, selectedProduct])

  const storeLocationId = selectedInvoice?.storeLocationId
    ?? posContext.data?.storeLocationId
    ?? undefined

  const accountsQuery = useQuery({
    queryKey: ['cash-financial', 'checkout-context', storeLocationId],
    queryFn: () => salesApi.checkoutContext(storeLocationId!),
    enabled: Boolean(storeLocationId && (refundMethod === 'InstaPay' || refundMethod === 'VodafoneCash')),
  })

  const eligibleAccounts = useMemo(() => {
    if (!accountsQuery.data?.accounts) return []
    return accountsQuery.data.accounts
      .filter((account) => account.type === refundMethod)
      .map((account) => ({
        value: account.id,
        label: account.name,
        description: account.externalReferenceMasked ?? paymentMethodLabel(refundMethod),
        badge: account.isDefault ? 'افتراضي' : undefined,
      }))
  }, [accountsQuery.data?.accounts, refundMethod])

  const selectedRefundAccount = accountsQuery.data?.accounts.find(
    (account) => account.id === refundAccountId,
  )

  const searchItem = async (scannedBarcode?: string) => {
    const query = (scannedBarcode ?? itemSearch).trim()
    if (scannedBarcode) setItemSearch(scannedBarcode)
    if (!query) {
      setErrorMessage('اكتب اسم الصنف أو امسح الباركود الأول.')
      return
    }
    const requestId = ++searchRequestId.current
    setSearching(true)
    setErrorMessage(undefined)
    setSuccessMessage(undefined)
    try {
      let result = await salesApi.returnSearch(query)
      if (requestId !== searchRequestId.current) return
      if (result.invoices.length === 0 && !result.product && posContext.data?.storeLocationId) {
        // The returns search only returns past sales. For a no-invoice return
        // (pharmacy barcode label, invoice not found) still resolve the item
        // itself from the POS catalogue so the operation is not blocked.
        try {
          const page = await salesApi.products({
            storeLocationId: posContext.data.storeLocationId,
            page: 1,
            pageSize: 20,
            search: query,
          })
          const products = page.items.map((item) => ({
            productId: item.product.id,
            productNameAr: item.product.nameAr,
            primaryIdentifier: item.product.primaryIdentifier ?? null,
            units: item.prices.map((price) => ({
              unitDefinitionId: price.unitDefinitionId,
              unitNameAr: price.unitNameAr,
              unitsPerReferenceUnitText: item.approvedPackaging?.levels.find(
                (level) => level.unit.id === price.unitDefinitionId,
              )?.unitsPerReferenceUnit ?? null,
              priceText: price.priceText,
            })),
          })).filter((product) => product.units.length > 0)
          if (products.length > 0) {
            result = { product: products[0], products, invoices: [] }
          }
        } catch {
          // Keep the original empty search result and its honest message.
        }
        if (requestId !== searchRequestId.current) return
      }
      setSearchResult(result)
      setSelectedProductId(result.product?.productId ?? result.products[0]?.productId ?? null)
      setSelectedInvoice(null)
      setMode(null)
      setQuantities({})
      setUnitSelections({})
      setNoRefund({})
      const firstUnit = result.product?.units[0] ?? result.products[0]?.units[0]
      setNoInvoiceUnitId(firstUnit?.unitDefinitionId ?? null)
      if (!result.product && result.invoices.length === 0) {
        setErrorMessage('ما لقيناش صنف أو فاتورة مطابقة. راجع الباركود أو اكتب جزء من اسم الصنف.')
      } else if (result.product && result.invoices.length === 0) {
        setErrorMessage(undefined)
        setSuccessMessage('لقينا الصنف بس مفيش فاتورة بيع سابقة له في البحث. تقدر تعمل مرتجع من غير فاتورة لو متأكد إنه من عندنا.')
      }
    } catch (err) {
      if (requestId !== searchRequestId.current) return
      setSearchResult(null)
      setErrorMessage(err instanceof ApiError
        ? err.message
        : 'تعذر البحث عن الصنف في فواتير البيع. جرّب تاني.')
    } finally {
      if (requestId === searchRequestId.current) setSearching(false)
    }
  }

  const chooseInvoice = (invoice: ReturnSearchInvoice) => {
    setSelectedInvoice(invoice)
    setMode('invoice')
    setQuantities({})
    setUnitSelections({})
    setNoRefund({})
    setErrorMessage(undefined)
    setSuccessMessage(undefined)
    // Pre-fill the searched item quantity so the common return is one click.
    const matchingLine = invoice.lines.find((line) => line.productId === selectedProduct?.productId)
    if (matchingLine?.saleLineId) {
      setQuantities({ [matchingLine.saleLineId]: '1' })
    }
  }

  const chooseRecentSale = (sale: SaleSummaryResponse) => {
    chooseInvoice({
      saleId: sale.id,
      documentNumber: sale.documentNumber,
      storeLocationId: sale.storeLocationId,
      customerId: sale.customerId ?? null,
      totalText: sale.totalText,
      createdAtUtc: sale.createdAtUtc,
      lines: [],
    })
  }

  const unitsForLine = (line: ReturnEligibilityLineResponse): ReturnUnitOption[] => {
    const fromSearch = selectedInvoice?.lines.find(
      (candidate) => candidate.saleLineId === line.saleLineId || candidate.productId === line.productId,
    )?.units ?? []
    const lineRecord = line as unknown as Record<string, unknown>
    const merged = [...(line.units ?? []), ...((lineRecord.unitOptions as ReturnUnitOption[] | undefined) ?? []), ...fromSearch, ...(selectedProduct?.productId === line.productId ? selectedProduct.units : [])]
    const unique = new Map<string, ReturnUnitOption>()
    for (const unit of merged) {
      if (!unique.has(unit.unitDefinitionId)) unique.set(unit.unitDefinitionId, unit)
    }
    if (unique.size === 0 && line.unitDefinitionId) {
      unique.set(line.unitDefinitionId, {
        unitDefinitionId: line.unitDefinitionId,
        unitNameAr: line.unitNameAr ?? 'الوحدة اللي اتباعت',
        unitsPerReferenceUnitText: '1',
      })
    }
    return [...unique.values()]
  }

  const originalUnitForLine = (line: ReturnEligibilityLineResponse, units: ReturnUnitOption[]) => {
    const searchLine = selectedInvoice?.lines.find(
      (candidate) => candidate.saleLineId === line.saleLineId || candidate.productId === line.productId,
    )
    const originalId = line.unitDefinitionId ?? searchLine?.unitDefinitionId
    return units.find((unit) => unit.unitDefinitionId === originalId) ?? units[0]
  }

  const estimateForLine = (line: ReturnEligibilityLineResponse): string | undefined => {
    if (noRefund[line.saleLineId]) return '0'
    const units = unitsForLine(line)
    const selectedUnit = units.find(
      (unit) => unit.unitDefinitionId === (unitSelections[line.saleLineId] ?? originalUnitForLine(line, units)?.unitDefinitionId),
    )
    const originalUnit = originalUnitForLine(line, units)
    return estimateReturnRefund({
      quantityText: quantities[line.saleLineId] ?? '',
      selectedUnit,
      originalUnitDefinitionId: originalUnit?.unitDefinitionId,
      originalUnitsPerReferenceUnitText: originalUnit?.unitsPerReferenceUnitText,
      soldQuantityText: line.soldQuantityText,
      remainingQuantityText: line.remainingQuantityText,
      maximumRefundText: line.maximumRefundText,
      netLineTotalText: line.netLineTotalText ?? line.paidAmountText,
    })
  }

  const lines = eligibility.data?.lines ?? []
  const totalEstimatedRefund = useMemo(
    () => sumExact(lines.map((line) => estimateForLine(line) ?? '0')),
    // estimateForLine reads the current form state.
    [lines, quantities, unitSelections, noRefund, selectedInvoice, selectedProduct],
  )

  const noInvoiceUnit = selectedProduct?.units.find(
    (unit) => unit.unitDefinitionId === noInvoiceUnitId,
  ) ?? selectedProduct?.units[0]
  const noInvoiceEstimate = noInvoiceUnit
    ? estimateReturnRefund({ quantityText: noInvoiceQuantity, selectedUnit: noInvoiceUnit })
    : undefined

  const handleCustomerSearch = async (query: string): Promise<ComboboxOption[]> => {
    try {
      const result = await customersApi.list({ page: 1, pageSize: 20, search: query.trim() })
      setCustomersMap((previous) => {
        const next = new Map(previous)
        for (const customer of result.items ?? []) next.set(customer.id, customer)
        return next
      })
      return (result.items ?? []).map((customer) => ({
        value: customer.id,
        label: `${customer.nameAr} (${customer.code})`,
        description: customer.phone ? `هاتف: ${customer.phone}` : `كود: ${customer.code}`,
      }))
    } catch {
      return []
    }
  }

  const validateRefundDestination = (customerId: string | null | undefined): boolean => {
    if ((refundMethod === 'InstaPay' || refundMethod === 'VodafoneCash') && !refundAccountId) {
      setErrorMessage(`اختار حساب ${paymentMethodLabel(refundMethod)} اللي الفلوس هتطلع منه، باسمه، عشان نعرف راحت فين.`)
      return false
    }
    if (refundMethod === 'Credit' && !customerId) {
      setErrorMessage('الرد على حساب العميل محتاج عميل مختار أو فاتورة أصلية باسم عميل.')
      return false
    }
    return true
  }

  const submitReturn = () => {
    if (!reason.trim()) {
      setErrorMessage('اكتب سبب المرتجع.')
      return
    }
    setErrorMessage(undefined)
    setSuccessMessage(undefined)

    let request: CreateSalesReturnRequest
    if (mode === 'no-invoice') {
      if (!selectedProduct) {
        setErrorMessage('ابحث عن الصنف الأول عشان نعمل مرتجع من غير فاتورة.')
        return
      }
      if (!noInvoiceUnit) {
        setErrorMessage('الخادم ما رجّعش وحدات الصنف، فمش هنخمّن الوحدة. جرّب البحث تاني أو اعمل المرتجع من فاتورة.')
        return
      }
      if (!isExactDecimalText(noInvoiceQuantity) || compareExact(noInvoiceQuantity, '0') <= 0) {
        setErrorMessage('اكتب كمية مرتجعة أكبر من صفر.')
        return
      }
      if (!validateRefundDestination(noInvoiceCustomer?.id)) return
      request = {
        originalSaleId: null,
        customerId: noInvoiceCustomer?.id ?? null,
        storeLocationId: storeLocationId ?? null,
        idempotencyKey: crypto.randomUUID(),
        reason: reason.trim(),
        lines: [{
          originalSaleLineId: null,
          productId: selectedProduct.productId,
          catalogProductId: selectedProduct.productId,
          unitDefinitionId: noInvoiceUnit.unitDefinitionId,
          expiryDate: noInvoiceExpiry || null,
          quantityText: noInvoiceQuantity.trim(),
          disposition: noInvoiceDisposition,
          // Backend computes the refund value; the screen only estimates it.
          refundAmountText: null,
          noRefund: false,
        }],
        refundMethod,
        refundAccountId: refundMethod === 'InstaPay' || refundMethod === 'VodafoneCash' ? refundAccountId : null,
      }
    } else if (mode === 'invoice' && selectedInvoice) {
      const returnLines = lines
        .filter((line) => {
          const quantity = (quantities[line.saleLineId] ?? '').trim()
          return quantity !== '' && isExactDecimalText(quantity) && compareExact(quantity, '0') > 0
        })
        .map((line) => {
          const units = unitsForLine(line)
          const originalUnit = originalUnitForLine(line, units)
          const selectedUnit = units.find(
            (unit) => unit.unitDefinitionId === (unitSelections[line.saleLineId] ?? originalUnit?.unitDefinitionId),
          ) ?? originalUnit
          return { line, units, originalUnit, selectedUnit }
        })

      if (returnLines.length === 0) {
        setErrorMessage('حدد كمية مرتجعة أكبر من صفر لصنف واحد على الأقل.')
        return
      }
      for (const { line, originalUnit, selectedUnit } of returnLines) {
        const quantity = quantities[line.saleLineId].trim()
        const remaining = remainingInSelectedUnit(
          line.remainingQuantityText,
          originalUnit?.unitsPerReferenceUnitText,
          selectedUnit,
        )
        if (remaining && compareExact(quantity, remaining) > 0) {
          setErrorMessage(
            `الكمية المرتجعة من ${line.productNameAr} أكبر من اللي فاضل قابل للرد (${remaining} ${selectedUnit?.unitNameAr ?? ''}).`,
          )
          return
        }
        if (!remaining && selectedUnit?.unitDefinitionId === originalUnit?.unitDefinitionId
          && compareExact(quantity, line.remainingQuantityText) > 0) {
          setErrorMessage(`الكمية المرتجعة من ${line.productNameAr} أكبر من اللي فاضل قابل للرد (${line.remainingQuantityText}).`)
          return
        }
      }
      const hasFinancialRefund = returnLines.some(({ line }) => !noRefund[line.saleLineId])
      if (hasFinancialRefund && !validateRefundDestination(selectedInvoice.customerId)) return
      request = {
        originalSaleId: selectedInvoice.saleId,
        customerId: selectedInvoice.customerId ?? null,
        storeLocationId: storeLocationId ?? null,
        idempotencyKey: crypto.randomUUID(),
        reason: reason.trim(),
        lines: returnLines.map(({ line, selectedUnit }) => ({
          originalSaleLineId: line.saleLineId,
          productId: line.productId,
          catalogProductId: line.productId,
          unitDefinitionId: selectedUnit?.unitDefinitionId ?? line.unitDefinitionId ?? null,
          quantityText: quantities[line.saleLineId].trim(),
          disposition: dispositions[line.saleLineId] ?? 'Quarantine',
          refundAmountText: null,
          noRefund: noRefund[line.saleLineId] ?? false,
        })),
        refundMethod: hasFinancialRefund ? refundMethod : null,
        refundAccountId: hasFinancialRefund && (refundMethod === 'InstaPay' || refundMethod === 'VodafoneCash')
          ? refundAccountId
          : null,
      }
    } else {
      setErrorMessage('اختار فاتورة من نتائج البحث، أو دوس «مرتجع من غير فاتورة».')
      return
    }

    createReturn.mutate(request, {
      onSuccess: (result) => {
        setSuccessMessage(`اتسجل مرتجع البيع بنجاح — رقم المستند #${result.documentNumber}.`)
        setQuantities({})
        setNoRefund({})
        if (mode === 'invoice') void eligibility.refetch()
      },
      onError: (err) => {
        setErrorMessage(err instanceof ApiError ? err.message : 'تعذر تسجيل مرتجع البيع في الخادم.')
      },
    })
  }

  const columns: ColumnDef<ReturnEligibilityLineResponse>[] = [
    {
      id: 'product',
      header: 'الصنف',
      cell: ({ row }) => (
        <div>
          <p className="font-bold text-slate-900">
            {row.productNameAr}
            {selectedProduct?.productId === row.productId && (
              <Badge variant="info" className="ms-2">الصنف اللي بحثت عنه</Badge>
            )}
          </p>
          <p className="text-xs text-muted-foreground">
            اتباع {row.soldQuantityText} {row.unitNameAr ?? ''} · فاضل للرد {row.remainingQuantityText}
            {compareExact(row.returnedQuantityText, '0') > 0 ? ` · اترد قبل كده ${row.returnedQuantityText}` : ''}
          </p>
        </div>
      ),
    },
    {
      id: 'unit',
      header: 'وحدة المرتجع',
      cell: ({ row }) => {
        const units = unitsForLine(row)
        const originalUnit = originalUnitForLine(row, units)
        if (units.length === 0) {
          return <span className="text-xs text-muted-foreground">الوحدة الأصلية</span>
        }
        return (
          <div className="w-44">
            <Combobox
              value={unitSelections[row.saleLineId] ?? originalUnit?.unitDefinitionId ?? null}
              onChange={(value) => value && setUnitSelections((current) => ({ ...current, [row.saleLineId]: value }))}
              options={units.map((unit) => ({
                value: unit.unitDefinitionId,
                label: unit.unitNameAr,
                description: unit.refundUnitPriceText || unit.priceText
                  ? `${unit.refundUnitPriceText ?? unit.priceText} ج.م`
                  : undefined,
                badge: unit.unitDefinitionId === originalUnit?.unitDefinitionId ? 'اللي اتباعت' : 'وحدة أصغر',
              }))}
              clearable={false}
              disabled={createReturn.isPending}
            />
          </div>
        )
      },
    },
    {
      id: 'quantity',
      header: 'الكمية المرتجعة',
      cell: ({ row }) => (
        <div className="w-24">
          <Input
            value={quantities[row.saleLineId] ?? ''}
            onChange={(event) => setQuantities((current) => ({ ...current, [row.saleLineId]: event.target.value }))}
            placeholder="0"
            inputMode="decimal"
            disabled={compareExact(row.remainingQuantityText, '0') <= 0 || createReturn.isPending}
            className="text-center font-bold"
          />
        </div>
      ),
    },
    {
      id: 'refund',
      header: 'قيمة الرد',
      cell: ({ row }) => {
        const estimate = estimateForLine(row)
        return (
          <div className="space-y-1">
            {estimate ? (
              <span className="text-sm font-extrabold text-primary">
                <MoneyDisplay value={estimate} currency="EGP" size="sm" />
              </span>
            ) : (
              <span className="text-xs text-muted-foreground">تتحسب تلقائيًا من اللي دفعه العميل فعلًا</span>
            )}
            <p className="text-[11px] text-muted-foreground">
              أقصى رد للباقي: {row.maximumRefundText} ج.م بعد خصم الفاتورة
            </p>
            <label className="flex items-center gap-1.5 text-[11px] font-semibold text-muted-foreground">
              <input
                type="checkbox"
                checked={noRefund[row.saleLineId] ?? false}
                onChange={(event) => setNoRefund((current) => ({ ...current, [row.saleLineId]: event.target.checked }))}
                disabled={createReturn.isPending}
              />
              من غير رد فلوس للسطر ده
            </label>
          </div>
        )
      },
    },
    {
      id: 'disposition',
      header: 'الصنف هيروح فين؟',
      cell: ({ row }) => (
        <div className="w-44">
          <Combobox
            value={dispositions[row.saleLineId] ?? 'Quarantine'}
            onChange={(value) => setDispositions((current) => ({
              ...current,
              [row.saleLineId]: (value as ReturnDisposition) ?? 'Quarantine',
            }))}
            options={dispositionOptions}
            clearable={false}
            disabled={createReturn.isPending}
          />
        </div>
      ),
    },
  ]

  const refundDestination = (
    <div className="rounded-xl border border-slate-200 bg-slate-50/70 p-4 space-y-3">
      <h4 className="text-xs font-bold text-slate-800">الفلوس هترجع إزاي؟</h4>
      <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
        {refundMethods.map(({ value, label, icon: Icon }) => (
          <Button
            key={value}
            type="button"
            variant={refundMethod === value ? 'default' : 'outline'}
            size="sm"
            className="h-9 gap-1.5 text-xs font-bold"
            onClick={() => {
              setRefundMethod(value)
              setRefundAccountId(null)
            }}
            disabled={createReturn.isPending}
          >
            <Icon className="size-3.5" />
            {label}
          </Button>
        ))}
      </div>
      {(refundMethod === 'InstaPay' || refundMethod === 'VodafoneCash') && (
        <div className="max-w-sm space-y-1.5">
          <label className="space-y-1 text-xs font-semibold">
            <span>حساب {paymentMethodLabel(refundMethod)} اللي هيطلع منه الرد</span>
            <Combobox
              value={refundAccountId}
              onChange={setRefundAccountId}
              options={eligibleAccounts}
              placeholder={accountsQuery.isLoading ? 'جاري تحميل الحسابات...' : 'اختر الحساب باسمه'}
              disabled={createReturn.isPending || eligibleAccounts.length === 0}
            />
          </label>
          {selectedRefundAccount && (
            <p className="text-xs font-bold text-emerald-700">الرد هيطلع من حساب: {selectedRefundAccount.name}</p>
          )}
          {!accountsQuery.isLoading && eligibleAccounts.length === 0 && (
            <p className="text-xs font-bold text-destructive">
              مفيش حساب {paymentMethodLabel(refundMethod)} نشط. ضيفه من الحسابات المالية الأول.
            </p>
          )}
        </div>
      )}
    </div>
  )

  return (
    <div className="space-y-5" dir="rtl">
      <GlobalBarcodeScannerCapture onScan={(barcode) => searchItem(barcode)} enabled={!createReturn.isPending} />
      <PageHeader
        title="مرتجع بيع"
        subtitle="امسح الصنف أو اكتب اسمه، اختر الفاتورة اللي اتباع فيها، أو اعمل المرتجع من غير فاتورة لو متأكد إنه من عندنا."
      />

      <Card className="shadow-xs">
        <CardHeader className="pb-3">
          <CardTitle className="flex items-center gap-2 text-base font-bold">
            <PackageSearch className="size-5 text-primary" />
            ابحث عن الصنف
          </CardTitle>
        </CardHeader>
        <CardContent className="space-y-3">
          <form
            className="flex flex-col gap-2 sm:flex-row"
            onSubmit={(event) => {
              event.preventDefault()
              void searchItem()
            }}
          >
            <Input
              value={itemSearch}
              onChange={(event) => setItemSearch(event.target.value)}
              placeholder="امسح الباركود أو اكتب اسم الصنف..."
              autoFocus
              className="flex-1"
            />
            <Button type="submit" className="font-bold" disabled={searching}>
              {searching ? 'جاري البحث...' : 'بحث'}
            </Button>
            <Button
              type="button"
              variant="outline"
              className="font-bold"
              disabled={!selectedProduct || createReturn.isPending}
              onClick={() => {
                setMode('no-invoice')
                setSelectedInvoice(null)
                setErrorMessage(undefined)
                setSuccessMessage(undefined)
              }}
            >
              مرتجع من غير فاتورة
            </Button>
          </form>
          {selectedProduct && (
            <div className="flex flex-wrap items-center gap-2 text-sm">
              <Badge variant="info">الصنف: {selectedProduct.productNameAr}</Badge>
              {selectedProduct.primaryIdentifier && (
                <span className="text-xs text-muted-foreground">
                  باركود: <BidiText>{selectedProduct.primaryIdentifier}</BidiText>
                </span>
              )}
              {(searchResult?.products.length ?? 0) > 1 && (
                <div className="w-64">
                  <Combobox
                    value={selectedProduct.productId}
                    onChange={(value) => {
                      setSelectedProductId(value)
                      const product = searchResult?.products.find((candidate) => candidate.productId === value)
                      setNoInvoiceUnitId(product?.units[0]?.unitDefinitionId ?? null)
                    }}
                    options={(searchResult?.products ?? []).map((product) => ({
                      value: product.productId,
                      label: product.productNameAr,
                      description: product.primaryIdentifier ?? undefined,
                    }))}
                    clearable={false}
                  />
                </div>
              )}
              <span className="text-xs text-muted-foreground">
                لقينا {matchingInvoices.length} {matchingInvoices.length === 1 ? 'فاتورة فيها الصنف' : 'فواتير فيها الصنف'}.
              </span>
            </div>
          )}
          <button
            type="button"
            className="text-xs font-bold text-primary underline underline-offset-4"
            onClick={() => setShowRecent((current) => !current)}
          >
            {showRecent ? 'إخفاء آخر الفواتير' : 'مش لاقيها؟ شوف آخر فواتير البيع'}
          </button>
          {showRecent && (
            <div className="flex flex-wrap gap-2">
              {(recentSales.data?.items ?? []).map((sale) => (
                <Button key={sale.id} type="button" size="sm" variant="outline" onClick={() => chooseRecentSale(sale)}>
                  فاتورة #{sale.documentNumber} · {sale.totalText} ج.م
                </Button>
              ))}
              {recentSales.isLoading && <span className="text-xs text-muted-foreground">جاري تحميل آخر الفواتير...</span>}
            </div>
          )}
        </CardContent>
      </Card>

      {searchResult && matchingInvoices.length > 0 && mode !== 'no-invoice' && (
        <Card className="shadow-xs">
          <CardHeader className="pb-3">
            <CardTitle className="text-base font-bold">الفواتير اللي اتباع فيها الصنف</CardTitle>
          </CardHeader>
          <CardContent>
            <div className="grid gap-2 md:grid-cols-2 xl:grid-cols-3">
              {matchingInvoices.map((invoice) => (
                <button
                  key={invoice.saleId}
                  type="button"
                  onClick={() => chooseInvoice(invoice)}
                  className={`rounded-xl border p-3 text-start transition-all ${
                    selectedInvoice?.saleId === invoice.saleId
                      ? 'border-primary bg-primary-muted/30 shadow-xs'
                      : 'border-slate-200 bg-white hover:border-slate-300'
                  }`}
                >
                  <span className="flex items-center justify-between gap-2">
                    <span className="font-extrabold text-sm">
                      فاتورة {invoice.documentNumber ? `#${invoice.documentNumber}` : ''}
                    </span>
                    {invoice.totalText && <MoneyDisplay value={invoice.totalText} currency="EGP" size="sm" />}
                  </span>
                  <span className="mt-1 block text-[11px] text-muted-foreground">
                    {invoice.createdAtUtc ? formatFullDateTime(invoice.createdAtUtc) : ''}
                    {invoice.customerNameAr ? ` · العميل: ${invoice.customerNameAr}` : ' · كاش'}
                    {invoice.cashierNameAr ? ` · باعها: ${invoice.cashierNameAr}` : ''}
                  </span>
                  <span className="mt-1 block truncate text-[11px] text-muted-foreground">
                    {invoice.lines.map((line) => `${line.productNameAr} × ${line.soldQuantityText ?? ''} ${line.unitNameAr ?? ''}`).join('، ')}
                  </span>
                </button>
              ))}
            </div>
          </CardContent>
        </Card>
      )}

      {mode === 'invoice' && selectedInvoice && (
        <Card className="shadow-xs">
          <CardHeader className="pb-3">
            <CardTitle className="flex flex-wrap items-center justify-between gap-2 text-base font-bold">
              <span className="flex items-center gap-2">
                <RotateCcw className="size-5 text-primary" />
                مرتجع من فاتورة {selectedInvoice.documentNumber ? `#${selectedInvoice.documentNumber}` : ''}
              </span>
              <Badge variant="info">
                إجمالي الفاتورة: {eligibility.data?.totalText ?? selectedInvoice.totalText ?? '—'} ج.م
              </Badge>
            </CardTitle>
          </CardHeader>
          <CardContent className="space-y-4">
            <p className="text-xs text-muted-foreground">
              تقدر ترجّع وحدة أصغر من اللي اتباعت، زي شريط من علبة. قيمة الرد بتتحسب من اللي دفعه العميل فعلًا بعد الخصم، مش من سعر العلبة قبل الخصم.
            </p>
            <DataTable
              columns={columns}
              data={lines}
              isLoading={eligibility.isLoading}
              error={eligibility.isError ? 'تعذر جلب أصناف الفاتورة القابلة للرد.' : null}
              onRetry={() => void eligibility.refetch()}
              emptyTitle="مفيش أصناف فاضلة قابلة للرد في الفاتورة دي"
              keyExtractor={(line) => line.saleLineId}
            />
            {refundDestination}
            <label className="block space-y-1 text-xs font-semibold">
              <span>سبب المرتجع</span>
              <Input value={reason} onChange={(event) => setReason(event.target.value)} disabled={createReturn.isPending} />
            </label>
            <div className="flex flex-col items-center justify-between gap-3 sm:flex-row">
              <div className="text-xs">
                <span className="font-semibold text-muted-foreground">قيمة الرد المحسوبة: </span>
                <span className="font-mono text-base font-extrabold text-primary">{totalEstimatedRefund} ج.م</span>
              </div>
              <Button
                type="button"
                className="w-full px-6 font-bold sm:w-auto"
                onClick={submitReturn}
                disabled={createReturn.isPending}
              >
                {createReturn.isPending ? 'جاري تسجيل المرتجع...' : 'تأكيد المرتجع'}
              </Button>
            </div>
          </CardContent>
        </Card>
      )}

      {mode === 'no-invoice' && selectedProduct && (
        <Card className="shadow-xs">
          <CardHeader className="pb-3">
            <CardTitle className="flex items-center gap-2 text-base font-bold">
              <RotateCcw className="size-5 text-primary" />
              مرتجع من غير فاتورة — {selectedProduct.productNameAr}
            </CardTitle>
          </CardHeader>
          <CardContent className="space-y-4">
            <p className="text-xs text-muted-foreground">
              استخدمها لما تبقى متأكد إن الصنف من عندنا، زي ما يكون ملزوق عليه باركود الصيدلية، ومش لاقي فاتورته. العملية مش هتقف عشان الفاتورة مش موجودة، والمرتجع هيتسجل باسمك.
            </p>
            <div className="grid gap-3 md:grid-cols-3">
              <label className="space-y-1 text-xs font-semibold">
                <span>الوحدة</span>
                <Combobox
                  value={noInvoiceUnit?.unitDefinitionId ?? null}
                  onChange={setNoInvoiceUnitId}
                  options={selectedProduct.units.map((unit) => ({
                    value: unit.unitDefinitionId,
                    label: unit.unitNameAr,
                    description: unit.refundUnitPriceText || unit.priceText
                      ? `${unit.refundUnitPriceText ?? unit.priceText} ج.م`
                      : undefined,
                  }))}
                  placeholder="الخادم ما رجّعش وحدات"
                  clearable={false}
                  disabled={selectedProduct.units.length === 0 || createReturn.isPending}
                />
              </label>
              <label className="space-y-1 text-xs font-semibold">
                <span>الكمية المرتجعة</span>
                <Input
                  value={noInvoiceQuantity}
                  onChange={(event) => setNoInvoiceQuantity(event.target.value)}
                  inputMode="decimal"
                  className="text-center font-bold"
                  disabled={createReturn.isPending}
                />
              </label>
              <label className="space-y-1 text-xs font-semibold">
                <span>الصنف هيروح فين؟</span>
                <Combobox
                  value={noInvoiceDisposition}
                  onChange={(value) => setNoInvoiceDisposition((value as ReturnDisposition) ?? 'Quarantine')}
                  options={dispositionOptions}
                  clearable={false}
                  disabled={createReturn.isPending}
                />
              </label>
            </div>
            <label className="block max-w-md space-y-1 text-xs font-semibold">
              <span>تاريخ الصلاحية اللي على العلبة (لو الصنف بيتلاحق بالصلاحية)</span>
              <Input
                type="date"
                value={noInvoiceExpiry}
                onChange={(event) => setNoInvoiceExpiry(event.target.value)}
                disabled={createReturn.isPending}
              />
            </label>
            <label className="block max-w-md space-y-1 text-xs font-semibold">
              <span>العميل (اختياري، لو الرد هيروح لحسابه)</span>
              <Combobox
                value={noInvoiceCustomer?.id ?? null}
                onChange={(value) => setNoInvoiceCustomer(value ? customersMap.get(value) : undefined)}
                asyncSearch={handleCustomerSearch}
                options={noInvoiceCustomer ? [{
                  value: noInvoiceCustomer.id,
                  label: `${noInvoiceCustomer.nameAr} (${noInvoiceCustomer.code})`,
                }] : []}
                placeholder="ابحث باسم العميل أو الكود أو التليفون..."
                clearable
                disabled={createReturn.isPending}
              />
            </label>
            {refundDestination}
            <label className="block space-y-1 text-xs font-semibold">
              <span>سبب المرتجع</span>
              <Input value={reason} onChange={(event) => setReason(event.target.value)} disabled={createReturn.isPending} />
            </label>
            <div className="flex flex-col items-center justify-between gap-3 sm:flex-row">
              <div className="text-xs">
                <span className="font-semibold text-muted-foreground">قيمة الرد المحسوبة: </span>
                <span className="font-mono text-base font-extrabold text-primary">
                  {noInvoiceEstimate ? `${noInvoiceEstimate} ج.م` : 'تتحسب في الخادم من سعر الوحدة'}
                </span>
              </div>
              <Button
                type="button"
                className="w-full px-6 font-bold sm:w-auto"
                onClick={submitReturn}
                disabled={createReturn.isPending}
              >
                {createReturn.isPending ? 'جاري تسجيل المرتجع...' : 'تأكيد المرتجع من غير فاتورة'}
              </Button>
            </div>
          </CardContent>
        </Card>
      )}

      {successMessage && (
        <div className="flex items-center gap-2 rounded-xl border border-emerald-200 bg-emerald-50 p-3.5 text-xs font-bold text-emerald-800">
          <CheckCircle2 className="size-4 shrink-0" />
          {successMessage}
        </div>
      )}
      {errorMessage && (
        <div className="flex items-center gap-2 rounded-xl border border-rose-200 bg-rose-50 p-3.5 text-xs font-bold text-rose-800">
          <AlertCircle className="size-4 shrink-0" />
          {errorMessage}
        </div>
      )}
    </div>
  )
}
