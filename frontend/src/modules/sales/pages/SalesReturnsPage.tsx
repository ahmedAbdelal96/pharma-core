import { formatFullDateTime } from '@/common/utils/date-formatter'
import { useMemo, useState } from 'react'
import {
  AlertCircle,
  Banknote,
  CheckCircle2,
  CreditCard,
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
  DataTable,
  Input,
  MoneyDisplay,
  PageHeader,
  SearchField,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCreateSalesReturn, useReturnEligibility, useSales } from '../hooks/use-sales'
import { salesApi } from '../services/sales.api'
import type {
  CreateSalesReturnRequest,
  ReturnDisposition,
  ReturnEligibilityLineResponse,
  SaleSummaryResponse,
  SaleTenderMethod,
} from '../types/sales.types'
import { compareExact, sumExact } from '../utils/exact-money'

const dispositionOptions: { value: ReturnDisposition; label: string }[] = [
  { value: 'Available', label: 'صالح للبيع (يعود للمخزون)' },
  { value: 'Quarantine', label: 'حجر / فحص صيدلي' },
  { value: 'Rejected', label: 'تالف / منتهي الصلاحية' },
]

const refundMethods: { value: SaleTenderMethod; label: string; icon: typeof Banknote }[] = [
  { value: 'CashDrawer', label: 'نقدي (من الدرج)', icon: Banknote },
  { value: 'InstaPay', label: 'إنستا باي', icon: CreditCard },
  { value: 'Wallet', label: 'محفظة إلكترونية', icon: WalletCards },
  { value: 'Credit', label: 'رصيد دائن للعميل', icon: CreditCard },
]

