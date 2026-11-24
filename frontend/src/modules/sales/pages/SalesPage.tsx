import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { Link } from 'react-router-dom'
import {
  AlertCircle,
  AlertTriangle,
  ClipboardList,
  Contact,
  Minus,
  Plus,
  RefreshCw,
  Search,
  ShoppingCart,
  Store,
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
  DataTable,
  EmptyState,
  ErrorState,
  Input,
  MoneyDisplay,
  PageHeader,
  PackQuantityDisplay,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { CustomerPickerDialog, CustomerReceivablesDialog } from '@/modules/customers'
import type { Customer } from '@/modules/customers'
import { salesApi } from '../services/sales.api'
import { useCheckout, usePosContext, useResolveIdentifier } from '../hooks/use-sales'
import type {
  CheckoutRequest,
  PosProductSearchResponse,
  SaleCheckoutResponse,
  SaleSettlementAllocation,
} from '../types/sales.types'
import { addExact, compareExact, multiplyExact, sumExact } from '../utils/exact-money'
import { PaymentPanel } from '../components/PaymentPanel'
import { PosProductSearchDialog } from '../components/PosProductSearchDialog'
import { SalesScannerInput } from '../components/SalesScannerInput'
import { ReceiptModal } from '../components/ReceiptModal'

interface CartLine {
  key: string
  item: PosProductSearchResponse
  quantityText: string
  priceId: string | null
  unitDefinitionId: string | null
  stockIdentityId: string | null
}

const STORAGE_IN_FLIGHT_KEY = 'pharmacore_pos_checkout_in_flight'
const STORAGE_STORE_KEY = 'pharmacore_pos_store_id'

type PosCheckoutStage =
  | { stage: 'EditableCart' }
  | { stage: 'CheckoutInProgress'; request: CheckoutRequest }
  | { stage: 'ConfirmedSuccess'; response: SaleCheckoutResponse }
  | { stage: 'KnownRejection'; error: string }
  | { stage: 'UnknownNetworkResult'; recoveryKey: string; request: CheckoutRequest; message: string }
  | { stage: 'RecoveryInProgress'; recoveryKey: string }

export function SalesPage() {
  const [selectedStoreId, setSelectedStoreId] = useState<string | null>(() => {
    return localStorage.getItem(STORAGE_STORE_KEY)
  })

  const context = usePosContext(selectedStoreId)
  const user = useCurrentUser()
  const resolve = useResolveIdentifier()
  const checkout = useCheckout()

  const [cart, setCart] = useState<CartLine[]>([])
  const [customer, setCustomer] = useState<Customer>()
  const [customerOpen, setCustomerOpen] = useState(false)
  const [receivablesOpen, setReceivablesOpen] = useState(false)
  const [searchOpen, setSearchOpen] = useState(false)
  const [scannerError, setScannerError] = useState<string>()
  const [allocations, setAllocations] = useState<SaleSettlementAllocation[]>([])
  const [isAllocationsValid, setIsAllocationsValid] = useState(true)
  const [notes, setNotes] = useState('')
  const [receiptOpen, setReceiptOpen] = useState(false)
  const [lastSale, setLastSale] = useState<SaleCheckoutResponse | null>(null)

  // State machine
  const [checkoutState, setCheckoutState] = useState<PosCheckoutStage>({ stage: 'EditableCart' })
  const idempotencyKey = useRef<string>(crypto.randomUUID())

  // Recover in-flight checkout from sessionStorage on mount
  useEffect(() => {
    try {
      const stored = sessionStorage.getItem(STORAGE_IN_FLIGHT_KEY)
      if (stored) {
        const parsed = JSON.parse(stored) as { request: CheckoutRequest; idempotencyKey: string }
        if (parsed?.request && parsed?.idempotencyKey) {
          setCheckoutState({
            stage: 'UnknownNetworkResult',
            recoveryKey: parsed.idempotencyKey,
            request: parsed.request,
            message: 'تم رصد عملية بيع غير مؤكدة قبل إعادة تحميل الصفحة. يمكنك استعادة النتيجة أو التحقق منها دون تكرار الخصم.',
          })
        }
      }
    } catch {
      // Ignore corrupted sessionStorage
    }
  }, [])

  const storeId = context.data?.storeLocationId ?? selectedStoreId ?? ''

  // If store context changes and was auto-resolved
  useEffect(() => {
    if (context.data?.storeLocationId && context.data.storeLocationId !== selectedStoreId) {
      setSelectedStoreId(context.data.storeLocationId)
      localStorage.setItem(STORAGE_STORE_KEY, context.data.storeLocationId)
    }
  }, [context.data?.storeLocationId, selectedStoreId])

  const totalText = useMemo(() => {
    return sumExact(
      cart.map((line) => {
        const price = line.item.prices.find((c) => c.id === line.priceId)
        return price ? multiplyExact(line.quantityText, price.priceText) : '0'
      })
    )
  }, [cart])

  const resetIdempotencyKey = () => {
    idempotencyKey.current = crypto.randomUUID()
  }

  const updateCart = (updater: (lines: CartLine[]) => CartLine[]) => {
    if (checkoutState.stage === 'CheckoutInProgress' || checkoutState.stage === 'RecoveryInProgress') {
      return
    }
    setCart(updater)
    resetIdempotencyKey()
    if (checkoutState.stage !== 'EditableCart') {
      setCheckoutState({ stage: 'EditableCart' })
    }
  }

  const addProduct = useCallback(
    (item: PosProductSearchResponse) => {
      if (item.stock.item.stockStatus.toUpperCase() !== 'AVAILABLE') {
        setScannerError('الصنف موجود لكن رصيده غير جاهز للبيع أو غير مثبت.')
        return false
      }
      const selectedPrice = item.prices.length === 1 ? item.prices[0] : undefined
      const selectedStock =
        item.stock.item.stockIdentityId ??
        ((item.stock.positions?.length ?? 0) === 1 ? item.stock.positions![0].id : null)

      const key = `${item.product.id}:${selectedPrice?.id ?? 'default'}:${selectedStock ?? 'default'}`
      const existing = cart.find((line) => line.key === key)

      if (existing) {
        updateCart((lines) =>
          lines.map((line) =>
            line.key === key ? { ...line, quantityText: addExact(line.quantityText, '1') } : line
          )
        )
        return true
      }

      updateCart((lines) => [
        ...lines,
        {
          key,
          item,
          quantityText: '1',
          priceId: selectedPrice?.id ?? null,
          unitDefinitionId: selectedPrice?.unitDefinitionId ?? null,
          stockIdentityId: selectedStock,
        },
      ])
      setScannerError(undefined)
      return true
    },
    [cart]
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

  const chooseCustomer = (selected: Customer) => {
    setCustomer(selected)
    resetIdempotencyKey()
    setCheckoutState({ stage: 'EditableCart' })
  }

  const handleNewSale = () => {
    setCart([])
    setCustomer(undefined)
    setNotes('')
    setAllocations([])
    setScannerError(undefined)
    resetIdempotencyKey()
    setCheckoutState({ stage: 'EditableCart' })
    sessionStorage.removeItem(STORAGE_IN_FLIGHT_KEY)
  }

  const executeCheckout = async (requestToSubmit: CheckoutRequest) => {
    setCheckoutState({ stage: 'CheckoutInProgress', request: requestToSubmit })
    sessionStorage.setItem(
      STORAGE_IN_FLIGHT_KEY,
      JSON.stringify({ request: requestToSubmit, idempotencyKey: requestToSubmit.idempotencyKey })
    )

    try {
      const result = await checkout.mutateAsync(requestToSubmit)
      sessionStorage.removeItem(STORAGE_IN_FLIGHT_KEY)
      setLastSale(result)
      setCheckoutState({ stage: 'ConfirmedSuccess', response: result })
      setReceiptOpen(true)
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

  const checkoutNow = async () => {
    if (!storeId || cart.length === 0) return
    if (checkoutState.stage === 'CheckoutInProgress' || checkoutState.stage === 'RecoveryInProgress') {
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

    const request: CheckoutRequest = {
      storeLocationId: storeId,
      customerId: customer?.id ?? null,
      idempotencyKey: idempotencyKey.current,
      notes: notes.trim() || null,
      lines: cart.map((line) => ({
        productId: line.item.product.id,
        unitDefinitionId: line.unitDefinitionId!,
        quantityText: line.quantityText,
        stockIdentityId: line.stockIdentityId,
        priceId: line.priceId,
      })),
      allocations:
        allocations.length > 0
          ? allocations.map((a) => ({
              ...a,
              accountId: a.method === 'CashDrawer' || a.method === 'Credit' ? null : a.accountId,
            }))
          : undefined,
    }

    await executeCheckout(request)
  }

  const handleRecover = async () => {
    if (checkoutState.stage !== 'UnknownNetworkResult') return
    const { request, recoveryKey } = checkoutState
    setCheckoutState({ stage: 'RecoveryInProgress', recoveryKey })

    try {
      // Re-submit identical request with same idempotency key
      const result = await checkout.mutateAsync(request)
      sessionStorage.removeItem(STORAGE_IN_FLIGHT_KEY)
      setLastSale(result)
      setCheckoutState({ stage: 'ConfirmedSuccess', response: result })
      setReceiptOpen(true)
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

  const permissionSet = useMemo(() => new Set(user.data?.permissions ?? []), [user.data?.permissions])

  // Global F9 keyboard shortcut for 1-click checkout
  useEffect(() => {
    const onKeyDown = (event: KeyboardEvent) => {
      if (event.key === 'F9' || (event.ctrlKey && event.key === 'Enter')) {
        event.preventDefault()
        if (
          checkoutState.stage !== 'CheckoutInProgress' &&
          checkoutState.stage !== 'RecoveryInProgress' &&
          cart.length > 0
        ) {
          void checkoutNow()
        }
      }
    }
    window.addEventListener('keydown', onKeyDown)
    return () => window.removeEventListener('keydown', onKeyDown)
  }, [cart, checkoutState, isAllocationsValid, notes, allocations, storeId])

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
          disabled={checkoutState.stage === 'CheckoutInProgress'}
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
            disabled={compareExact(row.quantityText, '1') <= 0 || checkoutState.stage === 'CheckoutInProgress'}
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
            disabled={checkoutState.stage === 'CheckoutInProgress'}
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
            disabled={checkoutState.stage === 'CheckoutInProgress'}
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
              options={positions.map((stock) => ({
                value: stock.id,
                label: stock.batchReference
                  ? `تشغيلة: ${stock.batchReference} · ${stock.quantity ?? 'غير محدد'}`
                  : `رصيد: ${stock.quantity ?? 'غير محدد'}`,
                description: stock.expiryDate ? `صلاحية: ${stock.expiryDate}` : undefined,
              }))}
              placeholder="اختر رصيد البيع"
              disabled={checkoutState.stage === 'CheckoutInProgress'}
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
        <Button
          type="button"
          variant="ghost"
          size="sm"
          className="size-8 p-0 text-destructive hover:bg-destructive/10"
          onClick={() => updateCart((lines) => lines.filter((line) => line.key !== row.key))}
          disabled={checkoutState.stage === 'CheckoutInProgress'}
          aria-label="حذف الصنف"
        >
          <Trash2 className="size-4" />
        </Button>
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

  // Handle Multi-store Workstation Assignment (when more than 1 active store exists)
  if ((context.data?.status === 'SELECT_STORE' || context.data?.status === 'BLOCKED') && (context.data?.availableStores?.length ?? 0) > 1) {
    return (
      <div className="max-w-2xl mx-auto space-y-5 py-8" dir="rtl">
        <PageHeader
          title="تحديد مخزن البيع للجهاز الحالي"
          subtitle="يوجد أكثر من مخزن نشط في المنظومة. اختر المخزن المخصص لجهاز نقطة البيع هذا."
        />
        <Card className="border-primary/30 shadow-md">
          <CardHeader>
            <CardTitle className="text-base font-bold flex items-center gap-2">
              <Store className="size-5 text-primary" />
              <span>المخازن المتاحة لنقطة البيع</span>
            </CardTitle>
          </CardHeader>
          <CardContent className="space-y-3">
            {context.data.availableStores.map((store) => (
              <div
                key={store.id}
                className="flex items-center justify-between p-3.5 rounded-xl border border-slate-200 dark:border-slate-800 hover:border-primary transition-all bg-white dark:bg-slate-900"
              >
                <div>
                  <h4 className="font-bold text-sm text-slate-900 dark:text-slate-100">{store.nameAr}</h4>
                  <p className="text-xs text-muted-foreground font-mono">كود: {store.code}</p>
                </div>
                <Button
                  type="button"
                  onClick={() => {
                    setSelectedStoreId(store.id)
                    localStorage.setItem(STORAGE_STORE_KEY, store.id)
                    void context.refetch()
                  }}
                  className="font-bold text-xs"
                >
                  تعيين وبدء البيع
                </Button>
              </div>
            ))}
          </CardContent>
        </Card>
      </div>
    )
  }

  // Handle Blocked POS Context
  if (context.data?.status !== 'READY' || !storeId) {
    return (
      <div className="space-y-5" dir="rtl">
        <PageHeader title="شاشة البيع (كاشير)" subtitle="الشاشة متوقفة لحين تجهيز مخزن بيع نشط." />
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
            <Button
              type="button"
              variant="outline"
              size="sm"
              className="text-xs"
              onClick={() => {
                sessionStorage.removeItem(STORAGE_IN_FLIGHT_KEY)
                setCheckoutState({ stage: 'EditableCart' })
              }}
            >
              تجاهل ومتابعة
            </Button>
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
                <Button
                  type="button"
                  variant="outline"
                  size="sm"
                  onClick={() => setSearchOpen(true)}
                  className="text-xs font-semibold gap-1.5"
                  disabled={checkoutState.stage === 'CheckoutInProgress'}
                >
                  <Search className="size-3.5" />
                  <span>بحث في الدليل</span>
                </Button>
              </CardTitle>
            </CardHeader>
            <CardContent>
              <SalesScannerInput
                onSubmit={scan}
                busy={resolve.isPending}
                error={scannerError}
                autoFocus={checkoutState.stage === 'EditableCart'}
              />
              <div className="mt-3 flex flex-wrap items-center gap-2 text-xs text-muted-foreground">
                <Badge variant="info">F9 تأكيد البيع الفوري</Badge>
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
                    {cart.length} أصناف
                  </Badge>
                  {cart.length > 0 && (
                    <Button
                      type="button"
                      variant="ghost"
                      size="sm"
                      className="text-xs text-destructive h-7 px-2"
                      onClick={() => updateCart(() => [])}
                      disabled={checkoutState.stage === 'CheckoutInProgress'}
                    >
                      تفريغ السلة
                    </Button>
                  )}
                </div>
              </CardTitle>
            </CardHeader>
            <CardContent className="p-0">
              {cart.length > 0 ? (
                <DataTable columns={columns} data={cart} keyExtractor={(line) => line.key} density="normal" />
              ) : (
                <EmptyState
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
                    className="text-xs text-muted-foreground h-7 px-2"
                    onClick={() => {
                      setCustomer(undefined)
                      resetIdempotencyKey()
                    }}
                    disabled={checkoutState.stage === 'CheckoutInProgress'}
                  >
                    مسح
                  </Button>
                )}
              </CardTitle>
            </CardHeader>
            <CardContent>
              {customer ? (
                <div className="rounded-xl border border-primary/20 bg-primary-muted/20 p-3 space-y-2">
                  <div className="flex items-start justify-between">
                    <div>
                      <h4 className="font-bold text-sm text-slate-900 dark:text-slate-100">{customer.nameAr}</h4>
                      <p className="text-xs text-muted-foreground font-mono">
                        {customer.code} {customer.phone ? `· ${customer.phone}` : ''}
                      </p>
                    </div>
                    <Badge variant={customer.creditEligible ? 'info' : 'secondary'} className="text-[11px]">
                      {customer.creditEligible ? 'مؤهل للآجل' : 'نقدي فقط'}
                    </Badge>
                  </div>
                  <div className="flex gap-2 pt-1">
                    <Button
                      type="button"
                      size="sm"
                      variant="outline"
                      className="text-xs h-8 flex-1"
                      onClick={() => setReceivablesOpen(true)}
                      disabled={!permissionSet.has('customers.financial.view')}
                    >
                      كشف حساب وتحصيل
                    </Button>
                    <Button
                      type="button"
                      size="sm"
                      variant="ghost"
                      className="text-xs h-8 text-destructive"
                      onClick={() => {
                        setCustomer(undefined)
                        resetIdempotencyKey()
                      }}
                      disabled={checkoutState.stage === 'CheckoutInProgress'}
                    >
                      تغيير
                    </Button>
                  </div>
                </div>
              ) : (
                <Button
                  type="button"
                  variant="outline"
                  className="w-full text-xs font-semibold gap-2 h-10 border-dashed"
                  onClick={() => setCustomerOpen(true)}
                  disabled={checkoutState.stage === 'CheckoutInProgress'}
                >
                  <Contact className="size-4 text-primary" />
                  <span>اختيار عميل (نقدي اختياري / آجل إجباري)</span>
                </Button>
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
            onChange={(newAllocations, isValid) => {
              setAllocations(newAllocations)
              setIsAllocationsValid(isValid)
            }}
            disabled={cart.length === 0 || checkoutState.stage === 'CheckoutInProgress'}
          />

          {/* Summary & Final Confirm Card */}
          <Card className="shadow-sm border-primary/30">
            <CardContent className="space-y-4 p-5">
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
                  disabled={checkoutState.stage === 'CheckoutInProgress'}
                />
              </label>

              <Button
                type="button"
                className="h-12 w-full text-base font-extrabold bg-primary hover:bg-primary-hover text-white shadow-md cursor-pointer"
                onClick={() => void checkoutNow()}
                disabled={
                  checkoutState.stage === 'CheckoutInProgress' ||
                  checkoutState.stage === 'RecoveryInProgress' ||
                  cart.length === 0 ||
                  !isAllocationsValid
                }
              >
                {checkoutState.stage === 'CheckoutInProgress' ? (
                  <span className="flex items-center gap-2">
                    <RefreshCw className="size-4 animate-spin" />
                    جاري الاعتماد والترحيل...
                  </span>
                ) : (
                  <span>تأكيد واعتماد الفاتورة — F9</span>
                )}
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
      />

      <CustomerPickerDialog
        open={customerOpen}
        onOpenChange={setCustomerOpen}
        onSelect={chooseCustomer}
        canCreate={permissionSet.has('customers.create')}
      />

      <CustomerReceivablesDialog
        open={receivablesOpen}
        customer={customer}
        storeId={storeId}
        onOpenChange={setReceivablesOpen}
        canCollect={permissionSet.has('cash.payment.record')}
      />

      <ReceiptModal
        open={receiptOpen}
        sale={lastSale}
        onOpenChange={setReceiptOpen}
        onNewSale={handleNewSale}
      />
    </div>
  )
}
