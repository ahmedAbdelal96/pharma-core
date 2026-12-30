import { useEffect, useMemo, useRef, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Badge, Button, Card, CardContent, CardHeader, CardTitle, Combobox, DataTable, Dialog, DialogCancelButton, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, FormField, Input, PageHeader, Pagination, SearchField } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { usePharmacyTime } from '@/modules/platform'
import { useCurrentUser } from '@/modules/identity'
import { cashFinancialApi } from '../services/cash-financial.api'
import type { FinancialAccount, FinancialCategory, FinancialCategoryKind, FinancialDocument, FinancialDocumentKind, RecurringExpenseOccurrence } from '../types/cash-financial.types'
import { expenseSourceAccounts, financialAccountOptionDescription, financialAccountTypeLabel, isPositiveMoneyText } from '../utils/financial-labels'
import { addExact, subtractExact } from '@/common/utils/exact-money'

type Tab = 'documents' | 'categories' | 'recurring'
const kindLabel: Record<FinancialDocumentKind, string> = { Expense: 'مصروف', OtherIncome: 'إيراد آخر' }
const statusLabel = { Draft: 'لسه ما اتسجلش', Posted: 'اتسجل', Reversed: 'اتعكس' } as const
const amount = (value: string) => <bdi dir="ltr" className="font-mono tabular-nums">{value} ج.م</bdi>

