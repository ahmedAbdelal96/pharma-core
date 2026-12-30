import { useMemo, useState } from 'react'
import { useQuery, useQueryClient } from '@tanstack/react-query'
import { Badge, Button, Card, CardContent, CardHeader, CardTitle, Combobox, FormField, Input, PageHeader } from '@/common/components'
import { customersApi } from '@/modules/customers/public'
import { suppliersApi } from '@/modules/suppliers-purchases/public'
import { usePharmacyTime } from '@/modules/platform'
import { cashFinancialApi } from '../services/cash-financial.api'
import { useCurrentUser } from '@/modules/identity'
import type { CashOperation, FinancialAccountType, OpeningTarget } from '../types/cash-financial.types'
import { balanceAfterCollection, describeSignedBalance, financialAccountOptionDescription, isPositiveMoneyText } from '../utils/financial-labels'
import { useCustomerBalance } from '../hooks/use-cash-financial'
import { compareExact } from '@/common/utils/exact-money'
import { formatDecimalDisplay } from '@/common/utils/decimal-parser'

const idempotency = () => crypto.randomUUID()
const isTenderType = (type: FinancialAccountType): type is 'CashDrawer' | 'InstaPay' | 'VodafoneCash' | 'Wallet' => ['CashDrawer', 'InstaPay', 'VodafoneCash', 'Wallet'].includes(type)

