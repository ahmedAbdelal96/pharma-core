import { useEffect, useMemo, useState } from 'react'
import { AlertCircle, Banknote, CheckCircle2, CreditCard, Plus, Split, Trash2, WalletCards } from 'lucide-react'
import { Badge, Button, Card, CardContent, CardHeader, CardTitle, Combobox, Input, MoneyDisplay } from '@/common/components'
import { useQuery } from '@tanstack/react-query'
import { salesApi } from '../services/sales.api'
import { useCurrentUser } from '@/modules/identity'
import type { SaleSettlementAllocation, SaleTenderMethod } from '../types/sales.types'
import { compareExact, percentageExact, subtractExact, sumExact } from '../utils/exact-money'

interface PaymentPanelProps {
  readonly storeId: string
  readonly customerId?: string
  readonly customerName?: string
  readonly customerCreditEligible?: boolean
  readonly totalText: string
  readonly onChange: (allocations: SaleSettlementAllocation[], isValid: boolean, cashReceivedText?: string | null) => void
  readonly disabled?: boolean
  /** Parent-driven default: customer selected -> Credit, cleared -> CashDrawer. */
  readonly preferredMethod?: { readonly method: SaleTenderMethod; readonly nonce: number }
}

const methods: { value: SaleTenderMethod; label: string; icon: typeof Banknote }[] = [
  { value: 'CashDrawer', label: 'درج النقدية', icon: Banknote },
  { value: 'InstaPay', label: 'Instapay', icon: CreditCard },
  { value: 'VodafoneCash', label: 'Vodafone Cash', icon: WalletCards },
  { value: 'Credit', label: 'آجل', icon: CreditCard },
]