export function FinancialDocumentsPage() {
  const cache = useQueryClient()
  const pharmacyTime = usePharmacyTime()
  const [kind, setKind] = useState<FinancialDocumentKind>('Expense')
  const permissions = new Set(useCurrentUser().data?.permissions ?? [])
  const canRecord = permissions.has(kind === 'Expense' ? 'cash.expense.record' : 'cash.income.record')
  const canManageCategories = permissions.has('cash.expense.category.manage')
  const canManageRecurrence = permissions.has('cash.recurring.manage')
  const [tab, setTab] = useState<Tab>('documents')
  const [status, setStatus] = useState('')
  const [categoryId, setCategoryId] = useState('')
  const [accountId, setAccountId] = useState('')
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [search, setSearch] = useState('')
  const [page, setPage] = useState(1)
  const [notice, setNotice] = useState('')
  const [error, setError] = useState('')
  const [createOpen, setCreateOpen] = useState(false)
  const [categoryOpen, setCategoryOpen] = useState(false)
  const [recurringOpen, setRecurringOpen] = useState(false)
  const [reverseTarget, setReverseTarget] = useState<FinancialDocument | null>(null)
  const [reverseReason, setReverseReason] = useState('')
  const [occurrences, setOccurrences] = useState<RecurringExpenseOccurrence[]>([])
  const categoriesQuery = useQuery({ queryKey: ['cash-financial', 'categories', kind], queryFn: () => cashFinancialApi.categories({ kind, isActive: true, page: 1, pageSize: 100 }) })
  const accountsQuery = useQuery({ queryKey: ['cash-financial', 'accounts', 'documents'], queryFn: () => cashFinancialApi.accounts({ page: 1, pageSize: 100 }) })
  const documentsQuery = useQuery({ queryKey: ['cash-financial', 'documents', { kind, status, categoryId, accountId, from, to, search, page }], queryFn: () => cashFinancialApi.documents({ kind, status: status ? status as 'Draft' | 'Posted' | 'Reversed' : undefined, categoryId: categoryId || undefined, accountId: accountId || undefined, from: from || undefined, to: to || undefined, search: search.trim() || undefined, page, pageSize: 25 }), enabled: tab === 'documents' })
  const categories = categoriesQuery.data?.items ?? []
  const accounts = accountsQuery.data?.items ?? []
  const activeAccounts = accounts.filter(item => item.isActive)
  const categoryOptions = categories.map(item => ({ value: item.id, label: item.nameAr, description: item.isOperatingResult ? 'دخل تشغيلي' : undefined }))
  const accountOptions = activeAccounts.map(item => ({ value: item.id, label: item.name, description: financialAccountOptionDescription(item) }))

  const refresh = async () => {
    await Promise.all([cache.invalidateQueries({ queryKey: ['cash-financial', 'documents'] }), cache.invalidateQueries({ queryKey: ['cash-financial', 'accounts'] }), cache.invalidateQueries({ queryKey: ['cash-financial', 'movements'] }), cache.invalidateQueries({ queryKey: ['reports', 'financial'] })])
  }
  const postMutation = useMutation({ mutationFn: (id: string) => cashFinancialApi.postDocument(id), onSuccess: async () => { setNotice('اتسجل واتخصم من حسابه على طول.'); setError(''); await refresh() }, onError: (reason: Error) => setError(reason.message) })
  const reverseMutation = useMutation({ mutationFn: ({ id, reason }: { id: string; reason: string }) => cashFinancialApi.reverseDocument(id, { reason, idempotencyKey: crypto.randomUUID() }), onSuccess: async () => { setReverseTarget(null); setReverseReason(''); setNotice('اتعكس المستند بحركة عكس مرتبطة بالأصل.'); setError(''); await refresh() }, onError: (reason: Error) => setError(reason.message) })
  const reminderMutation = useMutation({ mutationFn: () => cashFinancialApi.generateRecurringReminders(pharmacyTime.data?.businessDate ?? ''), onSuccess: rows => { setOccurrences(rows); setNotice('اتحدثت التذكيرات فقط؛ مفيش أي مبلغ اتخصم من الحسابات.'); setError('') }, onError: (reason: Error) => setError(reason.message) })
  const createReminderDraft = useMutation({ mutationFn: async ({ id, accountId: selectedAccountId, amountText }: { id: string; accountId: string; amountText?: string }) => { const document = await cashFinancialApi.createDraftFromReminder(id, { accountId: selectedAccountId, amountText }); return document.status === 'Posted' ? document : cashFinancialApi.postDocument(document.id) }, onSuccess: async () => { setNotice('اتسجل المصروف واتخصم من حسابه على طول.'); await refresh(); await reminderMutation.mutateAsync() }, onError: (reason: Error) => setError(reason.message) })
  const tabs: readonly [Tab, string][] = [['documents', 'المصروفات والإيرادات'], ['categories', 'أنواع المصروفات'], ['recurring', 'المصروفات الدورية']]

  const columns = useMemo<ColumnDef<FinancialDocument>[]>(() => [
    { id: 'document', header: 'المستند', cell: ({ row }) => <span className="font-semibold"><bdi dir="ltr">{row.documentNumber}</bdi></span>, width: '140px' },
    { id: 'date', header: 'التاريخ', accessorKey: 'businessDate', width: '115px' },
    { id: 'description', header: 'البيان', cell: ({ row }) => <div><p>{row.description || row.categoryNameAr}</p>{row.beneficiary && <p className="text-xs text-muted-foreground">الجهة: {row.beneficiary}</p>}</div>, className: 'min-w-44 whitespace-normal' },
    { id: 'category', header: 'التصنيف', accessorKey: 'categoryNameAr', width: '150px' },
    { id: 'account', header: 'الحساب', accessorKey: 'accountName', width: '140px' },
    { id: 'amount', header: 'المبلغ', cell: ({ row }) => amount(row.amountText), align: 'end', width: '125px' },
    { id: 'status', header: 'الحالة', cell: ({ row }) => <Badge variant={row.status === 'Posted' ? 'success' : row.status === 'Reversed' ? 'outline' : 'warning'}>{statusLabel[row.status]}</Badge>, width: '90px' },
    { id: 'actions', header: 'إجراء', cell: ({ row }) => <div className="flex gap-1">{row.status === 'Draft' && permissions.has(row.kind === 'Expense' ? 'cash.expense.post' : 'cash.income.post') && <Button size="sm" onClick={() => postMutation.mutate(row.id)} disabled={postMutation.isPending}>تسجيله دلوقتي</Button>}{row.status === 'Posted' && permissions.has(row.kind === 'Expense' ? 'cash.expense.reverse' : 'cash.income.reverse') && <Button size="sm" variant="outline" onClick={() => setReverseTarget(row)}>عكس</Button>}</div>, width: '125px' },
  ], [postMutation.isPending, permissions])

  return <div dir="rtl" className="space-y-4">
    <PageHeader title="المصروفات والإيرادات" subtitle="المصروف بيتسجل ويتخصم من درج الشغل أو الخزنة في خطوة واحدة." primaryAction={canRecord ? { label: kind === 'Expense' ? 'مصروف جديد' : 'إيراد آخر جديد', onClick: () => setCreateOpen(true) } : undefined} />
    <nav className="flex flex-wrap gap-2" aria-label="المصروفات وأنواعها">{tabs.map(([id, label]) => <Button key={id} variant={tab === id ? 'default' : 'outline'} onClick={() => { setTab(id); setError(''); setNotice('') }}>{label}</Button>)}</nav>
    {notice && <div role="status" className="rounded-md border border-success/30 bg-success/5 px-3 py-2 text-sm">{notice}</div>}
    {error && <div role="alert" className="rounded-md border border-destructive/30 bg-destructive/5 px-3 py-2 text-sm text-destructive">{error}</div>}

    {tab === 'documents' && <>
      <div className="grid gap-2 rounded-lg border bg-card p-3 sm:grid-cols-2 lg:grid-cols-6">
        <FormField label="عرض"><Combobox value={kind} onChange={value => { setKind((value ?? 'Expense') as FinancialDocumentKind); setCategoryId(''); setPage(1) }} options={[{ value: 'Expense', label: 'مصروفات' }, { value: 'OtherIncome', label: 'إيراد آخر' }]} clearable={false}/></FormField>
        <FormField label="الحالة"><Combobox value={status || null} onChange={value => { setStatus(value ?? ''); setPage(1) }} options={[{ value: '', label: 'كل الحالات' }, { value: 'Draft', label: 'لسه ما اتسجلش' }, { value: 'Posted', label: 'اتسجل' }, { value: 'Reversed', label: 'اتعكس' }]} placeholder="كل الحالات"/></FormField>
        <FormField label="نوع المصروف"><Combobox value={categoryId || null} onChange={value => { setCategoryId(value ?? ''); setPage(1) }} options={[{ value: '', label: 'كل الأنواع' }, ...categoryOptions]} placeholder="كل الأنواع"/></FormField>
        <FormField label="الفلوس منين / رايحة فين"><Combobox value={accountId || null} onChange={value => { setAccountId(value ?? ''); setPage(1) }} options={[{ value: '', label: 'كل الحسابات' }, ...accountOptions]} placeholder="كل الحسابات"/></FormField>
        <FormField label="من تاريخ"><Input type="date" value={from} onChange={event => { setFrom(event.target.value); setPage(1) }}/></FormField>
        <FormField label="إلى تاريخ"><Input type="date" value={to} onChange={event => { setTo(event.target.value); setPage(1) }}/></FormField>
        <div className="sm:col-span-2 lg:col-span-6"><SearchField value={search} onChange={value => { setSearch(value); setPage(1) }} placeholder="ابحث في البيان أو المستفيد أو رقم المستند"/></div>
      </div>
      {from && to && from > to && <p role="alert" className="text-sm text-destructive">بداية الفترة يجب أن تسبق نهايتها.</p>}
      <Card><CardContent className="space-y-3 p-3">
        <div className="hidden sm:block"><DataTable columns={columns} data={documentsQuery.data?.items ?? []} getRowId={row => row.id} isLoading={documentsQuery.isLoading} error={documentsQuery.error as Error | null} onRetry={() => void documentsQuery.refetch()} isFiltered={Boolean(search || status || categoryId || accountId || from || to)} emptyTitle={kind === 'Expense' ? 'مفيش مصروفات مسجلة' : 'مفيش إيرادات أخرى مسجلة'} emptyDescription="اللي هتسجله هيظهر هنا بنوعه والمبلغ والمصدر اللي طلع منه."/>
        </div>
        <div className="space-y-2 sm:hidden">{documentsQuery.isLoading ? <p role="status" className="py-8 text-center text-sm text-muted-foreground">جاري تحميل المستندات…</p> : documentsQuery.data?.items.length ? documentsQuery.data.items.map(row => <article key={row.id} className="space-y-2 rounded-lg border p-3"><div className="flex items-start justify-between gap-2"><div><p className="font-bold">{row.description || row.categoryNameAr}</p><p className="text-xs text-muted-foreground"><bdi dir="ltr">{row.documentNumber}</bdi> · {row.businessDate}</p></div><Badge variant={row.status === 'Posted' ? 'success' : row.status === 'Reversed' ? 'outline' : 'warning'}>{statusLabel[row.status]}</Badge></div><p className="text-sm">{row.categoryNameAr} · {row.accountName} · {amount(row.amountText)}</p>{row.status === 'Draft' && permissions.has(row.kind === 'Expense' ? 'cash.expense.post' : 'cash.income.post') ? <Button size="sm" onClick={() => postMutation.mutate(row.id)}>تسجيله دلوقتي</Button> : row.status === 'Posted' && permissions.has(row.kind === 'Expense' ? 'cash.expense.reverse' : 'cash.income.reverse') ? <Button size="sm" variant="outline" onClick={() => setReverseTarget(row)}>عكس</Button> : row.status === 'Reversed' ? <p className="text-xs text-muted-foreground">سبب العكس: {row.reversalReason}</p> : null}</article>) : <p className="py-8 text-center text-sm text-muted-foreground">مفيش مستندات مطابقة للفلاتر.</p>}</div>
        <Pagination pageIndex={page - 1} pageSize={25} totalCount={documentsQuery.data?.totalCount ?? 0} onPageChange={value => setPage(value + 1)}/>
      </CardContent></Card>
    </>}

    {tab === 'categories' && <CategoryManager canManage={canManageCategories} onCreate={selectedKind => { setKind(selectedKind); setCategoryOpen(true) }}/>}
    {tab === 'recurring' && <RecurringManager canManage={canManageRecurrence} accounts={activeAccounts.map(item => ({ value: item.id, label: item.name }))} businessDate={pharmacyTime.data?.businessDate ?? ''} occurrences={occurrences} onCreate={() => setRecurringOpen(true)} onGenerate={() => reminderMutation.mutate()} onCreateDraft={(occurrence, selectedAccountId, amountText) => createReminderDraft.mutate({ id: occurrence.id, accountId: selectedAccountId, amountText })} pending={reminderMutation.isPending || createReminderDraft.isPending}/>}

    <CreateFinancialDocumentDialog open={createOpen} kind={kind} categories={categories} accounts={activeAccounts} businessDate={pharmacyTime.data?.businessDate ?? ''} onOpenChange={setCreateOpen} onSaved={async (notice) => { setCreateOpen(false); setNotice(notice); await refresh() }}/>
    <CreateCategoryDialog open={categoryOpen} kind={kind === 'Expense' ? 'Expense' : 'OtherIncome'} onOpenChange={setCategoryOpen} onSaved={async () => { setCategoryOpen(false); await cache.invalidateQueries({ queryKey: ['cash-financial', 'categories'] }) }}/>
    <CreateRecurringExpenseDialog open={recurringOpen} categories={categoriesQuery.data?.items?.filter(item => item.kind === 'Expense') ?? []} accounts={accountOptions} businessDate={pharmacyTime.data?.businessDate ?? ''} onOpenChange={setRecurringOpen} onSaved={async () => { setRecurringOpen(false); await cache.invalidateQueries({ queryKey: ['cash-financial', 'recurring-expenses'] }) }}/>
    <Dialog open={Boolean(reverseTarget)} onOpenChange={open => !open && setReverseTarget(null)} size="md"><DialogHeader><DialogTitle>عكس {reverseTarget ? kindLabel[reverseTarget.kind] : 'المستند'}</DialogTitle><DialogDescription>هيتسجل أثر عكسي مرتبط بالحركة الأصلية. المستند الأصلي هيفضل محفوظ.</DialogDescription></DialogHeader><DialogContent><FormField label="سبب العكس"><Input value={reverseReason} onChange={event => setReverseReason(event.target.value)} maxLength={500} autoFocus/></FormField></DialogContent><DialogFooter><DialogCancelButton>إلغاء</DialogCancelButton><Button variant="destructive" onClick={() => reverseTarget && reverseMutation.mutate({ id: reverseTarget.id, reason: reverseReason.trim() })} disabled={!reverseReason.trim() || reverseMutation.isPending}>تأكيد العكس</Button></DialogFooter></Dialog>
  </div>
}