export function SalesReturnsPage() {
  const [search, setSearch] = useState('')
  const [selectedSale, setSelectedSale] = useState<SaleSummaryResponse | null>(null)
  const [reason, setReason] = useState('')
  const [quantities, setQuantities] = useState<Record<string, string>>({})
  const [refundAmounts, setRefundAmounts] = useState<Record<string, string>>({})
  const [noRefund, setNoRefund] = useState<Record<string, boolean>>({})
  const [dispositions, setDispositions] = useState<Record<string, ReturnDisposition>>({})
  const [refundMethod, setRefundMethod] = useState<SaleTenderMethod>('CashDrawer')
  const [refundAccountId, setRefundAccountId] = useState<string | null>(null)
  const [successMessage, setSuccessMessage] = useState<string>()
  const [errorMessage, setErrorMessage] = useState<string>()

  const sales = useSales({ page: 1, pageSize: 8, search })
  const eligibility = useReturnEligibility(selectedSale?.id)
  const createReturn = useCreateSalesReturn()

  // Load financial accounts for refund account selection
  const accountsQuery = useQuery({
    queryKey: ['cash-financial', 'checkout-context', selectedSale?.storeLocationId],
    queryFn: () => salesApi.checkoutContext(selectedSale!.storeLocationId),
    enabled: Boolean(selectedSale?.storeLocationId && (refundMethod === 'InstaPay' || refundMethod === 'Wallet')),
  })

  const eligibleAccounts = useMemo(() => {
    if (!accountsQuery.data?.accounts) return []
    return accountsQuery.data.accounts
      .filter((acc) => acc.type === refundMethod)
      .map((acc) => ({
        value: acc.id,
        label: acc.name,
        description: acc.externalReferenceMasked ?? acc.type,
      }))
  }, [accountsQuery.data?.accounts, refundMethod])

  const lines = eligibility.data?.lines ?? []

  // Only explicit amounts count as a financial refund. The server remains authoritative.
  const totalEstimatedRefund = useMemo(() => {
    return sumExact(
      lines.map((line) => {
        if (noRefund[line.saleLineId]) return '0'
        const explicit = refundAmounts[line.saleLineId]
        return explicit?.trim() || '0'
      })
    )
  }, [lines, refundAmounts, noRefund])

  const columns: ColumnDef<ReturnEligibilityLineResponse>[] = useMemo(
    () => [
      {
        id: 'product',
        header: 'الصنف',
        cell: ({ row }) => (
          <div>
            <p className="font-bold text-slate-900 dark:text-slate-100">{row.productNameAr}</p>
            <p className="text-xs text-muted-foreground">
              سعر البيع الأصلي: <BidiText>{row.unitPriceText} ج.م</BidiText>
            </p>
          </div>
        ),
      },
      {
        id: 'remaining',
        header: 'المتبقي القابل للرد',
        cell: ({ row }) => (
          <Badge variant={compareExact(row.remainingQuantityText, '0') > 0 ? 'info' : 'secondary'}>
            {row.remainingQuantityText} من أصل {row.soldQuantityText}
          </Badge>
        ),
      },
      {
        id: 'quantity',
        header: 'الكمية المرتجعة',
        cell: ({ row }) => {
          const isEligible = compareExact(row.remainingQuantityText, '0') > 0
          return (
            <div className="w-24">
              <Input
                value={quantities[row.saleLineId] ?? ''}
                onChange={(e) => {
                  const val = e.target.value
                  setQuantities((current) => ({ ...current, [row.saleLineId]: val }))
                }}
                placeholder="0"
                inputMode="decimal"
                disabled={!isEligible || createReturn.isPending}
                className="text-center font-bold"
              />
            </div>
          )
        },
      },
      {
        id: 'refundAmount',
        header: 'قيمة الرد المستحقة',
        cell: ({ row }) => (
          <div className="space-y-1">
            <span className="text-xs font-semibold text-primary">
              الحد الأقصى: <MoneyDisplay value={row.maximumRefundText} currency="EGP" size="sm" />
            </span>
            <Input
              value={refundAmounts[row.saleLineId] ?? ''}
              onChange={(e) => {
                const val = e.target.value
                setRefundAmounts((current) => ({ ...current, [row.saleLineId]: val }))
              }}
               placeholder="اكتب قيمة الرد صراحة"
              inputMode="decimal"
              className="text-xs h-7"
               disabled={createReturn.isPending || noRefund[row.saleLineId]}
            />
            <label className="flex items-center gap-1.5 text-[11px] font-semibold text-muted-foreground">
              <input
                type="checkbox"
                checked={noRefund[row.saleLineId] ?? false}
                onChange={(event) => {
                  const checked = event.target.checked
                  setNoRefund((current) => ({ ...current, [row.saleLineId]: checked }))
                  if (checked) setRefundAmounts((current) => ({ ...current, [row.saleLineId]: '' }))
                }}
                disabled={createReturn.isPending}
              />
              بدون رد مالي لهذا السطر
            </label>
          </div>
        ),
      },
      {
        id: 'disposition',
        header: 'مصير المخزون',
        cell: ({ row }) => (
          <div className="w-44">
            <Combobox
              value={dispositions[row.saleLineId] ?? 'Quarantine'}
              onChange={(value) =>
                setDispositions((current) => ({
                  ...current,
                  [row.saleLineId]: (value as ReturnDisposition) ?? 'Quarantine',
                }))
              }
              options={dispositionOptions}
              clearable={false}
              disabled={createReturn.isPending}
            />
          </div>
        ),
      },
    ],
    [quantities, refundAmounts, noRefund, dispositions, createReturn.isPending]
  )

  const handleSubmitReturn = () => {
    if (!selectedSale || !reason.trim()) {
      setErrorMessage('اختر فاتورة البيع واكتب سبب المرتجع أولاً.')
      return
    }

    const returnLines = lines
      .filter((line) => {
        const qty = (quantities[line.saleLineId] ?? '').trim()
        return qty !== '' && compareExact(qty, '0') > 0
      })
      .map((line) => ({
        originalSaleLineId: line.saleLineId,
        quantityText: quantities[line.saleLineId].trim(),
        disposition: dispositions[line.saleLineId] ?? 'Quarantine',
        refundAmountText: noRefund[line.saleLineId] ? null : refundAmounts[line.saleLineId]?.trim() || null,
        noRefund: noRefund[line.saleLineId] ?? false,
      }))

    if (returnLines.length === 0) {
      setErrorMessage('حدد كمية مرتجعة أكبر من صفر لصنف واحد على الأقل.')
      return
    }

    const missingRefund = returnLines.find((line) => !line.noRefund && !line.refundAmountText)
    if (missingRefund) {
      setErrorMessage('حدد قيمة الرد المالي صراحة لكل سطر، أو فعّل «بدون رد مالي» لهذا السطر.')
      return
    }

    // Validate quantities against maximum remaining
    for (const rLine of returnLines) {
      const orig = lines.find((l) => l.saleLineId === rLine.originalSaleLineId)
      if (orig && compareExact(rLine.quantityText, orig.remainingQuantityText) > 0) {
        setErrorMessage(`الكمية المرتجعة للصنف ${orig.productNameAr} تتجاوز المتبقي القابل للرد (${orig.remainingQuantityText}).`)
        return
      }
    }

    const hasFinancialRefund = returnLines.some((line) => !line.noRefund)
    if (hasFinancialRefund && (refundMethod === 'InstaPay' || refundMethod === 'Wallet') && !refundAccountId) {
      setErrorMessage(`اختر حساب ${refundMethod === 'InstaPay' ? 'إنستا باي' : 'المحفظة'} لرد المبلغ.`)
      return
    }

    if (hasFinancialRefund && refundMethod === 'Credit' && !selectedSale.customerId) {
      setErrorMessage('لا يمكن الرد كحساب آجل لأن الفاتورة الأصلية مسجلة كعميل نقدي عام.')
      return
    }

    setErrorMessage(undefined)
    setSuccessMessage(undefined)

    const request: CreateSalesReturnRequest = {
      originalSaleId: selectedSale.id,
      idempotencyKey: crypto.randomUUID(),
      reason: reason.trim(),
      lines: returnLines,
      refundMethod: hasFinancialRefund ? refundMethod : null,
      refundAccountId: hasFinancialRefund ? refundAccountId ?? null : null,
    }

    createReturn.mutate(request, {
      onSuccess: (result) => {
        setSuccessMessage(`تم تسجيل وإصدار إشعار مرتجع البيع بنجاح — رقم المستند #${result.documentNumber}.`)
        setQuantities({})
        setRefundAmounts({})
        setNoRefund({})
        setReason('')
        void eligibility.refetch()
      },
      onError: (err) => {
        setErrorMessage(err instanceof ApiError ? err.message : 'تعذر تسجيل مرتجع البيع في الخادم.')
      },
    })
  }

  return (
    <div className="space-y-5" dir="rtl">
      <PageHeader
        title="إرجاع ومرتجعات البيع"
        subtitle="تسجيل استرجاع أصناف مباعة مع التحقق الصارم من الأهلية وإعادة احتساب الرصيد المخزني والمالي."
      />

      <div className="grid gap-5 lg:grid-cols-[340px_minmax(0,1fr)]">
        {/* Left Column: Sale Search & Picker */}
        <Card className="shadow-xs">
          <CardHeader className="pb-3">
            <CardTitle className="text-base font-bold flex items-center gap-2">
              <RotateCcw className="size-4.5 text-primary" />
              <span>البحث عن الفاتورة</span>
            </CardTitle>
          </CardHeader>
          <CardContent className="space-y-3">
            <SearchField
              value={search}
              onChange={setSearch}
              placeholder="ابحث برقم الفاتورة..."
            />
            <div className="max-h-[500px] overflow-y-auto space-y-2 pt-1">
              {sales.isLoading ? (
                <p className="text-xs text-muted-foreground p-3 text-center">جاري تحميل الفواتير...</p>
              ) : sales.data?.items && sales.data.items.length > 0 ? (
                sales.data.items.map((sale) => (
                  <button
                    type="button"
                    key={sale.id}
                    onClick={() => {
                      setSelectedSale(sale)
                      setSuccessMessage(undefined)
                      setErrorMessage(undefined)
                      setQuantities({})
                      setRefundAmounts({})
                      setNoRefund({})
                    }}
                    className={`flex w-full items-center justify-between p-3 rounded-xl border text-start transition-all cursor-pointer ${
                      selectedSale?.id === sale.id
                        ? 'border-primary bg-primary-muted/30 shadow-xs'
                        : 'border-slate-200 dark:border-slate-800 hover:border-slate-300 bg-white dark:bg-slate-900'
                    }`}
                  >
                    <div>
                      <p className="font-extrabold text-xs text-slate-900 dark:text-slate-100">
                        فاتورة #{sale.documentNumber}
                      </p>
                      <p className="text-[11px] text-muted-foreground">
                        {formatFullDateTime(sale.createdAtUtc)} · {sale.lineCount} أصناف
                      </p>
                    </div>
                    <MoneyDisplay value={sale.totalText} currency="EGP" size="sm" />
                  </button>
                ))
              ) : (
                <p className="text-xs text-muted-foreground p-4 text-center">لا توجد فواتير مطابقة للبحث.</p>
              )}
            </div>
          </CardContent>
        </Card>

        {/* Right Column: Return Eligibility & Lines */}
        <div className="space-y-5">
          {selectedSale ? (
            <Card className="shadow-xs">
              <CardHeader className="pb-3">
                <CardTitle className="flex items-center justify-between text-base font-bold">
                  <div className="flex items-center gap-2">
                    <RotateCcw className="size-5 text-primary" />
                    <span>أهلية الأصناف للمرتجع — فاتورة #{selectedSale.documentNumber}</span>
                  </div>
                  <Badge variant="info">
                    إجمالي الفاتورة: {eligibility.data?.totalText ?? selectedSale.totalText} ج.م
                  </Badge>
                </CardTitle>
              </CardHeader>
              <CardContent className="space-y-4">
                <DataTable
                  columns={columns}
                  data={lines}
                  isLoading={eligibility.isLoading}
                  error={eligibility.isError ? 'تعذر استرجاع بيانات أهلية الأصناف للمرتجع.' : null}
                  onRetry={() => void eligibility.refetch()}
                  emptyTitle="لا توجد أصناف قابلة للرد في هذه الفاتورة (تم ردها بالكامل سابقاً)."
                />

                {/* Refund Method Selection */}
                <div className="rounded-xl border border-slate-200 dark:border-slate-800 bg-slate-50/70 dark:bg-slate-900/50 p-4 space-y-3">
                  <h4 className="text-xs font-bold text-slate-800 dark:text-slate-200">
                    طريقة رد المبلغ للعميل
                  </h4>
                  <div className="grid grid-cols-2 sm:grid-cols-4 gap-2">
                    {refundMethods.map(({ value, label, icon: Icon }) => (
                      <Button
                        key={value}
                        type="button"
                        variant={refundMethod === value ? 'default' : 'outline'}
                        size="sm"
                        className="text-xs font-bold gap-1.5 h-9"
                        onClick={() => {
                          setRefundMethod(value)
                          setRefundAccountId(null)
                        }}
                        disabled={createReturn.isPending}
                      >
                        <Icon className="size-3.5" />
                        <span>{label}</span>
                      </Button>
                    ))}
                  </div>

                  {(refundMethod === 'InstaPay' || refundMethod === 'Wallet') && (
                    <div className="pt-2 max-w-sm">
                      <label className="space-y-1 text-xs font-semibold">
                        <span>حساب رد القيمة ({refundMethod === 'InstaPay' ? 'إنستا باي' : 'محفظة'})</span>
                        <Combobox
                          value={refundAccountId}
                          onChange={setRefundAccountId}
                          options={eligibleAccounts}
                          placeholder="اختر الحساب المحول منه"
                          disabled={createReturn.isPending || eligibleAccounts.length === 0}
                        />
                      </label>
                    </div>
                  )}
                </div>

                {/* Reason & Submit Section */}
                <div className="space-y-3 pt-2">
                  <label className="space-y-1 text-xs font-semibold">
                    <span>سبب المرتجع (إجباري)</span>
                    <Input
                      value={reason}
                      onChange={(e) => setReason(e.target.value)}
                      placeholder="مثال: رغبة العميل، صرف بديل خاطئ، تلف تشغيلة..."
                      disabled={createReturn.isPending}
                    />
                  </label>

                  <div className="flex flex-col sm:flex-row items-center justify-between gap-3 pt-2">
                    <div className="text-xs">
                      <span className="text-muted-foreground font-semibold">إجمالي المرتجع التقديري: </span>
                      <span className="font-extrabold text-base text-primary font-mono">
                        {totalEstimatedRefund} ج.م
                      </span>
                    </div>

                    <Button
                      type="button"
                      className="w-full sm:w-auto font-bold px-6 bg-primary hover:bg-primary-hover text-white"
                      onClick={handleSubmitReturn}
                      disabled={createReturn.isPending}
                    >
                      {createReturn.isPending ? 'جاري تسجيل المرتجع...' : 'تأكيد وتسجيل إشعار المرتجع'}
                    </Button>
                  </div>
                </div>

                {successMessage && (
                  <div className="flex items-center gap-2 p-3.5 rounded-xl border border-emerald-200 bg-emerald-50 dark:border-emerald-950 dark:bg-emerald-950/30 text-xs font-bold text-emerald-800 dark:text-emerald-300">
                    <CheckCircle2 className="size-4 text-emerald-600 shrink-0" />
                    <span>{successMessage}</span>
                  </div>
                )}

                {errorMessage && (
                  <div className="flex items-center gap-2 p-3.5 rounded-xl border border-rose-200 bg-rose-50 dark:border-rose-950 dark:bg-rose-950/30 text-xs font-bold text-rose-800 dark:text-rose-300">
                    <AlertCircle className="size-4 text-rose-600 shrink-0" />
                    <span>{errorMessage}</span>
                  </div>
                )}
              </CardContent>
            </Card>
          ) : (
            <Card className="p-12 text-center text-muted-foreground shadow-xs">
              <RotateCcw className="size-10 mx-auto text-muted-foreground/40 mb-3" />
              <h3 className="font-bold text-sm text-foreground">اختر فاتورة بيع للبدء</h3>
              <p className="text-xs mt-1">
                ابحث عن رقم الفاتورة في العمود الجانبي لعرض الأصناف المباعة وأهليتها للمرتجع.
              </p>
            </Card>
          )}
        </div>
      </div>
    </div>
  )
}