export function FinancialOperationsPage() {
  const cache = useQueryClient()
  const currentUser = useCurrentUser()
  const canManageOwnerCapital = new Set(currentUser.data?.permissions ?? []).has('cash.owner-capital.manage')
  const pharmacyTime = usePharmacyTime()
  const accountsQuery = useQuery({ queryKey: ['cash-financial', 'accounts', 'operations'], queryFn: () => cashFinancialApi.accounts({ page: 1, pageSize: 100 }) })
  const suppliersQuery = useQuery({ queryKey: ['suppliers', 'finance-picker'], queryFn: () => suppliersApi.query({ page: 1, pageSize: 100 }) })
  const customersQuery = useQuery({ queryKey: ['customers', 'finance-picker'], queryFn: () => customersApi.list({ page: 1, pageSize: 100, activeOnly: true }) })
  const openingsQuery = useQuery({ queryKey: ['cash-financial', 'opening-balances'], queryFn: () => cashFinancialApi.openingBalances('PendingApproval') })
  const accounts = accountsQuery.data?.items ?? []
  const suppliers = suppliersQuery.data?.items ?? []
  const customers = customersQuery.data?.items ?? []
  const [tab, setTab] = useState<'cash' | 'customer' | 'supplier' | 'opening'>('cash')
  const [message, setMessage] = useState('')
  const [accountId, setAccountId] = useState('')
  const [destinationId, setDestinationId] = useState('')
  const [operation, setOperation] = useState<CashOperation>('Deposit')
  const [amount, setAmount] = useState('')
  const [reason, setReason] = useState('')
  const [customerId, setCustomerId] = useState('')
  const [supplierId, setSupplierId] = useState('')
  const [targetType, setTargetType] = useState<OpeningTarget>('CashAccount')
  const [targetId, setTargetId] = useState('')
  const [effectiveDate, setEffectiveDate] = useState('')
  const businessDate = effectiveDate || pharmacyTime.data?.businessDate || ''
  const selectedAccount = accounts.find((x) => x.id === accountId)
  const accountOptions = useMemo(() => accounts.filter((x) => x.isActive).map((x) => ({ value: x.id, label: x.name, description: financialAccountOptionDescription(x) })), [accounts])
  const tenderAccountOptions = useMemo(() => accounts.filter((x) => x.isActive && isTenderType(x.type)).map((x) => ({ value: x.id, label: x.name, description: financialAccountOptionDescription(x) })), [accounts])
  const customerBalance = useCustomerBalance(tab === 'customer' && customerId ? customerId : undefined)
  const customerBefore = customerBalance.data ? describeSignedBalance(customerBalance.data.signedBalanceText) : null
  const customerAfter = customerBalance.data && isPositiveMoneyText(amount) ? balanceAfterCollection(customerBalance.data.signedBalanceText, amount.trim()) : null
  const targetOptions = targetType === 'CashAccount' ? accountOptions : targetType === 'Customer' ? customers.map((x) => ({ value: x.id, label: x.nameAr, description: x.code })) : suppliers.map((x) => ({ value: x.id, label: x.nameAr, description: x.code }))

  async function submitCash() {
    setMessage('')
    try { const result = await cashFinancialApi.postMovement({ accountId, destinationAccountId: operation === 'Transfer' ? destinationId : null, operation, amountText: amount, reason, idempotencyKey: idempotency() }); setMessage(`تم تسجيل الحركة (${result.movementIds.length})`); setAmount(''); setReason(''); await cache.invalidateQueries({ queryKey: ['cash-financial'] }) }
    catch (error) { setMessage(error instanceof Error ? error.message : 'تعذر تسجيل الحركة') }
  }
  async function submitSupplierPayment() {
    if (!selectedAccount || !supplierId || !isTenderType(selectedAccount.type)) return
    try { await cashFinancialApi.paySupplier(supplierId, { storeLocationId: selectedAccount.storeLocationId, method: selectedAccount.type, accountId: selectedAccount.id, amountText: amount, idempotencyKey: idempotency() }); setMessage('تم تسجيل دفعة المورد'); setAmount(''); await cache.invalidateQueries({ queryKey: ['cash-financial'] }) }
    catch (error) { setMessage(error instanceof Error ? error.message : 'تعذر تسجيل الدفعة') }
  }
  async function refundSupplier() {
    if (!selectedAccount || !supplierId || !isTenderType(selectedAccount.type)) return
    try { await cashFinancialApi.refundSupplier(supplierId, { storeLocationId: selectedAccount.storeLocationId, method: selectedAccount.type, accountId: selectedAccount.id, amountText: amount, idempotencyKey: idempotency() }); setMessage('تم تسجيل رد المورد'); setAmount(''); await cache.invalidateQueries({ queryKey: ['cash-financial'] }) }
    catch (error) { setMessage(error instanceof Error ? error.message : 'تعذر تسجيل الرد') }
  }
  async function submitCollection() {
    if (!selectedAccount || !customerId || !isTenderType(selectedAccount.type)) { setMessage('اختار العميل وحساب الاستلام: درج الشغل أو إنستاباي أو فودافون كاش.'); return }
    if (!isPositiveMoneyText(amount)) { setMessage('اكتب مبلغ أكبر من صفر. المبلغ حر: جزئي أو كامل أو زيادة عن اللي عليه أو توريد مقدم.'); return }
    try { await customersApi.collect({ customerId, storeLocationId: selectedAccount.storeLocationId, amountText: amount.trim(), method: selectedAccount.type, accountId: selectedAccount.type === 'CashDrawer' ? null : selectedAccount.id, idempotencyKey: idempotency() }); setMessage(customerAfter ? `اتسجل المبلغ. حساب العميل بقى: ${customerAfter.text}.` : 'اتسجل المبلغ على حساب العميل.'); setAmount(''); await cache.invalidateQueries({ queryKey: ['cash-financial'] }); await cache.invalidateQueries({ queryKey: ['customers'] }) }
    catch (error) { setMessage(error instanceof Error ? error.message : 'تعذر تسجيل التحصيل') }
  }
  async function createOpening() {
    try { await cashFinancialApi.createOpeningBalance({ targetType, targetId, amountText: amount, effectiveDate: businessDate, reason, idempotencyKey: idempotency() }); setMessage('تم إرسال الرصيد للمراجعة والاعتماد'); setAmount(''); setReason(''); await cache.invalidateQueries({ queryKey: ['cash-financial', 'opening-balances'] }) }
    catch (error) { setMessage(error instanceof Error ? error.message : 'تعذر إرسال الرصيد') }
  }
  async function reconcile() {
    if (!accountId) return
    try { const result = await cashFinancialApi.reconcileCash({ accountId, businessDate, countedBalanceText: amount, reason }); setMessage(`فرق العهدة: ${result.varianceText} ج.م — سُجل للمراجعة دون تعديل الرصيد الدفتري`); setAmount('') }
    catch (error) { setMessage(error instanceof Error ? error.message : 'تعذرت المطابقة') }
  }

  return <div dir="rtl" className="space-y-5">
    <PageHeader title="الخزنة والحسابات" subtitle="تحصيلات ومدفوعات وحركات الخزنة ومراجعة الأرصدة الافتتاحية." />
    <div className="flex flex-wrap gap-2">{([['cash', 'حركة درج أو خزنة'], ['customer', 'تحصيل أو توريد عميل'], ['supplier', 'دفعة مورد'], ['opening', 'أرصدة ومطابقة']] as const).map(([key, title]) => <Button key={key} variant={tab === key ? 'default' : 'outline'} onClick={() => { setTab(key); setMessage('') }}>{title}</Button>)}</div>
    {message && <div role="status" className="rounded-lg border p-3 text-sm">{message}</div>}
    <Card><CardHeader><CardTitle>{tab === 'cash' ? 'حركة نقدية' : tab === 'customer' ? 'تحصيل أو توريد من عميل' : tab === 'supplier' ? 'سداد مورد' : 'الرصيد الافتتاحي ومطابقة العهدة'}</CardTitle></CardHeader><CardContent className="grid gap-4 md:grid-cols-2">
      {tab === 'opening' ? <>
        <FormField label="نوع الرصيد"><Combobox value={targetType} onChange={(v) => { const next = (v ?? 'CashAccount') as OpeningTarget; setTargetType(next); setTargetId('') }} options={[{ value: 'CashAccount', label: 'درج الشغل / الخزنة / حساب' }, { value: 'Customer', label: 'عميل' }, { value: 'Supplier', label: 'مورد' }]} /></FormField>
        <FormField label="الحساب أو الطرف"><Combobox value={targetId} onChange={(v) => setTargetId(v ?? '')} options={targetOptions} placeholder="اختر من القائمة" /></FormField>
        <FormField label="التاريخ"><Input type="date" value={businessDate} onChange={(e) => setEffectiveDate(e.target.value)} disabled={!businessDate} /></FormField>
        <FormField label="الرصيد بالجنيه" hint="الصفر المعتمد يختلف عن عدم وجود رصيد مُراجع."><Input inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} /></FormField>
        <FormField label="سبب الرصيد / مرجع المستند"><Input value={reason} onChange={(e) => setReason(e.target.value)} /></FormField>
        <Button onClick={createOpening} disabled={!businessDate || !targetId || !amount || !reason}>إرسال للاعتماد</Button>
        <section className="md:col-span-2 space-y-2"><h3 className="font-bold">أرصدة تنتظر الاعتماد</h3>{(openingsQuery.data ?? []).map((row) => <div key={row.id} className="flex flex-wrap items-center justify-between gap-2 rounded border p-3"><span>{row.targetType === 'CashAccount' ? 'درج أو خزنة أو حساب' : row.targetType === 'Customer' ? 'عميل' : 'مورد'} · {formatDecimalDisplay(row.amountText)} ج.م · {row.reason}</span><div className="flex gap-2"><Button size="sm" onClick={async () => { try { await cashFinancialApi.reviewOpeningBalance(row.id, 'approve'); setMessage('تم اعتماد الرصيد'); await cache.invalidateQueries({ queryKey: ['cash-financial', 'opening-balances'] }) } catch (e) { setMessage(e instanceof Error ? e.message : 'تعذر الاعتماد') } }}>اعتماد</Button><Button size="sm" variant="outline" onClick={async () => { try { await cashFinancialApi.reviewOpeningBalance(row.id, 'reject', 'غير معتمد بعد المراجعة'); await cache.invalidateQueries({ queryKey: ['cash-financial', 'opening-balances'] }) } catch (e) { setMessage(e instanceof Error ? e.message : 'تعذر الرفض') } }}>رفض</Button></div></div>)}</section>
      </> : <>
        {tab === 'customer' && <FormField label="العميل"><Combobox value={customerId} onChange={(v) => setCustomerId(v ?? '')} options={customers.map((x) => ({ value: x.id, label: x.nameAr, description: x.code }))} placeholder="ابحث عن العميل" /></FormField>}
        {tab === 'customer' && customerId && <div className="rounded-xl border bg-slate-50/70 p-3 text-sm dark:bg-slate-900/60" aria-live="polite">{customerBalance.isLoading ? 'جاري تحميل حساب العميل…' : customerBalance.isError ? 'تعذر تحميل حساب العميل.' : customerBefore ? <div className="flex flex-wrap items-center justify-between gap-2"><span>قبل: <strong>{customerBefore.text}</strong>{customerBalance.data?.creditLimitText ? ` · أقصى مبلغ عليه ${customerBalance.data.creditLimitText} ج.م` : ' · بدون حد'}<br />بعد: <strong>{customerAfter ? customerAfter.text : 'اكتب المبلغ وهيظهر الحساب بعدها'}</strong></span>{customerBefore.direction === 'Owes' && <Button type="button" size="sm" variant="outline" onClick={() => setAmount(customerBefore.amountText)}>سداد كامل ({customerBefore.amountText} ج.م)</Button>}</div> : null}</div>}
        {tab === 'supplier' && <FormField label="المورد"><Combobox value={supplierId} onChange={(v) => setSupplierId(v ?? '')} options={suppliers.map((x) => ({ value: x.id, label: x.nameAr, description: x.code }))} placeholder="ابحث عن المورد" /></FormField>}
        <FormField label={tab === 'cash' ? 'نوع الحركة' : 'حساب الاستلام / الصرف'}>{tab === 'cash' ? <Combobox value={operation} onChange={(v) => setOperation((v ?? 'Deposit') as CashOperation)} options={[{ value: 'Deposit', label: 'إيداع' }, { value: 'Withdrawal', label: 'سحب' }, ...(canManageOwnerCapital ? [{ value: 'OwnerContribution', label: 'مساهمة من المالك' }, { value: 'OwnerWithdrawal', label: 'سحب للمالك' }] : []), { value: 'Transfer', label: 'تحويل بين الحسابات' }]} /> : <Combobox value={accountId} onChange={(v) => setAccountId(v ?? '')} options={tenderAccountOptions} placeholder="درج الشغل أو إنستاباي أو فودافون كاش" />}</FormField>
        {tab === 'cash' && <FormField label="الحساب"><Combobox value={accountId} onChange={(v) => setAccountId(v ?? '')} options={accountOptions} placeholder="اختر الحساب" /></FormField>}
        {tab === 'cash' && operation === 'Transfer' && <FormField label="حساب الوجهة"><Combobox value={destinationId} onChange={(v) => setDestinationId(v ?? '')} options={accountOptions.filter((x) => x.value !== accountId)} /></FormField>}
        <FormField label="المبلغ بالجنيه"><Input inputMode="decimal" value={amount} onChange={(e) => setAmount(e.target.value)} /></FormField>
        {tab === 'cash' && <FormField label="البيان / السبب"><Input value={reason} onChange={(e) => setReason(e.target.value)} /></FormField>}
        <div className="flex flex-wrap gap-2">{tab === 'cash' ? <Button onClick={submitCash} disabled={!accountId || !amount || !reason || (operation === 'Transfer' && !destinationId)}>تسجيل الحركة</Button> : tab === 'customer' ? <Button onClick={submitCollection} disabled={!customerId || !accountId || !isPositiveMoneyText(amount)}>حفظ التحصيل أو التوريد</Button> : <><Button onClick={submitSupplierPayment} disabled={!supplierId || !accountId || !amount}>تسجيل الدفعة</Button><Button variant="outline" onClick={refundSupplier} disabled={!supplierId || !accountId || !amount}>استلام رد من المورد</Button></>}{tab === 'cash' && <Button variant="outline" onClick={reconcile} disabled={!businessDate || !accountId || !amount || !reason}>مطابقة العهدة بالرصيد المدخل</Button>}</div>
      </>}
    </CardContent></Card>
    {tab === 'supplier' && supplierId && <SupplierStatementCard supplierId={supplierId} />}
    {tab === 'cash' && accountId && <ReconciliationHistory accountId={accountId} />}
    {accountsQuery.isError && <Badge variant="destructive">تعذر تحميل الحسابات</Badge>}
  </div>
}