function CreateFinancialDocumentDialog({ open, kind, categories, accounts, businessDate, onOpenChange, onSaved }: { open: boolean; kind: FinancialDocumentKind; categories: readonly FinancialCategory[]; accounts: readonly FinancialAccount[]; businessDate: string; onOpenChange: (open: boolean) => void; onSaved: (notice: string) => Promise<void> }) {
  const [categoryId, setCategoryId] = useState('')
  const [accountId, setAccountId] = useState('')
  const [date, setDate] = useState(businessDate)
  const [amountText, setAmountText] = useState('')
  const [description, setDescription] = useState('')
  const [beneficiary, setBeneficiary] = useState('')
  const [reference, setReference] = useState('')
  const [error, setError] = useState('')
  useEffect(() => { if (open && businessDate) setDate(businessDate) }, [open, businessDate])
  const wasOpenRef = useRef(false)
  useEffect(() => {
    if (open && !wasOpenRef.current) {
      setError('')
      if (kind === 'Expense') {
        const sources = expenseSourceAccounts(accounts)
        setAccountId((current) => (sources.some((item) => item.id === current) ? current : sources.find((item) => item.type === 'CashDrawer')?.id ?? sources[0]?.id ?? ''))
      }
    }
    wasOpenRef.current = open
  }, [open, kind, accounts])

  const sources = expenseSourceAccounts(accounts)
  const selectedAccount = accounts.find((item) => item.id === accountId)
  const amountIsValid = isPositiveMoneyText(amountText)
  const balanceAfter = selectedAccount && amountIsValid
    ? kind === 'Expense' ? subtractExact(selectedAccount.balanceText, amountText.trim()) : addExact(selectedAccount.balanceText, amountText.trim())
    : null

  const create = useMutation({
    mutationFn: () => cashFinancialApi.createDocument({
      kind,
      categoryId,
      accountId,
      businessDate: date,
      amountText: amountText.trim(),
      description: description.trim() || null,
      beneficiary: beneficiary.trim() || null,
      supportingDocumentReference: reference.trim() || null,
      idempotencyKey: crypto.randomUUID(),
      postImmediately: true,
    }),
    onSuccess: () => onSaved(kind === 'Expense'
      ? `اتسجل المصروف ${amountText.trim()} ج.م واتخصم من ${selectedAccount ? financialAccountTypeLabel(selectedAccount.type) : 'مصدره'} على طول.`
      : `اتسجل الإيراد ${amountText.trim()} ج.م ودخل ${selectedAccount?.name ?? 'الحساب'} على طول.`),
    onError: (reason: Error) => setError(reason.message),
  })

  const submit = (event: React.FormEvent) => {
    event.preventDefault()
    if (!categoryId) { setError(kind === 'Expense' ? 'اختار نوع المصروف.' : 'اختار نوع الإيراد.'); return }
    if (!amountIsValid) { setError('اكتب مبلغ أكبر من صفر.'); return }
    if (!accountId) { setError(kind === 'Expense' ? 'اختار الفلوس طالعة منين: درج الشغل ولا الخزنة.' : 'اختار الحساب اللي الفلوس هتدخله.'); return }
    if (!date) { setError('اختار تاريخ المصروف.'); return }
    setError('')
    create.mutate()
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange} size="lg">
      <DialogHeader>
        <DialogTitle>{kind === 'Expense' ? 'تسجيل مصروف' : 'تسجيل إيراد آخر'}</DialogTitle>
        <DialogDescription>
          {kind === 'Expense' ? 'خطوة واحدة: اختار النوع والمبلغ والفلوس طالعة منين، ودوس حفظ.' : 'خطوة واحدة: اختار النوع والمبلغ والحساب، ودوس حفظ.'}
        </DialogDescription>
      </DialogHeader>
      <form onSubmit={submit}>
        <DialogContent className="grid gap-3 sm:grid-cols-2">
          {error && <p role="alert" className="text-sm font-bold text-destructive sm:col-span-2">{error}</p>}
          <FormField label={kind === 'Expense' ? 'نوع المصروف' : 'نوع الإيراد'}>
            <Combobox
              value={categoryId || null}
              onChange={(value) => setCategoryId(value ?? '')}
              options={categories.map((item) => ({ value: item.id, label: item.nameAr, description: item.description ?? undefined }))}
              placeholder={kind === 'Expense' ? 'اختار أو اكتب أول حرف من نوع المصروف' : 'اختار نوع الإيراد'}
              searchPlaceholder="اكتب حرف أو اتنين…"
              emptyMessage={kind === 'Expense' ? 'مفيش نوع مصروف بالاسم ده. ضيفه من شاشة أنواع المصروفات.' : 'مفيش نوع إيراد بالاسم ده.'}
            />
          </FormField>
          <FormField label="المبلغ بالجنيه">
            <Input inputMode="decimal" dir="ltr" value={amountText} onChange={(event) => setAmountText(event.target.value)} placeholder="0.00" autoFocus />
          </FormField>

          {kind === 'Expense' ? (
            <div className="space-y-2 sm:col-span-2">
              <p className="text-xs font-semibold">الفلوس طالعة منين؟</p>
              {sources.length === 0 ? (
                <p role="alert" className="rounded-lg border border-warning/40 bg-warning/10 p-3 text-sm font-bold">
                  مفيش درج شغل ولا خزنة متسجلين لسه. ضيفهم الأول من شاشة درج الشغل والخزنة والحسابات.
                </p>
              ) : (
                <div className="grid gap-2 sm:grid-cols-2">
                  {sources.map((account) => {
                    const selected = account.id === accountId
                    return (
                      <button
                        key={account.id}
                        type="button"
                        aria-pressed={selected}
                        onClick={() => setAccountId(account.id)}
                        className={`rounded-xl border p-3 text-start transition-all ${selected ? 'border-primary bg-primary/5 shadow-xs' : 'border-slate-200 bg-white hover:bg-slate-50 dark:border-slate-700 dark:bg-slate-800'}`}
                      >
                        <span className="block text-sm font-black">{financialAccountTypeLabel(account.type)} — {account.name}</span>
                        <span className="mt-1 block text-xs text-muted-foreground">الرصيد دلوقتي: <bdi dir="ltr" className="font-mono font-bold">{account.balanceText} ج.م</bdi></span>
                        {selected && balanceAfter !== null && (
                          <span className="mt-1 block text-xs font-bold">بعد المصروف: <bdi dir="ltr" className="font-mono">{balanceAfter} ج.م</bdi></span>
                        )}
                      </button>
                    )
                  })}
                </div>
              )}
              {!sources.some((account) => account.type === 'Safe') && sources.length > 0 && (
                <p className="text-xs text-muted-foreground">مفيش خزنة متسجلة لسه؛ لو عندك خزنة ضيفها بنوع «الخزنة» وهتظهر هنا برصيدها.</p>
              )}
            </div>
          ) : (
            <FormField label="الحساب اللي الفلوس هتدخله" className="sm:col-span-2">
              <Combobox
                value={accountId || null}
                onChange={(value) => setAccountId(value ?? '')}
                options={accounts.map((item) => ({ value: item.id, label: item.name, description: financialAccountOptionDescription(item) }))}
                placeholder="اختار الحساب"
              />
            </FormField>
          )}

          <FormField label="التاريخ">
            <Input type="date" value={date || businessDate} onChange={(event) => setDate(event.target.value)} />
          </FormField>
          <FormField label="بيان (اختياري)">
            <Input value={description} onChange={(event) => setDescription(event.target.value)} maxLength={1000} placeholder={kind === 'Expense' ? 'مثال: فاتورة كهربا شهر 12' : 'مثال: بيع كراتين فاضية'} />
          </FormField>
          <FormField label="المستفيد (اختياري)">
            <Input value={beneficiary} onChange={(event) => setBeneficiary(event.target.value)} maxLength={200} />
          </FormField>
          <FormField label="رقم فاتورة أو مرجع (اختياري)">
            <Input value={reference} onChange={(event) => setReference(event.target.value)} maxLength={240} />
          </FormField>
        </DialogContent>
        <DialogFooter>
          <DialogCancelButton>إلغاء</DialogCancelButton>
          <Button type="submit" disabled={create.isPending}>
            {create.isPending ? 'جاري الحفظ…' : kind === 'Expense' ? 'حفظ المصروف' : 'حفظ الإيراد'}
          </Button>
        </DialogFooter>
      </form>
    </Dialog>
  )
}