export function PaymentPanel({
  storeId,
  customerId,
  customerName,
  customerCreditEligible,
  totalText,
  onChange,
  disabled = false,
  preferredMethod,
}: PaymentPanelProps) {
  const [isMixed, setIsMixed] = useState(false)
  const [singleMethod, setSingleMethod] = useState<SaleTenderMethod>('CashDrawer')
  const [tenderedCash, setTenderedCash] = useState('')
  const [singleAccountId, setSingleAccountId] = useState<string | null>(null)
  const [singleReference, setSingleReference] = useState('')
  const [singleCustomerFeeAccepted, setSingleCustomerFeeAccepted] = useState(false)
  const [singleFeeOverrideText, setSingleFeeOverrideText] = useState('')
  const [singleFeeOverrideReason, setSingleFeeOverrideReason] = useState('')

  // Mixed mode state
  const [mixedAllocations, setMixedAllocations] = useState<SaleSettlementAllocation[]>([])

  const context = useQuery({
    queryKey: ['cash-financial', 'checkout-context', storeId],
    queryFn: () => salesApi.checkoutContext(storeId),
    enabled: Boolean(storeId),
  })
  const canOverrideFee = useCurrentUser().data?.permissions.includes('cash.payment-fee.override') ?? false

  // Selecting a customer defaults the sale to credit; clearing the customer
  // returns it to the cash drawer. The employee can still change it after.
  useEffect(() => {
    if (!preferredMethod) return
    setIsMixed(false)
    setSingleMethod(preferredMethod.method)
    if (preferredMethod.method === 'Credit') {
      onChange(
        [{ method: 'Credit', amountText: totalText }],
        Boolean(customerId && customerCreditEligible && totalText && totalText !== '0'),
        null,
      )
    } else if (preferredMethod.method === 'CashDrawer') {
      onChange([], true, tenderedCash.trim() || null)
    }
    // Only the nonce identifies a new parent default; total/customer changes
    // are handled by the propagation effect below.
  }, [preferredMethod?.nonce])

  // Filter accounts strictly by method type
  const filterAccountsByMethod = (targetMethod: SaleTenderMethod) => {
    if (!context.data?.accounts) return []
    return context.data.accounts
      .filter((acc) => acc.type === targetMethod)
      .map((acc) => ({
        value: acc.id,
        label: acc.name,
        description: acc.externalReferenceMasked ?? acc.type,
        badge: acc.isDefault ? 'افتراضي' : undefined,
      }))
  }

  const singleAccountOptions = useMemo(() => {
    return filterAccountsByMethod(singleMethod)
  }, [context.data?.accounts, singleMethod])

  const selectedAccount = context.data?.accounts.find((account) => account.id === singleAccountId)
    ?? context.data?.accounts.find((account) => account.type === singleMethod && account.isDefault)
  const feeFor = (account: NonNullable<typeof selectedAccount> | undefined, amountText: string) => {
    if (!account || account.paymentFeeMode === 'None' || !account.paymentFeeMode) return '0'
    try {
      let fee = account.paymentFeeMode === 'Fixed' ? (account.paymentFeeValueText || '0') : percentageExact(amountText, account.paymentFeeValueText || '0')
      if (compareExact(fee, '0') > 0 && account.paymentFeeMinimumText && compareExact(fee, account.paymentFeeMinimumText) < 0) fee = account.paymentFeeMinimumText
      if (account.paymentFeeMaximumText && compareExact(fee, account.paymentFeeMaximumText) > 0) fee = account.paymentFeeMaximumText
      return fee
    } catch { return '0' }
  }
  const singleFeeText = singleFeeOverrideText.trim() || feeFor(selectedAccount, totalText)
  const singleCustomerFee = Boolean(selectedAccount?.paymentFeeBearer === 'Customer' && selectedAccount.allowCustomerFee && singleMethod !== 'Credit')
  const cashRequiredText = singleCustomerFee ? sumExact([totalText, singleFeeText]) : totalText

  // Select default account when switching methods
  useEffect(() => {
    if (!context.data?.accounts) return
    const matching = context.data.accounts.filter((acc) => acc.type === singleMethod)
    const defaults = matching.filter((acc) => acc.isDefault)
    const defaultAcc = defaults.length === 1 ? defaults[0] : matching.length === 1 ? matching[0] : undefined
    setSingleAccountId(defaultAcc?.id ?? null)
  }, [singleMethod, context.data?.accounts])

  useEffect(() => { setSingleCustomerFeeAccepted(false) }, [singleMethod, singleAccountId])

  // Calculate change for cash
  const cashValidation = useMemo(() => {
    if (singleMethod !== 'CashDrawer' || !tenderedCash.trim()) return { valid: true, insufficient: false }
    try {
      return { valid: true, insufficient: compareExact(tenderedCash, cashRequiredText) < 0 }
    } catch {
      return { valid: false, insufficient: false }
    }
  }, [singleMethod, tenderedCash, cashRequiredText])

  const changeDue = useMemo(() => {
    if (singleMethod !== 'CashDrawer' || !tenderedCash.trim() || !cashValidation.valid || cashValidation.insufficient) return null
    return subtractExact(tenderedCash, cashRequiredText)
  }, [singleMethod, tenderedCash, cashRequiredText, cashValidation])

  // Mixed mode calculations
  const mixedSum = useMemo(() => {
    return sumExact(mixedAllocations.map((a) => a.amountText || '0'))
  }, [mixedAllocations])

  const mixedRemaining = useMemo(() => {
    return subtractExact(totalText, mixedSum)
  }, [totalText, mixedSum])

  const isMixedBalanced = useMemo(() => {
    return compareExact(mixedSum, totalText) === 0
  }, [mixedSum, totalText])

  // Propagate allocations to parent
  useEffect(() => {
    if (disabled || !totalText || totalText === '0') {
      onChange([], true, null)
      return
    }

    if (!isMixed) {
      if (singleMethod === 'CashDrawer') {
        // Empty allocations array in backend signals full cash to default drawer
        if (singleCustomerFee || singleFeeOverrideText.trim()) onChange([{ method: 'CashDrawer', amountText: totalText, acceptCustomerFee: singleCustomerFeeAccepted, feeOverrideText: singleFeeOverrideText.trim() || null, feeOverrideReason: singleFeeOverrideText.trim() ? singleFeeOverrideReason.trim() || null : null }], cashValidation.valid && !cashValidation.insufficient && (!singleCustomerFee || singleCustomerFeeAccepted) && (!singleFeeOverrideText.trim() || Boolean(singleFeeOverrideReason.trim())), tenderedCash.trim() || null)
        else onChange([], cashValidation.valid && !cashValidation.insufficient, tenderedCash.trim() || null)
      } else if (singleMethod === 'Credit') {
        const isValid = Boolean(customerId && customerCreditEligible)
        onChange([{ method: 'Credit', amountText: totalText }], isValid, null)
      } else {
        // Digital method: requires accountId
        const isValid = Boolean(singleAccountId) && (!singleCustomerFee || singleCustomerFeeAccepted) && (!singleFeeOverrideText.trim() || Boolean(singleFeeOverrideReason.trim()))
        onChange(
          [
            {
              method: singleMethod,
              amountText: totalText,
              accountId: singleAccountId,
              operatorReference: singleReference.trim() || null,
              acceptCustomerFee: singleCustomerFeeAccepted,
              feeOverrideText: singleFeeOverrideText.trim() || null,
              feeOverrideReason: singleFeeOverrideText.trim() ? singleFeeOverrideReason.trim() || null : null,
            },
          ],
          isValid,
          null
        )
      }
    } else {
      // Mixed allocations
      const hasInvalidRows = mixedAllocations.some((row) => {
        if (!row.amountText || row.amountText === '0' || row.amountText.startsWith('-')) return true
        if (row.method === 'Credit' && (!customerId || !customerCreditEligible)) return true
        if ((row.method === 'InstaPay' || row.method === 'Wallet' || row.method === 'VodafoneCash') && !row.accountId) return true
        const account = context.data?.accounts.find((candidate) => candidate.id === row.accountId) ?? context.data?.accounts.find((candidate) => candidate.type === row.method && candidate.isDefault)
        if (account?.paymentFeeBearer === 'Customer' && account.allowCustomerFee && !row.acceptCustomerFee) return true
        if (row.feeOverrideText?.trim() && !row.feeOverrideReason?.trim()) return true
        return false
      })
      const isValid = isMixedBalanced && !hasInvalidRows && mixedAllocations.length > 0
      const sanitized = mixedAllocations.map((row) => ({
        ...row,
        accountId: row.method === 'CashDrawer' || row.method === 'Credit' ? null : row.accountId,
      }))
      onChange(sanitized, isValid, null)
    }
  }, [
    isMixed,
    singleMethod,
    singleAccountId,
    singleReference,
    singleCustomerFeeAccepted,
    singleFeeOverrideText,
    singleFeeOverrideReason,
    totalText,
    customerId,
    customerCreditEligible,
    mixedAllocations,
    context.data?.accounts,
    isMixedBalanced,
    cashValidation,
    singleCustomerFee,
    tenderedCash,
    disabled,
    onChange,
  ])

  const handleAddMixedRow = (targetMethod: SaleTenderMethod) => {
    const matching = context.data?.accounts.filter((acc) => acc.type === targetMethod) ?? []
    const defaults = matching.filter((acc) => acc.isDefault)
    const defaultAcc = defaults.length === 1 ? defaults[0] : matching.length === 1 ? matching[0] : undefined

    const remainingToAllocate = compareExact(mixedRemaining, '0') > 0 ? mixedRemaining : '0'

    setMixedAllocations((prev) => [
      ...prev,
      {
        method: targetMethod,
        amountText: remainingToAllocate,
        accountId: targetMethod === 'CashDrawer' || targetMethod === 'Credit' ? null : (defaultAcc?.id ?? null),
        operatorReference: null,
        acceptCustomerFee: false,
      },
    ])
  }

  const handleSingleMethodSelect = (method: SaleTenderMethod) => {
    setSingleMethod(method)
    // Propagate the selected credit tender in the click event as well as the
    // effect below. Cashier F9 can be pressed immediately after the selection;
    // the checkout owner must not see the previous cash allocation during the
    // effect scheduling gap.
    if (method === 'Credit') {
      onChange(
        [{ method: 'Credit', amountText: totalText }],
        Boolean(customerId && customerCreditEligible && totalText && totalText !== '0'),
        null
      )
    }
  }

  const handleRemoveMixedRow = (index: number) => {
    setMixedAllocations((prev) => prev.filter((_, i) => i !== index))
  }

  const handleUpdateMixedRow = (index: number, updates: Partial<SaleSettlementAllocation>) => {
    setMixedAllocations((prev) =>
      prev.map((row, i) => (i === index ? { ...row, ...updates } : row))
    )
  }

  return (
    <Card className="border-primary/20 shadow-xs" dir="rtl">
      <CardHeader className="pb-3">
        <div className="flex items-center justify-between">
          <CardTitle className="text-base font-bold flex items-center gap-2">
            <Banknote className="size-4.5 text-primary" />
            <span>طريقة السداد والتحصيل</span>
          </CardTitle>
          <Button
            type="button"
            variant="ghost"
            size="sm"
            className="text-xs font-semibold gap-1.5 h-8 text-primary hover:text-primary-hover"
            onClick={() => {
              if (!isMixed) {
                // Initialize mixed with current method and total
                setMixedAllocations([
                  {
                    method: singleMethod,
                    amountText: totalText,
                    accountId: singleMethod === 'CashDrawer' || singleMethod === 'Credit' ? null : singleAccountId,
                    operatorReference: singleReference.trim() || null,
                    acceptCustomerFee: singleCustomerFeeAccepted,
                    feeOverrideText: singleFeeOverrideText.trim() || null,
                    feeOverrideReason: singleFeeOverrideText.trim() ? singleFeeOverrideReason.trim() || null : null,
                  },
                ])
                setIsMixed(true)
              } else {
                setIsMixed(false)
              }
            }}
            disabled={disabled}
          >
            <Split className="size-3.5" />
            <span>{isMixed ? 'العودة للدفع البسيط' : 'سداد مركب (متعدد)'}</span>
          </Button>
        </div>
      </CardHeader>
      <CardContent className="space-y-4">
        {!isMixed ? (
          /* Simple Single Payment Mode */
          <div className="space-y-3.5">
            <div className="grid grid-cols-2 gap-2 sm:grid-cols-4">
              {methods.map(({ value, label, icon: Icon }) => (
                <Button
                  key={value}
                  type="button"
                  variant={singleMethod === value ? 'default' : 'outline'}
                  className="h-10 text-xs font-bold gap-2"
                  onClick={() => handleSingleMethodSelect(value)}
                  disabled={disabled}
                >
                  <Icon className="size-4" />
                  <span>{label}</span>
                </Button>
              ))}
            </div>

            {singleMethod === 'CashDrawer' && (
              <div className="rounded-xl border border-emerald-200 bg-emerald-50/60 dark:border-emerald-950 dark:bg-emerald-950/20 p-3.5 space-y-2.5">
                <div className="flex items-center justify-between text-xs">
                  <span className="font-semibold text-emerald-800 dark:text-emerald-300 flex items-center gap-1.5">
                    <CheckCircle2 className="size-4 text-emerald-600" />
                    تحصيل نقدي مباشر على درج النقدية
                  </span>
                  <Badge variant="success">افتراضي</Badge>
                </div>
                <div className="grid grid-cols-2 gap-3 pt-1">
                  <label className="space-y-1 text-xs font-semibold text-slate-700 dark:text-slate-300">
                    <span>المبلغ المستلم (كاش)</span>
                    <Input
                      value={tenderedCash}
                      onChange={(e) => setTenderedCash(e.target.value)}
                      placeholder={cashRequiredText}
                      inputMode="decimal"
                      className="bg-white dark:bg-slate-900 font-mono font-bold text-sm"
                    />
                  </label>
                  <div className="space-y-1 text-xs">
                    <span className="font-semibold text-slate-700 dark:text-slate-300">الباقي للعميل</span>
                    <div className="flex h-9 items-center px-3 rounded-lg border bg-white dark:bg-slate-900 text-sm font-black text-emerald-600 dark:text-emerald-400">
                      {changeDue !== null ? (
                        <MoneyDisplay value={changeDue} currency="EGP" size="sm" />
                      ) : (
                        <span className="text-muted-foreground font-normal">--</span>
                      )}
                    </div>
                    {!cashValidation.valid && <p className="mt-1 text-[11px] font-bold text-destructive">اكتب مبلغًا نقديًا صحيحًا.</p>}
                    {cashValidation.insufficient && <p className="mt-1 text-[11px] font-bold text-destructive">المبلغ المستلم أقل من الإجمالي.</p>}
                  </div>
                </div>

                {singleCustomerFee && <div className="rounded-md border border-amber-200 bg-amber-50 p-2 text-xs">
                  <p>رسوم التحصيل على العميل: <MoneyDisplay value={singleFeeText} currency="EGP" size="sm" /> · المطلوب نقدًا <MoneyDisplay value={cashRequiredText} currency="EGP" size="sm" /></p>
                  <label className="mt-2 flex items-center gap-2"><input type="checkbox" checked={singleCustomerFeeAccepted} onChange={(event) => setSingleCustomerFeeAccepted(event.target.checked)} disabled={disabled} />تم إبلاغ العميل ووافق على الرسوم</label>
                </div>}
                {canOverrideFee && selectedAccount && <div className="grid gap-2 sm:grid-cols-2"><Input aria-label="تجاوز رسوم الدفع" inputMode="decimal" value={singleFeeOverrideText} onChange={(event) => setSingleFeeOverrideText(event.target.value)} placeholder="رسوم مختلفة (اختياري)" disabled={disabled} /><Input aria-label="سبب تجاوز رسوم الدفع" value={singleFeeOverrideReason} onChange={(event) => setSingleFeeOverrideReason(event.target.value)} placeholder="سبب التجاوز" disabled={disabled || !singleFeeOverrideText.trim()} /></div>}

                {/* Quick Cash Denominations */}
                <div className="flex flex-wrap items-center gap-1.5 pt-1">
                  <span className="text-[11px] text-muted-foreground font-medium">سريع:</span>
                  <Button
                    type="button"
                    variant="outline"
                    size="sm"
                    className="h-6 px-2 text-[11px] font-mono font-bold"
                    onClick={() => setTenderedCash(cashRequiredText)}
                  >
                    بالضبط
                  </Button>
                  {['50', '100', '200', '500'].map((amt) => {
                    if (compareExact(amt, cashRequiredText) < 0) return null
                    return (
                      <Button
                        key={amt}
                        type="button"
                        variant="outline"
                        size="sm"
                        className="h-6 px-2 text-[11px] font-mono font-bold hover:bg-emerald-50 hover:text-emerald-700 hover:border-emerald-300"
                        onClick={() => setTenderedCash(amt)}
                      >
                        {amt} ج.م
                      </Button>
                    )
                  })}
                </div>
              </div>
            )}

            {(singleMethod === 'InstaPay' || singleMethod === 'VodafoneCash') && (
              <div className="space-y-3 rounded-xl border border-slate-200 dark:border-slate-800 bg-slate-50 dark:bg-slate-900/40 p-3.5">
                <div className="grid gap-3 sm:grid-cols-2">
                  <label className="space-y-1 text-xs font-semibold">
                    <span>حساب التحصيل ({singleMethod === 'InstaPay' ? 'Instapay' : 'Vodafone Cash'})</span>
                    <Combobox
                      value={singleAccountId}
                      onChange={setSingleAccountId}
                      options={singleAccountOptions}
                      placeholder={
                        context.isLoading
                          ? 'جاري تحميل الحسابات...'
                          : singleAccountOptions.length === 0
                          ? `لا يوجد حساب ${singleMethod === 'InstaPay' ? 'Instapay' : 'Vodafone Cash'} نشط`
                          : 'اختر حساب الاستلام'
                      }
                      disabled={context.isLoading || singleAccountOptions.length === 0 || disabled}
                    />
                  </label>
                  <label className="space-y-1 text-xs font-semibold">
                    <span>رقم المرجع / العملية</span>
                    <Input
                      value={singleReference}
                      onChange={(e) => setSingleReference(e.target.value)}
                      placeholder="رقم التحويل أو العملية"
                      disabled={disabled}
                    />
                  </label>
                </div>
                {selectedAccount && (
                  <p className="text-xs font-bold text-emerald-700">
                    الفلوس هتروح لحساب: {selectedAccount.name}
                    {selectedAccount.externalReferenceMasked ? ` (${selectedAccount.externalReferenceMasked})` : ''}
                  </p>
                )}
                {singleAccountOptions.length === 0 && !context.isLoading && (
                  <p className="text-xs text-destructive font-medium flex items-center gap-1.5">
                    <AlertCircle className="size-3.5" />
                    لازم تضيف حساب نشط بالاسم ده من شاشة الحسابات المالية الأول، عشان نعرف الفلوس راحت فين.
                  </p>
                )}
                {singleCustomerFee && <div className="rounded-md border border-amber-200 bg-amber-50 p-2 text-xs">
                  <p>رسوم التحصيل على العميل: <MoneyDisplay value={singleFeeText} currency="EGP" size="sm" /></p>
                  <label className="mt-2 flex items-center gap-2"><input type="checkbox" checked={singleCustomerFeeAccepted} onChange={(event) => setSingleCustomerFeeAccepted(event.target.checked)} disabled={disabled} />تم إبلاغ العميل ووافق على الرسوم</label>
                </div>}
                {canOverrideFee && selectedAccount && <div className="grid gap-2 sm:grid-cols-2"><Input aria-label="تجاوز رسوم الدفع" inputMode="decimal" value={singleFeeOverrideText} onChange={(event) => setSingleFeeOverrideText(event.target.value)} placeholder="رسوم مختلفة (اختياري)" disabled={disabled} /><Input aria-label="سبب تجاوز رسوم الدفع" value={singleFeeOverrideReason} onChange={(event) => setSingleFeeOverrideReason(event.target.value)} placeholder="سبب التجاوز" disabled={disabled || !singleFeeOverrideText.trim()} /></div>}
              </div>
            )}

            {singleMethod === 'Credit' && (
              <div className="rounded-xl border border-amber-200 bg-amber-50/60 dark:border-amber-950 dark:bg-amber-950/20 p-3.5 space-y-2">
                <span className="text-xs font-bold text-amber-800 dark:text-amber-300 flex items-center gap-1.5">
                  <AlertCircle className="size-4 text-amber-600" />
                  تسجيل الفاتورة آجل على حساب العميل
                </span>
                {!customerId ? (
                  <p className="text-xs text-destructive font-bold">
                    يجب اختيار عميل من قسم العميل أعلاه لتسجيل البيع الآجل.
                  </p>
                ) : !customerCreditEligible ? (
                  <p className="text-xs text-destructive font-bold">
                    العميل {customerName} غير مؤهل للتعامل الآجل أو تجاوز حد الائتمان.
                  </p>
                ) : (
                  <p className="text-xs text-muted-foreground">
                    سيتم ترحيل كامل قيمة الفاتورة ({totalText} ج.م) لحساب العميل: <span className="font-bold text-foreground">{customerName}</span>
                  </p>
                )}
              </div>
            )}
          </div>
        ) : (
          /* Mixed Settlement Mode */
          <div className="space-y-3">
            <div className="flex items-center justify-between pb-1 border-b border-slate-100 dark:border-slate-800">
              <span className="text-xs font-bold">توزيع الدفع على أكثر من وسيلة</span>
              <div className="flex gap-1.5">
                {methods.map(({ value, label }) => (
                  <Button
                    key={value}
                    type="button"
                    variant="outline"
                    size="sm"
                    className="h-7 text-xs font-semibold px-2"
                    onClick={() => handleAddMixedRow(value)}
                    disabled={disabled}
                  >
                    <Plus className="size-3" />
                    <span>{label}</span>
                  </Button>
                ))}
              </div>
            </div>

            {mixedAllocations.length === 0 ? (
              <p className="text-xs text-muted-foreground text-center py-4">
                اضغط على إحدى وسائل الدفع بالأعلى لإضافة سطر تحصيل.
              </p>
            ) : (
              <div className="space-y-2.5">
                {mixedAllocations.map((row, index) => {
                  const rowAccounts = filterAccountsByMethod(row.method)
                  const rowAccount = context.data?.accounts.find((account) => account.id === row.accountId) ?? context.data?.accounts.find((account) => account.type === row.method && account.isDefault)
                  const rowCustomerFee = rowAccount?.paymentFeeBearer === 'Customer' && rowAccount.allowCustomerFee && row.method !== 'Credit'
                  const rowFeeText = feeFor(rowAccount, row.amountText || '0')
                  return (
                    <div
                      key={index}
                      className="flex flex-col sm:flex-row items-stretch sm:items-center gap-2 p-2.5 rounded-lg border border-slate-200 dark:border-slate-800 bg-white dark:bg-slate-900"
                    >
                      <Badge variant="secondary" className="w-24 justify-center shrink-0">
                        {methods.find((m) => m.value === row.method)?.label}
                      </Badge>

                      <div className="w-32 shrink-0">
                        <Input
                          value={row.amountText}
                          onChange={(e) => handleUpdateMixedRow(index, { amountText: e.target.value })}
                          placeholder="المبلغ"
                          inputMode="decimal"
                          className="h-8 text-xs font-bold text-center"
                          disabled={disabled}
                        />
                      </div>

                      {(row.method === 'InstaPay' || row.method === 'Wallet' || row.method === 'VodafoneCash') && (
                        <div className="flex-1 min-w-[150px]">
                          <Combobox
                            value={row.accountId ?? null}
                            onChange={(val) => handleUpdateMixedRow(index, { accountId: val })}
                            options={rowAccounts}
                            placeholder="اختر الحساب"
                            disabled={disabled || rowAccounts.length === 0}
                          />
                        </div>
                      )}

                      {(row.method === 'InstaPay' || row.method === 'Wallet' || row.method === 'VodafoneCash') && rowAccount && (
                        <span className="text-[11px] font-semibold text-emerald-700">الحساب: {rowAccount.name}</span>
                      )}
                      {row.method === 'Credit' && (
                        <div className="flex-1 text-xs text-muted-foreground px-2">
                          {customerId && customerCreditEligible ? `على حساب: ${customerName}` : 'يتطلب عميل مؤهل'}
                        </div>
                      )}

                      {row.method === 'CashDrawer' && (
                        <div className="flex-1 text-xs text-muted-foreground px-2">
                          درج النقدية {rowCustomerFee && <span className="text-amber-700">· رسوم العميل {rowFeeText}</span>}
                        </div>
                      )}

                      {rowCustomerFee && <label className="flex items-center gap-2 text-[11px] text-amber-800"><input type="checkbox" checked={row.acceptCustomerFee ?? false} onChange={(event) => handleUpdateMixedRow(index, { acceptCustomerFee: event.target.checked })} disabled={disabled} />موافقة العميل</label>}
                      {canOverrideFee && rowAccount && <div className="grid w-full gap-1 sm:w-48"><Input aria-label={`تجاوز الرسوم ${index + 1}`} inputMode="decimal" value={row.feeOverrideText ?? ''} onChange={(event) => handleUpdateMixedRow(index, { feeOverrideText: event.target.value || null })} placeholder="رسوم مختلفة" disabled={disabled} /><Input aria-label={`سبب تجاوز الرسوم ${index + 1}`} value={row.feeOverrideReason ?? ''} onChange={(event) => handleUpdateMixedRow(index, { feeOverrideReason: event.target.value || null })} placeholder="سبب التجاوز" disabled={disabled || !row.feeOverrideText?.trim()} /></div>}

                      <Button
                        type="button"
                        variant="ghost"
                        size="sm"
                        className="size-8 p-0 text-destructive self-end sm:self-center shrink-0"
                        onClick={() => handleRemoveMixedRow(index)}
                        disabled={disabled}
                        aria-label="حذف وسيلة الدفع"
                      >
                        <Trash2 className="size-3.5" />
                      </Button>
                    </div>
                  )
                })}
              </div>
            )}

            {/* Mixed summary & balancing indicator */}
            <div className="flex items-center justify-between p-2.5 rounded-lg bg-slate-50 dark:bg-slate-900/60 border border-slate-200 dark:border-slate-800 text-xs">
              <div>
                <span className="font-semibold text-muted-foreground">الموزع: </span>
                <span className="font-bold text-foreground">{mixedSum} ج.م</span>
              </div>
              <div>
                <span className="font-semibold text-muted-foreground">المتبقي: </span>
                <span className={compareExact(mixedRemaining, '0') === 0 ? 'font-bold text-emerald-600' : 'font-bold text-rose-600'}>
                  {mixedRemaining} ج.م
                </span>
              </div>
            </div>
          </div>
        )}
      </CardContent>
    </Card>
  )
}
