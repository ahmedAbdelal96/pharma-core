import { useMemo, useRef, useState } from 'react'
import { Banknote, CreditCard, WalletCards } from 'lucide-react'
import { ApiError } from '@/common/api/api-error'
import {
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
import { useQuery } from '@tanstack/react-query'
import { cashFinancialApi } from '@/modules/cash-financial/public'
import { sumExact } from '@/common/utils/exact-money'
import { customersApi } from '../services/customers.api'
import { useCustomerReceivables } from '../hooks/use-customers'
import type { Customer, CustomerReceivable } from '../types/customers.types'

interface Props {
  readonly open: boolean
  readonly customer?: Customer
  readonly storeId: string
  readonly onOpenChange: (open: boolean) => void
  readonly canCollect?: boolean
}

type CollectionMethod = 'CashDrawer' | 'InstaPay' | 'Wallet'

const methodTabs: { value: CollectionMethod; label: string; icon: typeof Banknote }[] = [
  { value: 'CashDrawer', label: 'نقدي (الدرج الافتراضي)', icon: Banknote },
  { value: 'InstaPay', label: 'إنستا باي', icon: CreditCard },
  { value: 'Wallet', label: 'محفظة ذكية', icon: WalletCards },
]

export function CustomerReceivablesDialog({ open, customer, storeId, onOpenChange, canCollect = false }: Props) {
  const [page, setPage] = useState(1)
  const [method, setMethod] = useState<CollectionMethod>('CashDrawer')
  const [accountId, setAccountId] = useState<string | null>(null)
  const [reference, setReference] = useState('')
  const [allocations, setAllocations] = useState<Record<string, string>>({})
  const [message, setMessage] = useState<{ text: string; isError: boolean } | null>(null)
  const [isSubmitting, setIsSubmitting] = useState(false)
  const idempotencyKeyRef = useRef(crypto.randomUUID())

  const receivables = useCustomerReceivables(customer?.id, page)

  const checkoutContext = useQuery({
    queryKey: ['cash-financial', 'checkout-context', storeId],
    queryFn: () => cashFinancialApi.checkoutContext(storeId),
    enabled: Boolean(storeId && open && method !== 'CashDrawer'),
  })

  // Filter accounts strictly by the selected digital method
  const accountOptions = useMemo(() => {
    return (checkoutContext.data?.accounts ?? [])
      .filter((acc) => acc.type === method)
      .map((acc) => ({
        value: acc.id,
        label: acc.name,
        description: acc.externalReferenceMasked ?? undefined,
        badge: acc.isDefault ? 'افتراضي' : undefined,
      }))
  }, [checkoutContext.data, method])

  // Total collected sum based strictly on entered allocations
  const totalAllocated = useMemo(() => {
    const validAmounts = Object.values(allocations).filter((v) => v.trim() !== '' && !v.startsWith('-'))
    return sumExact(validAmounts)
  }, [allocations])

  const setAllocationForInvoice = (receivableId: string, amountText: string) => {
    setAllocations((prev) => ({ ...prev, [receivableId]: amountText }))
    setMessage(null)
  }

  const payFullInvoice = (receivable: CustomerReceivable) => {
    setAllocationForInvoice(receivable.id, receivable.outstandingAmountText)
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
      header: 'أصل الدين',
      cell: ({ row }) => <MoneyDisplay value={row.originalAmountText} currency="EGP" size="sm" />,
    },
    {
      id: 'outstanding',
      header: 'المتبقي',
      cell: ({ row }) => (
        <span className="font-extrabold text-destructive">
          <MoneyDisplay value={row.outstandingAmountText} currency="EGP" size="sm" />
        </span>
      ),
    },
    {
      id: 'allocate',
      header: 'مبلغ التحصيل من الفاتورة',
      cell: ({ row }) => (
        <div className="flex items-center gap-2">
          <Input
            value={allocations[row.id] ?? ''}
            onChange={(e) => setAllocationForInvoice(row.id, e.target.value)}
            placeholder="0.00"
            inputMode="decimal"
            className="w-28 text-center h-8 text-xs font-mono font-bold"
            disabled={!canCollect || isSubmitting}
          />
          {canCollect && (
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => payFullInvoice(row)}
              disabled={isSubmitting || row.outstandingAmountText === '0'}
              className="text-[11px] h-8 px-2"
            >
              كامل
            </Button>
          )}
        </div>
      ),
    },
  ]

  const handleCollect = async () => {
    if (!customer) return
    setMessage(null)

    const lineAllocations = Object.entries(allocations)
      .filter(([, amt]) => amt.trim() !== '' && amt.trim() !== '0')
      .map(([customerReceivableId, amountText]) => ({
        customerReceivableId,
        amountText: amountText.trim(),
      }))

    if (lineAllocations.length === 0) {
      setMessage({ text: 'يرجى إدخال مبلغ تحصيل لفاتورة واحدة على الأقل.', isError: true })
      return
    }

    if (method !== 'CashDrawer' && !accountId) {
      setMessage({ text: 'يرجى اختيار حساب التحصيل الرقمي.', isError: true })
      return
    }

    setIsSubmitting(true)
    try {
      await customersApi.collect({
        customerId: customer.id,
        storeLocationId: storeId,
        amountText: totalAllocated,
        method,
        accountId: method !== 'CashDrawer' ? accountId : null,
        operatorReference: reference.trim() || null,
        idempotencyKey: idempotencyKeyRef.current,
        allocations: lineAllocations,
      })

      setMessage({ text: `تم تسجيل التحصيل بنجاح بمبلغ ${totalAllocated} ج.م`, isError: false })
      setAllocations({})
      setReference('')
      idempotencyKeyRef.current = crypto.randomUUID()
      void receivables.refetch()
    } catch (err) {
      setMessage({
        text: err instanceof ApiError ? err.message : 'تعذر تسجيل التحصيل، تأكد أن المبالغ لا تتجاوز المتبقي.',
        isError: true,
      })
    } finally {
      setIsSubmitting(false)
    }
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange} size="4xl">
      <DialogHeader onClose={() => onOpenChange(false)}>
        <DialogTitle>حساب وفواتير العميل: {customer?.nameAr ?? 'العميل'}</DialogTitle>
        <DialogDescription>
          {customer ? `كود: ${customer.code} · ${customer.creditEligible ? 'مؤهل للبيع الآجل' : 'نقدي فقط'}` : ''} — عرض الفواتير الآجلة غير المسددة وسداد المديونية.
        </DialogDescription>
      </DialogHeader>
      <DialogContent className="space-y-4">
        {message && (
          <div
            className={`rounded-xl border p-3 text-xs font-bold ${
              message.isError
                ? 'border-destructive/30 bg-destructive/10 text-destructive'
                : 'border-success/30 bg-success/10 text-success'
            }`}
          >
            {message.text}
          </div>
        )}

        <DataTable
          columns={columns}
          data={receivables.data?.items ?? []}
          isLoading={receivables.isLoading}
          error={receivables.isError ? 'تعذر تحميل المديونيات.' : null}
          onRetry={() => void receivables.refetch()}
          emptyTitle="لا يوجد رصيد آجل"
          emptyDescription="لا توجد فواتير مفتوحة أو مديونيات معلقة على هذا العميل."
        />

        <Pagination
          pageIndex={page - 1}
          pageSize={25}
          totalCount={receivables.data?.totalCount ?? 0}
          onPageChange={(next) => setPage(next + 1)}
        />

        {canCollect && (
          <Card className="border-2 border-primary/20 bg-slate-50/70 dark:bg-slate-900/60 shadow-xs">
            <CardContent className="space-y-4 p-4">
              <div className="flex items-center justify-between border-b border-slate-200 dark:border-slate-700 pb-2">
                <span className="text-xs font-black text-slate-800 dark:text-slate-200">
                  إجمالي المبلغ المراد تحصيله:
                </span>
                <MoneyDisplay value={totalAllocated} currency="EGP" size="lg" />
              </div>

              {/* Method Tabs */}
              <div className="space-y-1.5">
                <label className="text-xs font-bold text-slate-700 dark:text-slate-300">طريقة التحصيل</label>
                <div className="grid grid-cols-3 gap-2">
                  {methodTabs.map((tab) => {
                    const Icon = tab.icon
                    const isSelected = method === tab.value
                    return (
                      <button
                        type="button"
                        key={tab.value}
                        onClick={() => {
                          setMethod(tab.value)
                          setAccountId(null)
                          setMessage(null)
                        }}
                        className={`flex items-center justify-center gap-1.5 rounded-xl border p-2.5 text-xs font-black transition-all ${
                          isSelected
                            ? 'border-primary bg-primary text-primary-foreground shadow-xs'
                            : 'border-slate-200 dark:border-slate-700 bg-white dark:bg-slate-800 text-slate-700 dark:text-slate-300 hover:bg-slate-100'
                        }`}
                      >
                        <Icon className="size-4 shrink-0" />
                        <span>{tab.label}</span>
                      </button>
                    )
                  })}
                </div>
              </div>

              {/* Digital Account Selection */}
              {method !== 'CashDrawer' && (
                <div className="space-y-1 text-xs font-bold text-slate-800 dark:text-slate-200">
                  <label>حساب التحصيل ({method === 'InstaPay' ? 'إنستا باي' : 'محفظة'})</label>
                  <Combobox
                    value={accountId}
                    onChange={setAccountId}
                    options={accountOptions}
                    placeholder={
                      checkoutContext.isLoading ? 'جاري تحميل الحسابات...' : 'اختر الحساب المستلم'
                    }
                    clearable={false}
                  />
                  {accountOptions.length === 0 && !checkoutContext.isLoading && (
                    <p className="text-xs text-warning font-semibold">
                      لا يوجد حساب {method === 'InstaPay' ? 'إنستا باي' : 'محفظة'} نشط ومعرف بهذا الفرع.
                    </p>
                  )}
                </div>
              )}

              {/* Reference */}
              {method !== 'CashDrawer' && (
                <div className="space-y-1 text-xs font-bold text-slate-800 dark:text-slate-200">
                  <label htmlFor="ref-input">مرجع أو رقم عملية التحويل (اختياري)</label>
                  <Input
                    id="ref-input"
                    value={reference}
                    onChange={(e) => setReference(e.target.value)}
                    placeholder="رقم مرجع التحويل المدون على إشعار الدفع"
                  />
                </div>
              )}

              <Button
                type="button"
                onClick={() => void handleCollect()}
                disabled={isSubmitting || totalAllocated === '0'}
                className="w-full font-bold h-10"
              >
                {isSubmitting ? 'جاري تسجيل التحصيل المالي...' : `تأكيد تحصيل ${totalAllocated} ج.م`}
              </Button>
            </CardContent>
          </Card>
        )}
      </DialogContent>
      <DialogFooter>
        <DialogCancelButton onClick={() => onOpenChange(false)}>
          إغلاق
        </DialogCancelButton>
      </DialogFooter>
    </Dialog>
  )
}