function CreateCategoryDialog({ open, kind, onOpenChange, onSaved }: { open: boolean; kind: FinancialCategoryKind; onOpenChange: (open: boolean) => void; onSaved: () => Promise<void> }) {
  const [nameAr, setNameAr] = useState('')
  const [description, setDescription] = useState('')
  const [operating, setOperating] = useState(kind === 'OtherIncome')
  const [error, setError] = useState('')
  useEffect(() => { if (open) { setNameAr(''); setDescription(''); setError(''); setOperating(kind === 'OtherIncome') } }, [open, kind])
  const create = useMutation({
    mutationFn: () => cashFinancialApi.createCategory({
      kind,
      nameAr: nameAr.trim(),
      description: description.trim() || null,
      isOperatingResult: kind === 'OtherIncome' && operating,
      sortOrder: 1000,
    }),
    onSuccess: onSaved,
    onError: (reason: Error) => setError(reason.message),
  })
  return (
    <Dialog open={open} onOpenChange={onOpenChange} size="md">
      <DialogHeader>
        <DialogTitle>{kind === 'Expense' ? 'نوع مصروف جديد' : 'نوع إيراد جديد'}</DialogTitle>
        <DialogDescription>اكتب الاسم زي ما هتشوفه وانت بتسجل، زي كهربا أو إيجار أو مرتبات.</DialogDescription>
      </DialogHeader>
      <form onSubmit={(event) => { event.preventDefault(); if (!nameAr.trim()) { setError(kind === 'Expense' ? 'اكتب اسم نوع المصروف.' : 'اكتب اسم نوع الإيراد.'); return } setError(''); create.mutate() }}>
        <DialogContent className="space-y-3">
          {error && <p role="alert" className="text-sm font-bold text-destructive">{error}</p>}
          <FormField label={kind === 'Expense' ? 'اسم نوع المصروف' : 'اسم نوع الإيراد'}>
            <Input value={nameAr} onChange={(event) => setNameAr(event.target.value)} maxLength={120} placeholder={kind === 'Expense' ? 'مثال: كهربا' : 'مثال: إيراد آخر'} autoFocus />
          </FormField>
          <FormField label="وصف (اختياري)">
            <Input value={description} onChange={(event) => setDescription(event.target.value)} maxLength={500} placeholder="ملحوظة صغيرة لو محتاجها" />
          </FormField>
          {kind === 'OtherIncome' && (
            <FormField label="الأثر على نتيجة التشغيل">
              <Combobox value={operating ? 'true' : 'false'} onChange={(value) => setOperating(value === 'true')} options={[{ value: 'true', label: 'دخل تشغيلي' }, { value: 'false', label: 'غير تشغيلي' }]} clearable={false} />
            </FormField>
          )}
        </DialogContent>
        <DialogFooter>
          <DialogCancelButton>إلغاء</DialogCancelButton>
          <Button type="submit" disabled={!nameAr.trim() || create.isPending}>{create.isPending ? 'جاري الحفظ…' : 'حفظ النوع'}</Button>
        </DialogFooter>
      </form>
    </Dialog>
  )
}