function SupplierStatementCard({ supplierId }: { supplierId: string }) {
  const statement = useQuery({ queryKey: ['cash-financial', 'supplier-statement', supplierId], queryFn: () => cashFinancialApi.supplierStatement(supplierId) })
  if (statement.isLoading) return <Card><CardContent className="p-4 text-sm text-muted-foreground">جاري تحميل حساب المورد…</CardContent></Card>
  if (statement.isError) return <Card><CardContent className="flex items-center justify-between gap-3 p-4 text-sm text-destructive">تعذر تحميل حساب المورد.<Button type="button" size="sm" variant="outline" onClick={() => void statement.refetch()}>إعادة المحاولة</Button></CardContent></Card>
  if (!statement.data) return null
  const balance = describeSignedBalance(statement.data.signedBalanceText, 'علينا له', 'لينا عنده')
  const overLimit = Boolean(statement.data.maxPayableLimit && balance.direction === 'Owes' && compareExact(balance.amountText, statement.data.maxPayableLimit) > 0)
  return <Card><CardHeader><CardTitle>حساب {statement.data.supplierNameAr}</CardTitle></CardHeader><CardContent>
    <div className="flex flex-wrap items-center justify-between gap-3">
      <p className="text-lg font-black">{balance.direction === 'Settled' ? 'خالص — مفيش علينا ولا لينا' : balance.text}</p>
      <p className="text-sm">أقصى مبلغ يبقى علينا له: <strong>{statement.data.maxPayableLimit ? `${statement.data.maxPayableLimit} ج.م` : 'بدون حد — الحساب مفتوح'}</strong>{overLimit && <Badge variant="destructive" className="ms-2">عدينا الحد المحدد</Badge>}</p>
    </div>
    <div className="mt-3 space-y-2">{statement.data.items.map((row) => <div key={row.id} className="flex justify-between rounded border p-2"><span>فاتورة {row.invoiceNumber ?? row.sourceDocumentId}</span><span>المتبقي {row.outstandingAmountText} ج.م</span></div>)}</div>
  </CardContent></Card>
}

function ReconciliationHistory({ accountId }: { accountId: string }) {
  const query = useQuery({ queryKey: ['cash-financial', 'reconciliations', accountId], queryFn: () => cashFinancialApi.reconciliations(accountId) })
  if (!query.data?.length) return null
  return <Card><CardHeader><CardTitle>مطابقات العهدة السابقة</CardTitle></CardHeader><CardContent className="space-y-2">{query.data.map((row) => <div key={row.id} className="flex flex-wrap justify-between gap-2 rounded border p-2 text-sm"><span>{row.businessDate} · الدفتري {row.bookBalanceText} · الفعلي {row.countedBalanceText}</span><span>الفرق {row.varianceText} ج.م · {row.reason}</span></div>)}</CardContent></Card>
}
