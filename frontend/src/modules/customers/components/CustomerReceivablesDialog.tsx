import { useMemo, useRef, useState } from 'react'
import { Banknote, CreditCard, Printer, WalletCards } from 'lucide-react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { ApiError } from '@/common/api/api-error'
import {
  Badge,
  BidiText,
  Button,
  Card,
  CardContent,
  Combobox,
  DataTable,
  Dialog,
  DialogCancelButton,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  Input,
  MoneyDisplay,
  Pagination,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { compareExact, sumExact } from '@/common/utils/exact-money'
import {
  balanceAfterCollection,
  cashFinancialApi,
  describeSignedBalance,
  financialAccountOptionDescription,
  isPositiveMoneyText,
  useCustomerBalance,
} from '@/modules/cash-financial/public'
import { customersApi } from '../services/customers.api'
import { useCustomerReceivables } from '../hooks/use-customers'
import type { Customer, CustomerCollectionMethod, CustomerReceivable } from '../types/customers.types'
import { escapeHtml, openPrintDocument } from '@/common/printing/print-document'

interface Props {
  readonly open: boolean
  readonly customer?: Customer
  readonly storeId: string
  readonly onOpenChange: (open: boolean) => void
  readonly canCollect?: boolean
}

const methodTabs: { value: CustomerCollectionMethod; label: string; icon: typeof Banknote }[] = [
  { value: 'CashDrawer', label: 'درج الشغل', icon: Banknote },
  { value: 'InstaPay', label: 'إنستاباي', icon: CreditCard },
  { value: 'VodafoneCash', label: 'فودافون كاش', icon: WalletCards },
]

export function CustomerReceivablesDialog({ open, customer, storeId, onOpenChange, canCollect = false }: Props) {
  const queryClient = useQueryClient()
  const [page, setPage] = useState(1)
  const [amountText, setAmountText] = useState('')
  const [method, setMethod] = useState<CustomerCollectionMethod>('CashDrawer')
  const [accountId, setAccountId] = useState<string | null>(null)
  const [reference, setReference] = useState('')
  const [allocations, setAllocations] = useState<Record<string, string>>({})
  const [message, setMessage] = useState<{ text: string; isError: boolean } | null>(null)
  const [isSubmitting, setIsSubmitting] = useState(false)
  const [printing, setPrinting] = useState(false)
  const [printError, setPrintError] = useState('')
  const idempotencyKeyRef = useRef(crypto.randomUUID())

  const balance = useCustomerBalance(customer?.id, open)
  const receivables = useCustomerReceivables(customer?.id, page)

  const checkoutContext = useQuery({
    queryKey: ['cash-financial', 'checkout-context', storeId],
    queryFn: () => cashFinancialApi.checkoutContext(storeId),
    enabled: Boolean(storeId && open && method !== 'CashDrawer'),
  })

  const accountOptions = useMemo(() => {
    return (checkoutContext.data?.accounts ?? [])
      .filter((account) => account.isActive && (account.type === method || (method === 'VodafoneCash' && account.type === 'Wallet')))
      .map((account) => ({
        value: account.id,
        label: account.name,
        description: financialAccountOptionDescription(account),
        badge: account.isDefault ? 'افتراضي' : undefined,
      }))
  }, [checkoutContext.data, method])

  const signedBalanceText = balance.data?.signedBalanceText ?? '0'
  const before = describeSignedBalance(signedBalanceText)
  const amountIsValid = isPositiveMoneyText(amountText)
  const after = amountIsValid ? balanceAfterCollection(signedBalanceText, amountText.trim()) : null
  const isDeposit = before.direction !== 'Owes'
  const actionLabel = isDeposit ? 'توريد فلوس' : 'تحصيل'
  const creditLimitText = balance.data?.creditLimitText ?? customer?.creditLimitText ?? null
  const overLimit = Boolean(creditLimitText && compareExact(before.amountText, creditLimitText) > 0 && before.direction === 'Owes')

  const lineAllocations = useMemo(
    () =>
      Object.entries(allocations)
        .filter(([, amount]) => amount.trim() !== '' && amount.trim() !== '0')
        .map(([customerReceivableId, amount]) => ({ customerReceivableId, amountText: amount.trim() })),
    [allocations],
  )
  const allocatedTotal = sumExact(lineAllocations.map((line) => line.amountText))

  const setAllocationForInvoice = (receivableId: string, value: string) => {
    setAllocations((prev) => ({ ...prev, [receivableId]: value }))
    setMessage(null)
  }

  // Print every receivable row, not just the visible page (25): page
  // through the API (100/page) under the shared 10,000-row print bound
  // and refuse beyond it instead of silently truncating the statement.
  const printStatement = async () => {
    if (!customer) return
    setPrinting(true)
    setPrintError('')
    try {
      const totalCount = receivables.data?.totalCount ?? 0
      if (totalCount > 10_000) throw new Error('كشف العميل أكبر من حد الطباعة الآمن (10,000 سجل). راجع الحسابات.')
      const rows: CustomerReceivable[] = []
      for (let nextPage = 1; rows.length < totalCount; nextPage++) {
        const result = await customersApi.receivables(customer.id, nextPage, 100)
        if (result.totalCount !== totalCount) throw new Error('حساب العميل اتغير أثناء تجهيز الطباعة. حاول تاني.')
        rows.push(...result.items)
        if (result.items.length === 0) break
      }
      if (rows.length !== totalCount) throw new Error('حساب العميل اتغير أثناء تجهيز الطباعة. حاول تاني.')
      const cell = (value: string) => `<td>${escapeHtml(value)}</td>`
      const body = rows.map((row) => `<tr>${cell(row.sourceDocumentId)}${cell(row.createdAtUtc.slice(0, 10))}${cell(row.originalAmountText)}${cell(row.outstandingAmountText)}</tr>`).join('')
      const content = `<header><strong>PharmaCore</strong><span>إدارة الصيدلية</span></header><h1>كشف حساب عميل</h1><p>العميل: <b>${escapeHtml(customer.nameAr)}</b> · كود: ${escapeHtml(customer.code)}</p><p>عدد السجلات: ${totalCount}</p><section><p>الحساب: ${escapeHtml(before.text)}</p>${creditLimitText ? `<p>أقصى مبلغ عليه: ${escapeHtml(creditLimitText)} ج.م</p>` : ''}</section><table><thead><tr><th>الفاتورة / المستند</th><th>التاريخ</th><th>أصل المبلغ</th><th>المتبقي</th></tr></thead><tbody>${body}</tbody></table><footer>وقت الطباعة UTC: ${escapeHtml(new Date().toISOString())}</footer><style>header{display:flex;justify-content:space-between;border-bottom:2px solid #0f766e;padding:0 0 8px}h1{font-size:20px;margin:16px 0 8px}section{display:grid;grid-template-columns:repeat(2,1fr);gap:8px;border-block:1px solid #cbd5e1;padding:8px 0;margin:12px 0}section p{margin:0;font-size:11px}table{width:100%;border-collapse:collapse;font-size:10px}th,td{padding:6px 4px;border-bottom:1px solid #cbd5e1;text-align:right;vertical-align:top}th{background:#f1f5f9}thead{display:table-header-group}tr{break-inside:avoid}footer{margin-top:12px;color:#475569;font-size:10px}@page{size:A4 portrait;margin:12mm}</style>`
      openPrintDocument({ title: `كشف حساب ${customer.nameAr}`, content, pageSize: 'A4 portrait' })
    } catch (error) {
      setPrintError(error instanceof Error ? error.message : 'تعذرت طباعة كشف العميل. حاول تاني.')
    } finally {
      setPrinting(false)
    }
  }

  const columns: ColumnDef<CustomerReceivable>[] = [
    {
      id: 'document',
      header: 'الفاتورة',
      cell: ({ row }) => (
        <span className="font-mono text-xs font-bold text-slate-800 dark:text-slate-200">
          <BidiText>{row.sourceDocumentId}</BidiText>
        </span>
      ),
    },
    {
      id: 'original',
      header: 'أصل الفاتورة',
      cell: ({ row }) => <MoneyDisplay value={row.originalAmountText} currency="EGP" size="sm" />,
    },
    {
      id: 'outstanding',
      header: 'المتبقي منها',
      cell: ({ row }) => (
        <span className="font-extrabold text-destructive">
          <MoneyDisplay value={row.outstandingAmountText} currency="EGP" size="sm" />
        </span>
      ),
    },
    {
      id: 'allocate',
      header: 'توزيع اختياري على الفاتورة دي',
      cell: ({ row }) => (
        <div className="flex items-center gap-2">
          <Input
            aria-label={`مبلغ اختياري من فاتورة ${row.sourceDocumentId}`}
            value={allocations[row.id] ?? ''}
            onChange={(event) => setAllocationForInvoice(row.id, event.target.value)}
            placeholder="اختياري"
            inputMode="decimal"
            className="h-8 w-28 text-center font-mono text-xs font-bold"
            disabled={!canCollect || isSubmitting}
          />
          {canCollect && (
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => setAllocationForInvoice(row.id, row.outstandingAmountText)}
              disabled={isSubmitting || row.outstandingAmountText === '0'}
              className="h-8 px-2 text-[11px]"
            >
              كامل الفاتورة
            </Button>
          )}
        </div>
      ),
    },
  ]

  const handleCollect = async () => {
    if (!customer) return
    setMessage(null)

    if (!amountIsValid) {
      setMessage({ text: 'اكتب مبلغ أكبر من صفر. المبلغ حر: جزئي أو كامل أو زيادة عن اللي عليه.', isError: true })
      return
    }
    if (lineAllocations.some((line) => !isPositiveMoneyText(line.amountText))) {
      setMessage({ text: 'في مبلغ توزيع مش مظبوط على فاتورة من الفواتير. صلحه أو سيب خانات التوزيع فاضية خالص.', isError: true })
      return
    }
    if (lineAllocations.length > 0 && compareExact(allocatedTotal, amountText.trim()) > 0) {
      setMessage({
        text: `التوزيع على الفواتير (${allocatedTotal} ج.م) أكبر من المبلغ اللي هتستلمه (${amountText.trim()} ج.م). قلل التوزيع أو كبّر المبلغ.`,
        isError: true,
      })
      return
    }
    if (method !== 'CashDrawer' && !accountId) {
      setMessage({ text: `اختار حساب ${method === 'InstaPay' ? 'إنستاباي' : 'فودافون كاش'} اللي الفلوس هتوصل عليه.`, isError: true })
      return
    }

    setIsSubmitting(true)
    try {
      await customersApi.collect({
        customerId: customer.id,
        storeLocationId: storeId,
        amountText: amountText.trim(),
        method,
        accountId: method !== 'CashDrawer' ? accountId : null,
        operatorReference: reference.trim() || null,
        idempotencyKey: idempotencyKeyRef.current,
        // التوزيع اختياري: لو مفيش توزيع، المبلغ بيتنزل على حساب العميل على طول.
        ...(lineAllocations.length > 0 ? { allocations: lineAllocations } : {}),
      })

      setMessage({
        text: after
          ? `اتسجل ${actionLabel} ${amountText.trim()} ج.م. حساب العميل بقى: ${after.text}.`
          : `اتسجل ${actionLabel} ${amountText.trim()} ج.م.`,
        isError: false,
      })
      setAmountText('')
      setAllocations({})
      setReference('')
      idempotencyKeyRef.current = crypto.randomUUID()
      await Promise.all([
        balance.refetch(),
        receivables.refetch(),
        queryClient.invalidateQueries({ queryKey: ['customers'] }),
        queryClient.invalidateQueries({ queryKey: ['cash-financial', 'accounts'] }),
      ])
    } catch (error) {
      setMessage({
        text: error instanceof ApiError ? error.message : 'تعذر تسجيل المبلغ. راجع المبلغ وطريقة الاستلام وحاول تاني.',
        isError: true,
      })
    } finally {
      setIsSubmitting(false)
    }
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange} size="4xl">
      <DialogHeader onClose={() => onOpenChange(false)}>
        <DialogTitle>حساب العميل: {customer?.nameAr ?? 'العميل'}</DialogTitle>
        <DialogDescription>
          {customer ? `كود: ${customer.code} · ${customer.creditEligible ? 'يسمح ياخد آجل' : 'نقدي فقط'}` : ''}
        </DialogDescription>
      </DialogHeader>
      <DialogContent className="space-y-4">
        {message && (
          <div
            role={message.isError ? 'alert' : 'status'}
            className={`rounded-xl border p-3 text-xs font-bold ${
              message.isError
                ? 'border-destructive/30 bg-destructive/10 text-destructive'
                : 'border-success/30 bg-success/10 text-success'
            }`}
          >
            {message.text}
          </div>
        )}

        <Card className="border-2 border-primary/20 bg-slate-50/70 shadow-xs dark:bg-slate-900/60">
          <CardContent className="flex flex-wrap items-center justify-between gap-3 p-4">
            <div>
              <p className="text-xs font-bold text-muted-foreground">حساب العميل دلوقتي</p>
              {balance.isLoading ? (
                <p className="text-sm font-bold">جاري تحميل الحساب…</p>
              ) : balance.isError ? (
                <div className="flex items-center gap-2">
                  <p className="text-sm font-bold text-destructive">تعذر تحميل حساب العميل.</p>
                  <Button type="button" size="sm" variant="outline" onClick={() => void balance.refetch()}>
                    إعادة المحاولة
                  </Button>
                </div>
              ) : (
                <div className="text-xl font-black">
                  {before.direction === 'Settled' ? (
                    'خالص — مفيش عليه ولا له'
                  ) : (
                    <>
                      {before.direction === 'Owes' ? 'عليه ' : 'له '}
                      <MoneyDisplay value={before.amountText} currency="EGP" size="lg" />
                    </>
                  )}
                </div>
              )}
            </div>
            <div className="text-start">
              <p className="text-xs font-bold text-muted-foreground">أقصى مبلغ يبقى عليه</p>
              <div className="text-sm font-black">
                {creditLimitText ? <MoneyDisplay value={creditLimitText} currency="EGP" size="sm" /> : 'بدون حد — الحساب مفتوح'}
              </div>
              {overLimit && <Badge variant="destructive">عدّى الحد المحدد له</Badge>}
            </div>
          </CardContent>
        </Card>

        {canCollect && (
          <Card className="shadow-xs">
            <CardContent className="space-y-4 p-4">
              <div className="grid gap-3 sm:grid-cols-[minmax(180px,1fr)_auto] sm:items-end">
                <div className="space-y-1 text-xs font-bold text-slate-800 dark:text-slate-200">
                  <label htmlFor="customer-collection-amount">المبلغ اللي هتستلمه بالجنيه</label>
                  <Input
                    id="customer-collection-amount"
                    value={amountText}
                    onChange={(event) => {
                      setAmountText(event.target.value)
                      setMessage(null)
                    }}
                    placeholder="أي مبلغ: جزئي أو كامل أو زيادة"
                    inputMode="decimal"
                    dir="ltr"
                    className="text-center font-mono text-base font-black"
                    autoFocus
                  />
                </div>
                {before.direction === 'Owes' && (
                  <Button
                    type="button"
                    variant="outline"
                    onClick={() => setAmountText(before.amountText)}
                    disabled={isSubmitting || balance.isLoading}
                  >
                    سداد كامل ({before.amountText} ج.م)
                  </Button>
                )}
              </div>

              <div className="grid gap-2 rounded-xl border bg-slate-50/70 p-3 text-sm dark:bg-slate-900/60 sm:grid-cols-2" aria-live="polite">
                <p>
                  قبل: <strong>{before.text}</strong>
                </p>
                <p>
                  بعد: <strong>{after ? after.text : 'اكتب المبلغ وهيظهر الحساب بعدها على طول'}</strong>
                </p>
              </div>

              <div className="space-y-1.5">
                <label className="text-xs font-bold text-slate-700 dark:text-slate-300">الفلوس هتوصل فين؟</label>
                <div className="grid grid-cols-3 gap-2">
                  {methodTabs.map((tab) => {
                    const Icon = tab.icon
                    const isSelected = method === tab.value
                    return (
                      <button
                        type="button"
                        key={tab.value}
                        aria-pressed={isSelected}
                        onClick={() => {
                          setMethod(tab.value)
                          setAccountId(null)
                          setMessage(null)
                        }}
                        className={`flex items-center justify-center gap-1.5 rounded-xl border p-2.5 text-xs font-black transition-all ${
                          isSelected
                            ? 'border-primary bg-primary text-primary-foreground shadow-xs'
                            : 'border-slate-200 bg-white text-slate-700 hover:bg-slate-100 dark:border-slate-700 dark:bg-slate-800 dark:text-slate-300'
                        }`}
                      >
                        <Icon className="size-4 shrink-0" />
                        <span>{tab.label}</span>
                      </button>
                    )
                  })}
                </div>
              </div>

              {method !== 'CashDrawer' && (
                <div className="space-y-1 text-xs font-bold text-slate-800 dark:text-slate-200">
                  <label>حساب {method === 'InstaPay' ? 'إنستاباي' : 'فودافون كاش'} اللي هيستلم</label>
                  <Combobox
                    value={accountId}
                    onChange={setAccountId}
                    options={accountOptions}
                    placeholder={checkoutContext.isLoading ? 'جاري تحميل الحسابات…' : 'اختار الحساب'}
                    clearable={false}
                  />
                  {accountOptions.length === 0 && !checkoutContext.isLoading && (
                    <p className="text-xs font-semibold text-warning">
                      مفيش حساب {method === 'InstaPay' ? 'إنستاباي' : 'فودافون كاش'} نشط متسجل في الفرع ده.
                    </p>
                  )}
                </div>
              )}

              {method !== 'CashDrawer' && (
                <div className="space-y-1 text-xs font-bold text-slate-800 dark:text-slate-200">
                  <label htmlFor="customer-collection-reference">رقم عملية التحويل (اختياري)</label>
                  <Input
                    id="customer-collection-reference"
                    value={reference}
                    onChange={(event) => setReference(event.target.value)}
                    placeholder="الرقم اللي في إشعار التحويل"
                  />
                </div>
              )}

              <Button
                type="button"
                onClick={() => void handleCollect()}
                disabled={isSubmitting || !amountIsValid || balance.isLoading}
                className="h-10 w-full font-bold"
              >
                {isSubmitting ? 'جاري التسجيل…' : amountIsValid ? `حفظ ${actionLabel} ${amountText.trim()} ج.م` : `حفظ ${actionLabel}`}
              </Button>
            </CardContent>
          </Card>
        )}

        <div className="space-y-2">
          <div>
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h3 className="text-sm font-black">الفواتير الآجلة المفتوحة</h3>
              <Button type="button" variant="outline" size="sm" disabled={printing || !receivables.data} onClick={() => void printStatement()}>
                <Printer className="me-2 size-4" />{printing ? 'جاري تجهيز الطباعة…' : 'طباعة الكشف كامل'}
              </Button>
            </div>
            {printError && <p role="alert" className="mt-1 text-sm text-destructive">{printError}</p>}
            <p className="text-xs text-muted-foreground">معروض {receivables.data?.items.length ?? 0} من {receivables.data?.totalCount ?? 0} سجل؛ الطباعة بتشمل كل السجلات مش الصفحة دي بس.</p>
            <p className="text-xs text-muted-foreground">
              التوزيع على فواتير معينة اختياري. سيب خانات التوزيع فاضية والمبلغ هيتنزل على حساب العميل على طول، والزيادة عن اللي عليه هتبقى له في حسابه.
            </p>
          </div>
          <DataTable
            columns={columns}
            data={receivables.data?.items ?? []}
            isLoading={receivables.isLoading}
            error={receivables.isError ? 'تعذر تحميل الفواتير الآجلة.' : null}
            onRetry={() => void receivables.refetch()}
            emptyTitle="مفيش فواتير آجلة مفتوحة"
            emptyDescription="العميل يقدر برضه يورد فلوس مقدم وتفضل له في حسابه."
          />
          <Pagination
            pageIndex={page - 1}
            pageSize={25}
            totalCount={receivables.data?.totalCount ?? 0}
            onPageChange={(next) => setPage(next + 1)}
          />
        </div>
      </DialogContent>
      <DialogFooter>
        <DialogCancelButton onClick={() => onOpenChange(false)}>إغلاق</DialogCancelButton>
      </DialogFooter>
    </Dialog>
  )
}