function CategoryManager({ canManage, onCreate }: { canManage: boolean; onCreate: (kind: FinancialCategoryKind) => void }) {
  const cache = useQueryClient()
  const [kind, setKind] = useState<FinancialCategoryKind>('Expense')
  const [search, setSearch] = useState('')
  const [editing, setEditing] = useState<FinancialCategory | null>(null)
  const query = useQuery({ queryKey: ['cash-financial', 'categories', kind, search], queryFn: () => cashFinancialApi.categories({ kind, search: search.trim() || undefined, page: 1, pageSize: 100 }) })
  const toggle = useMutation({
    mutationFn: (row: FinancialCategory) => cashFinancialApi.updateCategory(row.id, { nameAr: row.nameAr, description: row.description ?? null, isActive: !row.isActive, isOperatingResult: row.isOperatingResult, sortOrder: row.sortOrder }),
    onSuccess: () => cache.invalidateQueries({ queryKey: ['cash-financial', 'categories'] }),
  })
  const columns: ColumnDef<FinancialCategory>[] = [
    { id: 'name', header: kind === 'Expense' ? 'نوع المصروف' : 'نوع الإيراد', cell: ({ row }) => <span className="font-semibold">{row.nameAr}</span> },
    { id: 'description', header: 'الوصف', cell: ({ row }) => <span className="text-muted-foreground">{row.description || '—'}</span> },
    { id: 'result', header: 'الأثر', cell: ({ row }) => row.kind === 'Expense' ? 'مصروف' : row.isOperatingResult ? 'دخل تشغيلي' : 'غير تشغيلي' },
    { id: 'status', header: 'الحالة', cell: ({ row }) => <Badge variant={row.isActive ? 'success' : 'outline'}>{row.isActive ? 'شغال' : 'متوقف'}</Badge> },
    {
      id: 'action',
      header: 'إجراء',
      cell: ({ row }) => canManage ? (
        <div className="flex gap-1">
          <Button size="sm" variant="outline" onClick={() => setEditing(row)}>تعديل</Button>
          <Button size="sm" variant="outline" onClick={() => toggle.mutate(row)} disabled={toggle.isPending}>{row.isActive ? 'إيقاف' : 'تفعيل'}</Button>
        </div>
      ) : null,
    },
  ]
  return (
    <Card>
      <CardHeader className="flex flex-row flex-wrap items-center justify-between gap-3">
        <div>
          <CardTitle>أنواع المصروفات</CardTitle>
          <p className="mt-1 text-xs text-muted-foreground">الأنواع اللي هتظهر للموظف وهو بيسجل مصروف. ضيف اللي يناسب صيدليتك، زي كهربا وإيجار ومرتبات.</p>
        </div>
        {canManage && <Button onClick={() => onCreate(kind)}>{kind === 'Expense' ? 'نوع مصروف جديد' : 'نوع إيراد جديد'}</Button>}
      </CardHeader>
      <CardContent className="space-y-3">
        <div className="flex flex-wrap items-end gap-3">
          <FormField label="النوع">
            <Combobox value={kind} onChange={(value) => setKind((value ?? 'Expense') as FinancialCategoryKind)} options={[{ value: 'Expense', label: 'مصروفات' }, { value: 'OtherIncome', label: 'إيرادات أخرى' }]} clearable={false} />
          </FormField>
          <div className="min-w-64 flex-1"><SearchField value={search} onChange={setSearch} placeholder="ابحث عن نوع" /></div>
        </div>
        <DataTable columns={columns} data={query.data?.items ?? []} getRowId={(row) => row.id} isLoading={query.isLoading} error={query.error as Error | null} onRetry={() => void query.refetch()} emptyTitle="مفيش أنواع لسه" emptyDescription="ضيف أول نوع مصروف وهيظهر على طول وانت بتسجل." />
      </CardContent>
      <EditCategoryDialog category={editing} onOpenChange={(open) => !open && setEditing(null)} onSaved={async () => { setEditing(null); await cache.invalidateQueries({ queryKey: ['cash-financial', 'categories'] }) }} />
    </Card>
  )
}

