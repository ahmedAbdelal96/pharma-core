import { formatFullDateTime } from '@/common/utils/date-formatter'
import { useState } from 'react'
import { Check, ClipboardCheck } from 'lucide-react'
import { Badge, BidiText, Button, Card, CardContent, Combobox, DataTable, Dialog, DialogCancelButton, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, EmptyState, FormField, Input, PageHeader, Pagination, SearchField } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useApproveOpeningCost, useApproveOpeningCosts, useInventoryStores, useOpeningCostApprovalHistory, useOpeningCostReview, usePreviewOpeningCostImport } from '../hooks/use-inventory'
import { inventoryApi } from '../services/inventory.api'
import type { InventoryCostReviewRow } from '../types/inventory.types'
import { formatExactQuantity } from '@/common/utils/exact-quantity-display'

export function InventoryOpeningCostReviewPage() {
  const [page, setPage] = useState(1)
  const [search, setSearch] = useState('')
  const [storeId, setStoreId] = useState('')
  const [expiryFrom, setExpiryFrom] = useState('')
  const [expiryTo, setExpiryTo] = useState('')
  const [selected, setSelected] = useState<InventoryCostReviewRow | null>(null)
  const [amount, setAmount] = useState('')
  const [reason, setReason] = useState('')
  const [source, setSource] = useState('')
  const [error, setError] = useState('')
  const [requestKey, setRequestKey] = useState('')
  const [selectedRows, setSelectedRows] = useState<InventoryCostReviewRow[]>([])
  const [bulkOpen, setBulkOpen] = useState(false)
  const [bulkAmounts, setBulkAmounts] = useState<Record<string, string>>({})
  const [bulkSources, setBulkSources] = useState<Record<string, string>>({})
  const [bulkReason, setBulkReason] = useState('')
  const [bulkError, setBulkError] = useState('')
  const stores = useInventoryStores({ page: 1, pageSize: 100 })
  const query = useOpeningCostReview({ page, pageSize: 25, search: search || undefined, storeId: storeId || undefined, expiryFrom: expiryFrom || undefined, expiryTo: expiryTo || undefined })
  const history = useOpeningCostApprovalHistory({ page, pageSize: 25, search: search || undefined, storeId: storeId || undefined })
  const approve = useApproveOpeningCost()
  const approveBulk = useApproveOpeningCosts()
  const importPreview = usePreviewOpeningCostImport()
  const [importError, setImportError] = useState('')
  const importFile = async (file?: File) => {
    if (!file) return
    setImportError('')
    importPreview.reset()
    try { await importPreview.mutateAsync(file) } catch (e) { setImportError(e instanceof Error ? e.message : 'تعذر قراءة الملف.') }
  }
  const approveImported = async () => {
    const rows = importPreview.data?.rows.filter(row => row.isValid && row.costLayerId && row.concurrencyToken !== null) ?? []
    if (!rows.length) return
    try {
      let approvedCount = 0
      let needsReviewCount = 0
      for (let index = 0; index < rows.length; index += 100) {
        const result = await approveBulk.mutateAsync({ items: rows.slice(index, index + 100).map(row => ({ costLayerId: row.costLayerId!, approval: { concurrencyToken: row.concurrencyToken!, acquisitionAmountText: row.acquisitionAmountText, reason: row.reason, sourceEvidenceReference: row.sourceEvidenceReference, idempotencyKey: row.idempotencyKey } })) })
        approvedCount += result.approvedCount
        needsReviewCount += result.needsReviewCount
      }
      setImportError(`تم اعتماد ${approvedCount} رصيد. راجع ${needsReviewCount} رصيد من قائمة الاستثناءات.`)
      importPreview.reset()
    } catch (e) { setImportError(e instanceof Error ? e.message : 'تعذر اعتماد الأرصدة الصالحة.') }
  }
  const open = (row: InventoryCostReviewRow) => {
    setSelected(row); setAmount(''); setReason(''); setSource(row.sourceDocumentId); setError('')
    setRequestKey(`opening-cost-${row.costLayerId}-${crypto.randomUUID()}`)
  }
  const submit = async (event: React.FormEvent) => {
    event.preventDefault(); if (!selected) return
    setError('')
    try {
      await approve.mutateAsync({ row: selected, request: { concurrencyToken: selected.concurrencyToken, acquisitionAmountText: amount.trim(), reason: reason.trim(), sourceEvidenceReference: source.trim(), idempotencyKey: requestKey } })
      setSelected(null)
    } catch (e) { setError(e instanceof Error ? e.message : 'تعذر اعتماد التكلفة. حدّث البيانات وحاول مرة تانية.') }
  }
  const submitBulk = async (event: React.FormEvent) => {
    event.preventDefault(); setBulkError('')
    try {
      const result = await approveBulk.mutateAsync({ items: selectedRows.map(row => {
        const acquisitionAmountText = (bulkAmounts[row.costLayerId] ?? '').trim()
        const sourceEvidenceReference = (bulkSources[row.costLayerId] ?? '').trim()
        if (!acquisitionAmountText || !sourceEvidenceReference || !bulkReason.trim()) throw new Error('أدخل تكلفة ومرجع مستند لكل رصيد، وسبب مراجعة واحد للمجموعة.')
        return { costLayerId: row.costLayerId, approval: { concurrencyToken: row.concurrencyToken, acquisitionAmountText, sourceEvidenceReference, reason: bulkReason.trim(), idempotencyKey: `opening-cost-bulk-${row.costLayerId}-${acquisitionAmountText}-${sourceEvidenceReference}` } }
      }) })
      const failed = result.items.filter(item => item.status === 'NeedsReview')
      setBulkError(`تم اعتماد ${result.approvedCount} رصيد.${failed.length ? ` لم تعتمد الأرصدة التالية: ${failed.map(item => `${selectedRows.find(row => row.costLayerId === item.costLayerId)?.productNameAr ?? item.costLayerId}: ${item.message ?? 'راجع البيانات'}`).join(' · ')}` : ''}`)
      setSelectedRows(failed.map(item => selectedRows.find(row => row.costLayerId === item.costLayerId)).filter((row): row is InventoryCostReviewRow => Boolean(row)))
      if (failed.length === 0) setBulkOpen(false)
    } catch (e) { setBulkError(e instanceof Error ? e.message : 'تعذر اعتماد المجموعة.') }
  }
  const columns: ColumnDef<InventoryCostReviewRow>[] = [
    { id: 'product', header: 'الصنف', cell: ({ row }) => <span className="font-semibold">{row.productNameAr}</span> },
    { id: 'store', header: 'المخزن', cell: ({ row }) => row.storeNameAr },
    { id: 'quantity', header: 'الرصيد ووحدته', cell: ({ row }) => <span dir="ltr" className="tabular-nums">{formatExactQuantity(row.exactQuantityNumerator, row.exactQuantityDenominator) ?? '—'} <BidiText>{row.unitNameAr}</BidiText></span> },
    { id: 'expiry', header: 'الصلاحية', cell: ({ row }) => row.expiryDate ?? 'غير محددة' },
    { id: 'status', header: 'التكلفة', cell: () => <Badge variant="warning">تكلفة غير معروفة</Badge> },
    { id: 'source', header: 'مرجع الرصيد', cell: ({ row }) => <BidiText>{row.sourceDocumentId}{row.sourceLineId ? ` / ${row.sourceLineId}` : ''}</BidiText> },
    { id: 'action', header: 'الإجراء', cell: ({ row }) => <div className="flex flex-wrap gap-1"><Button size="sm" variant="outline" onClick={() => open(row)}><ClipboardCheck className="me-1 size-4"/>مراجعة</Button><Button size="sm" variant={selectedRows.some(x => x.costLayerId === row.costLayerId) ? 'default' : 'ghost'} disabled={selectedRows.length >= 100 && !selectedRows.some(x => x.costLayerId === row.costLayerId)} onClick={() => setSelectedRows(current => current.some(x => x.costLayerId === row.costLayerId) ? current.filter(x => x.costLayerId !== row.costLayerId) : [...current, row])}>{selectedRows.some(x => x.costLayerId === row.costLayerId) ? 'محدد' : 'اختيار'}</Button></div> },
  ]
  const historyColumns: ColumnDef<import('../types/inventory.types').InventoryCostApprovalHistoryRow>[] = [
    { id: 'product', header: 'الصنف', accessorKey: 'productNameAr' },
    { id: 'amount', header: 'التكلفة المعتمدة', cell: ({ row }) => <span dir="ltr" className="tabular-nums">{row.amountText} ج.م</span> },
    { id: 'evidence', header: 'مرجع المستند', cell: ({ row }) => <BidiText>{row.sourceEvidenceReference}</BidiText> },
    { id: 'actor', header: 'اعتمدها', accessorKey: 'actorName' },
    { id: 'date', header: 'تاريخ الاعتماد', cell: ({ row }) => formatFullDateTime(row.approvedAtUtc) },
    { id: 'reason', header: 'السبب', accessorKey: 'reason' },
  ]
  return <main className="space-y-4 p-4 md:p-6">
    <PageHeader title="مراجعة تكلفة رصيد البداية" subtitle="اعتمد تكلفة الاستحواذ من مستند موثوق. الاعتماد لا يغيّر الكميات ولا ينشئ مشتريات أو مديونيات." />
    <Card><CardContent className="space-y-3">
      <div><h2 className="font-semibold">استيراد ملف تكاليف</h2><p className="text-sm text-muted-foreground">ارفع CSV لمعاينة الصفوف والتحقق من المراجع والتكرار قبل اعتماد أي تكلفة.</p></div>
      <div className="flex flex-wrap items-center gap-2"><Input aria-label="ملف تكاليف CSV" type="file" accept=".csv,text/csv" onChange={event => void importFile(event.target.files?.[0])} /><span className="text-sm text-muted-foreground">{importPreview.isPending ? 'جارٍ فحص الملف…' : importPreview.data ? 'اكتملت المعاينة' : ''}</span><Button disabled={!importPreview.data?.validCount || importPreview.isPending || approveBulk.isPending} onClick={() => void approveImported()}>اعتماد الصفوف الصالحة ({importPreview.data?.validCount ?? 0})</Button></div>
      <p className="text-xs text-muted-foreground">ترتيب الأعمدة `costLayerId, acquisitionAmount, reason, evidenceReference, idempotencyKey, concurrencyToken`، بحد أقصى 1000 صف و2 ميجابايت.</p>
      {importError && <p role="status" className="text-sm text-amber-800">{importError}</p>}
      {importPreview.data && <div className="max-h-72 space-y-2 overflow-y-auto rounded-md border p-2"><p className="text-sm font-medium">صالحة {importPreview.data.validCount} · تحتاج مراجعة {importPreview.data.rejectedCount}</p>{importPreview.data.rows.filter(row => !row.isValid).map(row => <div key={row.rowNumber} className="text-sm"><span className="font-semibold">السطر {row.rowNumber}</span> · {row.productNameAr ?? row.costLayerId ?? 'رصيد غير معروف'} · {row.errors.join('، ')}</div>)}</div>}
    </CardContent></Card>
    <Card><CardContent className="space-y-4">
      <div className="space-y-3"><div className="flex flex-wrap items-center justify-between gap-3"><div><h2 className="font-semibold">مواضع تحتاج تكلفة مؤكدة</h2><p className="text-sm text-muted-foreground">التكلفة المجهولة تفضل مجهولة لحد مراجعة مستند فعلي؛ صفر مؤكد اختيار صريح.</p></div><div className="flex flex-wrap items-center gap-2"><SearchField value={search} onChange={value => { setSearch(value); setPage(1) }} placeholder="ابحث باسم الصنف أو مرجع الرصيد"/><Button variant="outline" disabled={selectedRows.length === 0} onClick={() => { setBulkAmounts({}); setBulkSources({}); setBulkReason(''); setBulkError(''); setBulkOpen(true) }}>مراجعة المحدد ({selectedRows.length})</Button></div></div><div className="grid gap-2 sm:grid-cols-3"><div className="space-y-1"><label className="text-xs font-medium" htmlFor="opening-cost-store">المخزن</label><Combobox id="opening-cost-store" options={(stores.data?.items ?? []).map(store => ({ value: store.id, label: store.nameAr }))} asyncSearch={async query => (await inventoryApi.stores({ page: 1, pageSize: 100, search: query.trim() || undefined })).items.map(store => ({ value: store.id, label: store.nameAr }))} value={storeId || null} onChange={value => { setStoreId(value ?? ''); setPage(1) }} placeholder="كل المخازن" searchPlaceholder="ابحث عن مخزن"/></div><FormField label="الصلاحية من" htmlFor="opening-cost-expiry-from"><Input id="opening-cost-expiry-from" type="date" value={expiryFrom} onChange={event => { setExpiryFrom(event.target.value); setPage(1) }}/></FormField><FormField label="الصلاحية إلى" htmlFor="opening-cost-expiry-to"><Input id="opening-cost-expiry-to" type="date" value={expiryTo} onChange={event => { setExpiryTo(event.target.value); setPage(1) }}/></FormField></div></div>
      <div className="hidden md:block"><DataTable columns={columns} data={query.data?.items ?? []} isLoading={query.isLoading} error={query.error as Error | null} onRetry={() => void query.refetch()} getRowId={row => row.costLayerId} emptyTitle="مافيش أرصدة بداية محتاجة مراجعة تكلفة" /></div>
      <div className="space-y-2 md:hidden">
        {query.data?.items.map(row => <Card key={row.costLayerId}><CardContent className="space-y-2 p-3"><div className="flex items-start justify-between gap-2"><span className="font-semibold">{row.productNameAr}</span><Badge variant="warning">تكلفة غير معروفة</Badge></div><p className="text-sm text-muted-foreground">{row.storeNameAr}</p><p className="text-sm">الرصيد: <span dir="ltr" className="tabular-nums">{formatExactQuantity(row.exactQuantityNumerator, row.exactQuantityDenominator) ?? '—'}</span> {row.unitNameAr}</p><p className="text-sm">الصلاحية: {row.expiryDate ?? 'غير محددة'}</p><p className="text-xs text-muted-foreground">مرجع الرصيد: <BidiText>{row.sourceDocumentId}{row.sourceLineId ? ` / ${row.sourceLineId}` : ''}</BidiText></p><div className="flex flex-col gap-2 sm:flex-row"><Button size="sm" className="w-full sm:w-auto" variant="outline" onClick={() => open(row)}>مراجعة التكلفة</Button><Button size="sm" className="w-full sm:w-auto" variant={selectedRows.some(x => x.costLayerId === row.costLayerId) ? 'default' : 'ghost'} disabled={selectedRows.length >= 100 && !selectedRows.some(x => x.costLayerId === row.costLayerId)} onClick={() => setSelectedRows(current => current.some(x => x.costLayerId === row.costLayerId) ? current.filter(x => x.costLayerId !== row.costLayerId) : [...current, row])}>{selectedRows.some(x => x.costLayerId === row.costLayerId) ? 'محدد' : 'اختيار للمراجعة الجماعية'}</Button></div></CardContent></Card>)}
        {!query.isLoading && !query.isError && (query.data?.items.length ?? 0) === 0 && <EmptyState title="مافيش أرصدة بداية محتاجة مراجعة تكلفة" description="كل تكلفة معروضة هنا تفضل غير محسومة لحد مراجعة مستند فعلي." />}
      </div>
      <Pagination pageIndex={page - 1} pageSize={query.data?.pageSize ?? 25} totalCount={query.data?.totalCount ?? 0} onPageChange={value => setPage(value + 1)} />
    </CardContent></Card>
    <Card><CardContent className="space-y-3"><div><h2 className="font-semibold">سجل اعتماد التكلفة</h2><p className="text-sm text-muted-foreground">كل اعتماد مرتبط بحساب المراجع وسبب القرار والمستند الداعم.</p></div><div className="hidden md:block"><DataTable columns={historyColumns} data={history.data?.items ?? []} isLoading={history.isLoading} error={history.error as Error | null} onRetry={() => void history.refetch()} getRowId={row => row.id} emptyTitle="لا توجد اعتمادات تكلفة سابقة" /></div><div className="space-y-2 md:hidden">{history.data?.items.map(row => <Card key={row.id}><CardContent className="space-y-2 p-3"><div className="flex items-start justify-between gap-2"><span className="font-semibold">{row.productNameAr}</span><span dir="ltr" className="text-sm font-semibold tabular-nums">{row.amountText} ج.م</span></div><p className="text-xs">{row.storeNameAr} · {row.unitNameAr}</p><p className="text-xs">مرجع المستند: <BidiText>{row.sourceEvidenceReference}</BidiText></p><p className="text-xs">اعتمدها: {row.actorName ?? 'حساب غير متاح'} · {formatFullDateTime(row.approvedAtUtc)}</p><p className="text-xs text-muted-foreground">السبب: {row.reason}</p></CardContent></Card>)}{!history.isLoading && !history.isError && (history.data?.items.length ?? 0) === 0 && <EmptyState title="لا توجد اعتمادات تكلفة سابقة" description="قرارات اعتماد تكلفة الرصيد ستظهر هنا مع أسبابها ومراجع مستنداتها." />}</div><Pagination pageIndex={page - 1} pageSize={history.data?.pageSize ?? 25} totalCount={history.data?.totalCount ?? 0} onPageChange={value => setPage(value + 1)} /></CardContent></Card>
    <Dialog open={Boolean(selected)} onOpenChange={isOpen => { if (!isOpen) setSelected(null) }} size="lg">
      <form onSubmit={submit}>
        <DialogHeader><DialogTitle>اعتماد تكلفة رصيد البداية</DialogTitle><DialogDescription>راجع الدليل وأدخل إجمالي تكلفة الاستحواذ الموثقة لوحدة الرصيد المسجلة.</DialogDescription></DialogHeader>
        <DialogContent>
          {selected && <div className="rounded-lg border bg-muted/30 p-3 text-sm"><p className="font-semibold">{selected.productNameAr}</p><p>{selected.storeNameAr} · <BidiText>{formatExactQuantity(selected.exactQuantityNumerator, selected.exactQuantityDenominator) ?? '—'}</BidiText> {selected.unitNameAr} · الصلاحية: {selected.expiryDate ?? 'غير محددة'}</p><p className="mt-1 text-muted-foreground">مرجع الرصيد: <BidiText>{selected.sourceDocumentId}{selected.sourceLineId ? ` / ${selected.sourceLineId}` : ''}</BidiText></p></div>}
          <FormField label="إجمالي تكلفة الاستحواذ بالجنيه" htmlFor="opening-cost-amount"><Input id="opening-cost-amount" inputMode="decimal" value={amount} onChange={event => setAmount(event.target.value)} placeholder="مثال: 125.5000 — اكتب 0.0000 للصفر المؤكد" required /></FormField>
          <FormField label="مرجع مستند التكلفة" htmlFor="opening-cost-source"><Input id="opening-cost-source" value={source} onChange={event => setSource(event.target.value)} required /></FormField>
          <FormField label="سبب الاعتماد" htmlFor="opening-cost-reason"><Input id="opening-cost-reason" value={reason} onChange={event => setReason(event.target.value)} maxLength={500} required /></FormField>
          {error && <p role="alert" className="text-sm text-destructive">{error}</p>}
          <p className="text-xs text-muted-foreground">الاعتماد يُسجل في سجل المراجعة، ويحافظ على تكلفة فواتير البيع التاريخية كما رُحّلت.</p>
        </DialogContent>
        <DialogFooter><DialogCancelButton>إلغاء</DialogCancelButton><Button type="submit" disabled={approve.isPending}><Check className="me-1 size-4"/>{approve.isPending ? 'جارٍ الاعتماد…' : 'اعتماد التكلفة'}</Button></DialogFooter>
      </form>
    </Dialog>
    <Dialog open={bulkOpen} onOpenChange={isOpen => setBulkOpen(isOpen)} size="3xl">
      <form onSubmit={submitBulk}>
        <DialogHeader><DialogTitle>مراجعة مجموعة أرصدة</DialogTitle><DialogDescription>أدخل تكلفة الشراء الموثقة ومرجعها لكل صنف. كل اعتماد يُحفظ مستقلًا؛ أي تعارض يظل للمراجعة.</DialogDescription></DialogHeader>
        <DialogContent className="space-y-3">
          {selectedRows.map(row => <div key={row.costLayerId} className="grid gap-2 rounded-lg border p-3 sm:grid-cols-3"><div className="sm:col-span-3"><span className="font-semibold">{row.productNameAr}</span><span className="ms-2 text-xs text-muted-foreground">{row.storeNameAr} · {formatExactQuantity(row.exactQuantityNumerator, row.exactQuantityDenominator) ?? '—'} {row.unitNameAr}</span></div><FormField label="تكلفة الاستحواذ (ج.م)" htmlFor={`bulk-cost-${row.costLayerId}`}><Input id={`bulk-cost-${row.costLayerId}`} inputMode="decimal" value={bulkAmounts[row.costLayerId] ?? ''} onChange={event => setBulkAmounts(current => ({ ...current, [row.costLayerId]: event.target.value }))} placeholder="0.0000 = صفر مؤكد" required /></FormField><FormField label="مرجع الفاتورة أو الدليل" htmlFor={`bulk-source-${row.costLayerId}`}><Input id={`bulk-source-${row.costLayerId}`} value={bulkSources[row.costLayerId] ?? ''} onChange={event => setBulkSources(current => ({ ...current, [row.costLayerId]: event.target.value }))} required /></FormField></div>)}
          <FormField label="سبب مراجعة المجموعة" htmlFor="bulk-opening-cost-reason"><Input id="bulk-opening-cost-reason" value={bulkReason} onChange={event => setBulkReason(event.target.value)} required /></FormField>
          {bulkError && <p role="status" className="text-sm text-amber-800">{bulkError}</p>}
        </DialogContent>
        <DialogFooter><DialogCancelButton>إلغاء</DialogCancelButton><Button type="submit" disabled={approveBulk.isPending}>{approveBulk.isPending ? 'جارٍ اعتماد الأرصدة…' : `اعتماد ${selectedRows.length} رصيد`}</Button></DialogFooter>
      </form>
    </Dialog>
  </main>
}