function EditCategoryDialog({ category, onOpenChange, onSaved }: { category: FinancialCategory | null; onOpenChange: (open: boolean) => void; onSaved: () => Promise<void> }) {
  const [nameAr, setNameAr] = useState('')
  const [description, setDescription] = useState('')
  const [error, setError] = useState('')
  useEffect(() => {
    if (category) { setNameAr(category.nameAr); setDescription(category.description ?? ''); setError('') }
  }, [category])
  const update = useMutation({
    mutationFn: () => cashFinancialApi.updateCategory(category!.id, {
      nameAr: nameAr.trim(),
      description: description.trim() || null,
      isActive: category!.isActive,
      isOperatingResult: category!.isOperatingResult,
      sortOrder: category!.sortOrder,
    }),
    onSuccess: onSaved,
    onError: (reason: Error) => setError(reason.message),
  })
  if (!category) return null
  return (
    <Dialog open={Boolean(category)} onOpenChange={onOpenChange} size="md">
      <DialogHeader>
        <DialogTitle>تعديل {category.kind === 'Expense' ? 'نوع المصروف' : 'نوع الإيراد'}</DialogTitle>
        <DialogDescription>الاسم الجديد هيظهر في تسجيل المصروفات من دلوقتي.</DialogDescription>
      </DialogHeader>
      <form onSubmit={(event) => { event.preventDefault(); if (!nameAr.trim()) { setError('اكتب الاسم.'); return } setError(''); update.mutate() }}>
        <DialogContent className="space-y-3">
          {error && <p role="alert" className="text-sm font-bold text-destructive">{error}</p>}
          <FormField label="الاسم">
            <Input value={nameAr} onChange={(event) => setNameAr(event.target.value)} maxLength={120} autoFocus />
          </FormField>
          <FormField label="وصف (اختياري)">
            <Input value={description} onChange={(event) => setDescription(event.target.value)} maxLength={500} placeholder="ملحوظة صغيرة لو محتاجها" />
          </FormField>
        </DialogContent>
        <DialogFooter>
          <DialogCancelButton>إلغاء</DialogCancelButton>
          <Button type="submit" disabled={!nameAr.trim() || update.isPending}>{update.isPending ? 'جاري الحفظ…' : 'حفظ التعديل'}</Button>
        </DialogFooter>
      </form>
    </Dialog>
  )
}


function RecurringManager({ canManage, accounts, businessDate, occurrences, onCreate, onGenerate, onCreateDraft, pending }: { canManage: boolean; accounts: { value: string; label: string }[]; businessDate: string; occurrences: RecurringExpenseOccurrence[]; onCreate: () => void; onGenerate: () => void; onCreateDraft: (row: RecurringExpenseOccurrence, accountId: string, amountText?: string) => void; pending: boolean }) {
  const cache = useQueryClient(); const [selectedAccount, setSelectedAccount] = useState(''); const [amounts, setAmounts] = useState<Record<string, string>>({})
  const query = useQuery({ queryKey: ['cash-financial', 'recurring-expenses'], queryFn: cashFinancialApi.recurringExpenses })
  const toggle = useMutation({ mutationFn: (row: { id: string; isActive: boolean }) => cashFinancialApi.setRecurringExpenseActive(row.id, !row.isActive), onSuccess: () => cache.invalidateQueries({ queryKey: ['cash-financial', 'recurring-expenses'] }) })
  const reminderRows = useMemo(() => occurrences, [occurrences])
  return <div className="space-y-4"><Card><CardHeader className="flex flex-row flex-wrap items-center justify-between gap-3"><div><CardTitle>التذكيرات الدورية</CardTitle><p className="mt-1 text-xs text-muted-foreground">التذكير لوحده مش بيخصم حاجة؛ لما تدوس تسجيل المصروف هيتخصم من حسابه على طول.</p></div>{canManage && <div className="flex gap-2"><Button variant="outline" onClick={onGenerate} disabled={!businessDate || pending}>تحديث التذكيرات</Button><Button onClick={onCreate}>تذكير جديد</Button></div>}</CardHeader><CardContent className="space-y-2">{query.data?.length ? query.data.map(row => <div key={row.id} className="flex flex-wrap items-center justify-between gap-3 rounded-md border p-3"><div><p className="font-semibold">{row.name}</p><p className="text-xs text-muted-foreground">{row.categoryNameAr} · {row.cadence === 'Monthly' ? `يوم ${row.dueDay} من كل شهر` : `كل أسبوع · يوم ${row.dueDay}`} · {row.expectedAmountText ? amount(row.expectedAmountText) : 'المبلغ حسب الفاتورة'}</p></div>{canManage && <Button size="sm" variant="outline" onClick={() => toggle.mutate(row)}>{row.isActive ? 'إيقاف التذكير' : 'إعادة التفعيل'}</Button>}</div>) : <p className="py-6 text-center text-sm text-muted-foreground">مفيش مصروفات دورية. أضف الإيجار أو الخدمات المتكررة كتذكير فقط.</p>}</CardContent></Card>
    <Card><CardHeader><CardTitle>مستحقات التذكير</CardTitle></CardHeader><CardContent className="space-y-2">{reminderRows.length ? reminderRows.map(row => <div key={row.id} className="grid gap-2 rounded-md border p-3 sm:grid-cols-[1fr_180px_130px_auto] sm:items-end"><div><p className="font-semibold">{row.definitionName}</p><p className="text-xs text-muted-foreground">{row.periodKey} · مستحق {row.dueDate} · {row.expectedAmountText ? amount(row.expectedAmountText) : 'أدخل المبلغ الفعلي'}</p></div>{row.status === 'Due' ? <><Combobox value={selectedAccount || null} onChange={value => setSelectedAccount(value ?? '')} options={accounts} placeholder="الفلوس طالعة منين"/><Input inputMode="decimal" dir="ltr" value={amounts[row.id] ?? row.expectedAmountText ?? ''} onChange={event => setAmounts(value => ({ ...value, [row.id]: event.target.value }))} aria-label="المبلغ الفعلي"/><Button size="sm" onClick={() => onCreateDraft(row, selectedAccount, amounts[row.id] || row.expectedAmountText || undefined)} disabled={!selectedAccount || pending}>تسجيل المصروف</Button></> : <Badge variant="success">اتسجل المصروف</Badge>}</div>) : <p className="py-6 text-center text-sm text-muted-foreground">اضغط «تحديث التذكيرات» لعرض المستحق حتى تاريخ الصيدلية الحالي.</p>}</CardContent></Card></div>
}

function CreateRecurringExpenseDialog({ open, categories, accounts, businessDate, onOpenChange, onSaved }: { open: boolean; categories: readonly FinancialCategory[]; accounts: { value: string; label: string; description?: string }[]; businessDate: string; onOpenChange: (open: boolean) => void; onSaved: () => Promise<void> }) {
  const [name, setName] = useState(''); const [categoryId, setCategoryId] = useState(''); const [accountId, setAccountId] = useState(''); const [amountText, setAmountText] = useState(''); const [cadence, setCadence] = useState<'Monthly' | 'Weekly'>('Monthly'); const [dueDay, setDueDay] = useState('1'); const [startsOn, setStartsOn] = useState(businessDate); const [error, setError] = useState('')
  const mutation = useMutation({ mutationFn: () => cashFinancialApi.createRecurringExpense({ name: name.trim(), categoryId, suggestedAccountId: accountId || null, expectedAmountText: amountText.trim() || null, cadence, dueDay: Number(dueDay), startsOn }), onSuccess: onSaved, onError: (reason: Error) => setError(reason.message) })
  return <Dialog open={open} onOpenChange={onOpenChange} size="lg"><DialogHeader><DialogTitle>تذكير بمصروف دوري</DialogTitle><DialogDescription>إنشاء التذكير لا ينشئ فاتورة مدفوعة ولا يخصم من الحساب.</DialogDescription></DialogHeader><form onSubmit={event => { event.preventDefault(); mutation.mutate() }}><DialogContent className="grid gap-3 sm:grid-cols-2">{error && <p role="alert" className="sm:col-span-2 text-sm text-destructive">{error}</p>}<FormField label="اسم التذكير"><Input value={name} onChange={event => setName(event.target.value)} required maxLength={120}/></FormField><FormField label="تصنيف المصروف"><Combobox value={categoryId || null} onChange={value => setCategoryId(value ?? '')} options={categories.map(row => ({ value: row.id, label: row.nameAr }))} placeholder="اختار تصنيف"/></FormField><FormField label="الحساب المقترح (اختياري)"><Combobox value={accountId || null} onChange={value => setAccountId(value ?? '')} options={accounts} placeholder="بدون حساب مقترح"/></FormField><FormField label="المبلغ المتوقع (اختياري)"><Input inputMode="decimal" dir="ltr" value={amountText} onChange={event => setAmountText(event.target.value)}/></FormField><FormField label="التكرار"><Combobox value={cadence} onChange={value => setCadence((value ?? 'Monthly') as 'Monthly' | 'Weekly')} options={[{ value: 'Monthly', label: 'شهري' }, { value: 'Weekly', label: 'أسبوعي' }]} clearable={false}/></FormField><FormField label={cadence === 'Monthly' ? 'يوم الشهر (1–31)' : 'يوم الأسبوع (1 الإثنين – 7 الأحد)'}><Input type="number" min="1" max={cadence === 'Monthly' ? 31 : 7} value={dueDay} onChange={event => setDueDay(event.target.value)} required/></FormField><FormField label="بداية التذكير"><Input type="date" value={startsOn} onChange={event => setStartsOn(event.target.value)} required/></FormField></DialogContent><DialogFooter><DialogCancelButton>إلغاء</DialogCancelButton><Button type="submit" disabled={!name.trim() || !categoryId || !startsOn || mutation.isPending}>حفظ التذكير</Button></DialogFooter></form></Dialog>
}
