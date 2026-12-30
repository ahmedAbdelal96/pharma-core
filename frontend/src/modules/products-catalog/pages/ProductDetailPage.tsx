import { formatFullDateTime } from '@/common/utils/date-formatter'
import { useState } from 'react'
import { ArrowRight, Check, ChevronDown, ChevronUp, History, PackageOpen, Pencil, Plus, RotateCcw, ShieldAlert, Tag, Trash2 } from 'lucide-react'
import { useNavigate, useParams } from 'react-router-dom'
import { ApiError } from '@/common/api/api-error'
import { Badge, BidiText, Button, Card, CardContent, CardHeader, CardTitle, DataTable, Dialog, DialogCancelButton, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, ErrorState, FormField, Input, PageHeader, Pagination, Textarea } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { useLegacyProductArchiveHistory } from '@/modules/legacy-import'
import { formatDecimalDisplay, isValidDecimal } from '@/common/utils/decimal-parser'
import { subtractExact } from '@/common/utils/exact-money'
import type { LegacyProductArchiveRow } from '@/modules/legacy-import'
import { useActivateProduct, useProduct, useProductHistory, useProductPrices, useRestoreProduct, useRetireProduct, useUpdateProduct } from '../hooks/use-products'
import type { ProductLifecycle } from '../types/products.types'
import { AlternativeDataDialog, LabelQueueDialog } from '../components/ProductOperationsDialogs'
import { useProductOperationsMutations } from '../hooks/use-product-operations'
import { printProductLabels } from '../utils/label-print'

const lifecycleLabels: Record<ProductLifecycle, string> = { Draft: 'مسودة', Active: 'نشط', Retired: 'متوقف' }
const lifecycleVariants: Record<ProductLifecycle, 'secondary' | 'success' | 'warning'> = { Draft: 'secondary', Active: 'success', Retired: 'warning' }

export function ProductDetailPage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const user = useCurrentUser()
  const productQuery = useProduct(id)
  const canEdit = user.data?.permissions.includes('products.edit') ?? false
  const canManageBarcodes = canEdit && (user.data?.permissions.includes('products.barcode.manage') ?? false)
  const canManageLabels = user.data?.permissions.includes('products.barcode.manage') ?? false
  const canDelete = user.data?.permissions.includes('products.delete') ?? false
  const canViewAudit = user.data?.permissions.includes('identity.audit.view') ?? false
  const canViewPackaging = user.data?.permissions.includes('products.packaging.view') ?? false
  const canViewLegacyEvidence = user.data?.permissions.includes('legacy.staging.view') || user.data?.permissions.includes('products.import') || false
  const [activeTab, setActiveTab] = useState<'details' | 'identifiers' | 'prices' | 'audit'>('details')
  const [archivePage, setArchivePage] = useState(1)
  const [archivePageSize, setArchivePageSize] = useState(25)
  const [expandedArchiveRowId, setExpandedArchiveRowId] = useState<string | null>(null)
  const [lifecycleDialogOpen, setLifecycleDialogOpen] = useState(false)
  const [reason, setReason] = useState('')
  const [barcodeDialogOpen, setBarcodeDialogOpen] = useState(false)
  const [barcodeValue, setBarcodeValue] = useState('')
  const [alternativeOpen, setAlternativeOpen] = useState(false)
  const [labelQueueOpen, setLabelQueueOpen] = useState(false)
  const [labelMessage, setLabelMessage] = useState<string | null>(null)
  const productOps = useProductOperationsMutations()
  const retire = useRetireProduct()
  const restore = useRestoreProduct()
  const activate = useActivateProduct()
  const updateProduct = useUpdateProduct()
  const historyQuery = useProductHistory(id, canViewAudit && activeTab === 'audit')
  const canViewLegacyArchive = user.data?.permissions.includes('legacy.staging.view') ?? false
  const pricesQuery = useProductPrices(id, activeTab === 'prices')
  const archiveHistoryQuery = useLegacyProductArchiveHistory(id, archivePage, archivePageSize, canViewLegacyArchive && activeTab === 'prices')

  if (productQuery.isLoading) return <div className="py-16 text-center text-sm text-slate-500">جاري تحميل بيانات الصنف...</div>
  if (productQuery.isError || !productQuery.data) return <ErrorState onRetry={() => void productQuery.refetch()} message="تعذر تحميل بيانات الصنف. تأكد من الصلاحية وحاول مرة تانية." />

  const product = productQuery.data
  const isRetired = product.lifecycle === 'Retired'
  const isDraft = product.lifecycle === 'Draft'
  const LifecycleIcon = isRetired ? RotateCcw : Trash2
  const lifecycleMutation = isRetired ? restore : retire
  const lifecycleError = activate.error ?? retire.error ?? restore.error
  const lifecyclePending = activate.isPending || retire.isPending || restore.isPending
  const saveBarcode = () => {
    const rawValue = barcodeValue.trim()
    if (!id || !rawValue || !canManageBarcodes) return
    updateProduct.mutate({
      id,
      request: {
        nameAr: product.nameAr,
        nameEn: product.nameEn ?? null,
        scientificNameCandidate: product.scientificNameCandidate ?? null,
        notes: product.notes ?? null,
        concurrencyToken: product.concurrencyToken,
        identifiers: [
          ...product.identifiers.map(({ id: identifierId, kind, rawValue: existingValue, sourceField }) => ({ id: identifierId, kind, rawValue: existingValue, sourceField })),
          { kind: 'PrintBarcode', rawValue },
        ],
      },
    }, { onSuccess: () => { setBarcodeValue(''); setBarcodeDialogOpen(false) } })
  }
  const archiveRows = archiveHistoryQuery.data?.items ?? []
  const archiveColumns: ColumnDef<LegacyProductArchiveRow>[] = [
    { id: 'kind', header: 'نوع الحركة', cell: ({ row }) => <span className="font-semibold">{archiveTableLabel(row.sourceTable)}</span> },
    { id: 'reference', header: 'رقم المستند', cell: ({ row }) => <BidiText>{archiveDocumentNumber(row) || '—'}</BidiText> },
    { id: 'date', header: 'التاريخ', cell: ({ row }) => <BidiText>{archiveTimestampDisplay(archiveEventDate(row))}</BidiText> },
    { id: 'before', header: 'الرصيد قبل', align: 'end', cell: ({ row }) => <BidiText>{archiveBalance(row, 'old_amount')}</BidiText> },
    { id: 'quantity', header: 'كمية الحركة', align: 'end', cell: ({ row }) => <BidiText>{archiveMovementQuantity(row)}</BidiText> },
    { id: 'after', header: 'الرصيد بعد', align: 'end', cell: ({ row }) => <BidiText>{archiveBalance(row, 'new_amount')}</BidiText> },
    { id: 'expiry', header: 'الصلاحية', cell: ({ row }) => <BidiText>{archiveExpiryDisplay(archiveValue(row, ['exp_date']))}</BidiText> },
    { id: 'details', header: '', align: 'center', width: '7rem', cell: ({ row }) => { const key = archiveRowId(row); const isExpanded = expandedArchiveRowId === key; return <Button type="button" variant="ghost" size="sm" aria-expanded={isExpanded} aria-label={isExpanded ? 'إخفاء تفاصيل الحركة' : 'عرض تفاصيل الحركة'} onClick={() => setExpandedArchiveRowId(isExpanded ? null : key)}>{isExpanded ? <ChevronUp className="size-4" /> : <ChevronDown className="size-4" />}<span className="ms-1">التفاصيل</span></Button> } },
  ]
  const submitLifecycleChange = () => {
    if (!id || !reason.trim()) return
    const request = { id, concurrencyToken: product.concurrencyToken, reason: reason.trim() }
    const onSuccess = () => { setReason(''); setLifecycleDialogOpen(false) }
    if (isDraft) activate.mutate(request, { onSuccess })
    else lifecycleMutation.mutate(request, { onSuccess })
  }

  return <div className="mx-auto max-w-6xl space-y-5">
    <Button variant="ghost" size="sm" className="gap-2" onClick={() => navigate('/products')}><ArrowRight className="size-4" />العودة لقائمة الأصناف</Button>
    <PageHeader title={product.nameAr} subtitle={product.nameEn ? <BidiText>{product.nameEn}</BidiText> : 'بدون اسم إنجليزي'} status={<Badge variant={lifecycleVariants[product.lifecycle]} dot>{lifecycleLabels[product.lifecycle]}</Badge>} primaryAction={canEdit ? { label: 'تعديل بيانات الصنف', icon: <Pencil className="size-4" />, onClick: () => navigate(`/products/${product.id}/edit`) } : undefined} />
    <div className="flex flex-wrap justify-end gap-2">{canViewPackaging && <Button variant="outline" className="gap-2" onClick={() => navigate(`/products/${product.id}/packaging`)}><PackageOpen className="size-4" />تعريف العبوة والوحدات</Button>}{canEdit && <Button type="button" variant="outline" onClick={() => setAlternativeOpen(true)}>بيانات البدائل الموثقة</Button>}{canManageLabels && <><Button type="button" variant="outline" disabled={productOps.enqueueLabel.isPending} onClick={() => void productOps.enqueueLabel.mutateAsync({ productId: product.id, quantity: 1, source: 'Manual' }).then(item => { setLabelMessage(printProductLabels([item]) ? 'اتفتحت طباعة الليبل.' : 'اتجهز الليبل، بس المتصفح ما فتحش الطباعة. هتلاقيه في ليبل الأسعار.') }).catch(() => setLabelMessage('تعذر تجهيز الليبل. راجع سعر البيع والوحدة المعتمدة.'))}>اطبع ليبل الصنف</Button><Button type="button" variant="outline" onClick={() => setLabelQueueOpen(true)}>ليبل الأسعار</Button></>}</div>{labelMessage && <p role="status" className="rounded-lg border border-success/30 bg-success-muted/40 p-3 text-sm font-bold text-success">{labelMessage}</p>}
    {!canEdit && <div className="flex items-center gap-2 rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-900"><ShieldAlert className="size-4" />أنت في وضع العرض فقط. لا تملك صلاحية تعديل الصنف.</div>}
    {(activate.isError || retire.isError || restore.isError) && <div role="alert" className="rounded-xl border border-rose-200 bg-rose-50 p-4 text-sm text-rose-800">{lifecycleError instanceof ApiError && lifecycleError.status === 409 ? 'الصنف اتعدل من مستخدم آخر. أعد تحميل الصفحة قبل تغيير حالته.' : 'تعذر تغيير حالة الصنف.'}</div>}
    <div className="flex gap-2 overflow-x-auto border-b border-slate-200" role="tablist" aria-label="أقسام بيانات الصنف">
      {([{ id: 'details', label: 'البيانات الأساسية', icon: null }, { id: 'identifiers', label: 'المعرّفات والباركود', icon: null }, ...(canViewLegacyArchive ? [{ id: 'prices' as const, label: 'الأسعار والحركات', icon: <History className="size-4" /> }] : []), { id: 'audit', label: 'سجل التدقيق', icon: <History className="size-4" /> }] as const).map((tab) => <button key={tab.id} type="button" role="tab" aria-selected={activeTab === tab.id} onClick={() => setActiveTab(tab.id)} className={`flex items-center gap-2 border-b-2 px-4 py-3 text-sm font-semibold ${activeTab === tab.id ? 'border-emerald-600 text-emerald-800' : 'border-transparent text-slate-500 hover:text-slate-900'}`}>{tab.icon}{tab.label}</button>)}
    </div>

    {activeTab === 'details' && <div className="grid gap-5 lg:grid-cols-2">
      <Card><CardHeader><CardTitle>هوية الصنف</CardTitle></CardHeader><CardContent className="grid gap-4 sm:grid-cols-2"><Info label="الاسم بالعربية" value={product.nameAr} /><Info label="الاسم بالإنجليزية" value={product.nameEn} bidi /><Info label="المادة الفعالة المرشحة" value={product.scientificNameCandidate} bidi /><Info label="الحالة" value={lifecycleLabels[product.lifecycle]} /><Info label="آخر تحديث" value={formatFullDateTime(product.updatedAtUtc)} bidi /></CardContent></Card>
      {product.legacySourceSystem && canViewLegacyEvidence && <Card className="lg:col-span-2"><CardHeader><CardTitle>بيانات الشركة والعبوة والأسعار</CardTitle></CardHeader><CardContent className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3"><Info label="الشركة" value={product.legacyEvidenceCandidates.companyNameAr} /><Info label="اسم الشركة بالإنجليزية" value={product.legacyEvidenceCandidates.companyNameEn} bidi /><Info label="المجموعة" value={product.legacyEvidenceCandidates.groupNameAr} /><Info label="الوصف" value={product.legacyEvidenceCandidates.descriptionNameAr} /><Info label="الوحدة الأولى" value={product.legacyEvidenceCandidates.unit1Name} /><Info label="الوحدة الثانية" value={product.legacyEvidenceCandidates.unit2Name} /><Info label="الوحدة الثالثة" value={product.legacyEvidenceCandidates.unit3Name} /><Info label="وصف العبوة" value={product.unitEvidence.message} /><Info label="حالة العبوة" value={product.unitEvidence.status === 'Approved' ? 'معتمد' : 'غير محسوم'} /><Info label="سعر البيع" value={formatDecimalDisplay(product.legacyEvidenceCandidates.sellPrice)} bidi /><Info label="سعر الشراء" value={formatDecimalDisplay(product.legacyEvidenceCandidates.buyPrice)} bidi /><Info label="السعر الضريبي" value={formatDecimalDisplay(product.legacyEvidenceCandidates.taxPrice)} bidi /><p className="text-xs leading-6 text-slate-600 sm:col-span-2 lg:col-span-3">الأسعار المعتمدة وسجل حركة الصنف متاحين في تبويب «الأسعار والحركات».</p></CardContent></Card>}
      <Card className="lg:col-span-2"><CardHeader><CardTitle>ملاحظات الصنف</CardTitle></CardHeader><CardContent><p className="whitespace-pre-wrap text-sm leading-7 text-slate-700">{product.notes || 'لا توجد ملاحظات مسجلة.'}</p></CardContent></Card>
    </div>}

    {activeTab === 'identifiers' && <Card><CardHeader className="flex flex-row items-center justify-between gap-3"><CardTitle className="flex items-center gap-2"><Tag className="size-4" />المعرّفات المسجلة</CardTitle>{canManageBarcodes && <Button type="button" size="sm" onClick={() => { updateProduct.reset(); setBarcodeValue(''); setBarcodeDialogOpen(true) }}><Plus className="size-4" />إضافة باركود</Button>}</CardHeader><CardContent>{product.identifiers.length === 0 ? <p className="py-8 text-center text-sm text-slate-500">لا توجد معرّفات مسجلة لهذا الصنف.</p> : <div className="space-y-2">{product.identifiers.map((identifier) => <div key={identifier.id} className="grid gap-2 rounded-xl border border-slate-200 p-3 sm:grid-cols-[180px_minmax(0,1fr)_160px] sm:items-center"><div><p className="text-xs text-slate-500">نوع المعرّف</p><p className="font-semibold">{identifier.kind === 'PrintBarcode' ? 'باركود' : identifier.kind === 'ProductCode' ? 'كود الصنف' : identifier.kind === 'FastCode' ? 'كود سريع' : identifier.kind === 'InternalCode' ? 'كود داخلي' : 'معرّف آخر'}</p></div><div><p className="text-xs text-slate-500">القيمة</p><BidiText className="font-semibold">{identifier.rawValue}</BidiText></div><Badge variant={identifier.conflictStatus === 'AMBIGUOUS' ? 'warning' : 'success'}>{identifier.conflictStatus === 'AMBIGUOUS' ? 'يحتاج اختيار' : 'واضح'}</Badge></div>)}</div>}</CardContent></Card>}

    {activeTab === 'prices' && canViewLegacyArchive && <div className="space-y-4">
      <Card><CardHeader><CardTitle>أسعار البيع الحالية</CardTitle></CardHeader><CardContent>
        {pricesQuery.isLoading ? <p className="py-5 text-center text-sm text-slate-500">جاري تحميل الأسعار...</p> : pricesQuery.isError ? <ErrorState onRetry={() => void pricesQuery.refetch()} message="تعذر تحميل أسعار البيع الحالية." /> : (pricesQuery.data?.length ?? 0) === 0 ? <p className="py-5 text-center text-sm text-slate-500">لا توجد أسعار بيع مسجلة للصنف.</p> : <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">{pricesQuery.data?.map((price) => <div key={price.id} className="rounded-xl border border-slate-200 bg-slate-50 p-3"><div className="flex items-start justify-between gap-2"><p className="font-semibold">{price.unitNameAr}</p><Badge variant={price.status === 'Active' ? 'success' : 'secondary'}>{price.status === 'Active' ? 'ساري' : 'سابق'}</Badge></div><p className="mt-2 text-xl font-bold"><BidiText>{formatDecimalDisplay(price.priceText)}</BidiText> <span className="text-xs font-medium">{price.currency}</span></p><p className="mt-1 text-xs text-slate-500">من {formatFullDateTime(price.effectiveFromUtc)}</p></div>)}</div>}
      </CardContent></Card>
      <Card><CardHeader><CardTitle>سجل حركة الصنف</CardTitle><p className="text-sm text-slate-600">الرصيد قبل وبعد يظهر لما يكون مسجلًا في الحركة. علامة — معناها إن القيمة غير متاحة؛ بعض الصفوف تعرض أرصدة مسجلة وليست حركة.</p></CardHeader><CardContent className="p-0">
        <DataTable
          columns={archiveColumns}
          data={archiveRows}
          isLoading={archiveHistoryQuery.isLoading}
          error={archiveHistoryQuery.isError ? 'تعذر تحميل سجل الحركة.' : null}
          onRetry={() => void archiveHistoryQuery.refetch()}
          getRowId={archiveRowId}
          emptyTitle="مفيش حركات مسجلة للصنف ده"
          emptyDescription="حركات الصنف هتظهر هنا بعد تسجيلها."
          expandedRowIds={new Set(expandedArchiveRowId ? [expandedArchiveRowId] : [])}
          renderExpandedRow={(row) => <dl className="grid gap-3 p-2 sm:grid-cols-2 lg:grid-cols-4">{archiveDetails(row).map(([label, value]) => <div key={label} className="min-w-0"><dt className="text-xs text-muted-foreground">{label}</dt><dd className="mt-1 break-words text-sm font-medium"><BidiText>{value}</BidiText></dd></div>)}</dl>}
        />
        <Pagination pageIndex={archivePage - 1} pageSize={archivePageSize} totalCount={archiveHistoryQuery.data?.totalCount ?? 0} onPageChange={(next) => { setArchivePage(next + 1); setExpandedArchiveRowId(null) }} onPageSizeChange={(size) => { setArchivePageSize(size); setArchivePage(1); setExpandedArchiveRowId(null) }} pageSizeOptions={[10, 25, 50, 100]} />
      </CardContent></Card>
    </div>}

    {activeTab === 'audit' && <Card><CardHeader><CardTitle>سجل تدقيق الصنف</CardTitle></CardHeader><CardContent>{!canViewAudit ? <p className="py-8 text-center text-sm text-slate-500">سجل التدقيق متاح للمستخدمين المصرح لهم فقط.</p> : historyQuery.isLoading ? <p className="py-8 text-center text-sm text-slate-500">جاري تحميل سجل التدقيق...</p> : historyQuery.data?.items.length ? <div className="divide-y divide-slate-100">{historyQuery.data.items.map((event) => <div key={event.id} className="flex items-start justify-between gap-4 py-3"><div><p className="font-semibold">{event.eventType}</p><p className="text-xs text-slate-500">{event.reason || 'بدون سبب مسجل'}</p></div><BidiText className="text-xs text-slate-400">{formatFullDateTime(event.occurredAtUtc)}</BidiText></div>)}</div> : <p className="py-8 text-center text-sm text-slate-500">لا توجد أحداث تدقيق للصنف حتى الآن.</p>}</CardContent></Card>}

    {isDraft && canEdit && <div className="flex justify-end"><Button variant="outline" className="gap-2 text-emerald-800" onClick={() => setLifecycleDialogOpen(true)}><Check className="size-4" />اعتماد الصنف للبيع</Button></div>}
    {!isDraft && canDelete && <div className="flex justify-end"><Button variant="outline" className="gap-2 text-amber-800" onClick={() => setLifecycleDialogOpen(true)}><LifecycleIcon className="size-4" />{isRetired ? 'إعادة تفعيل الصنف' : 'إيقاف الصنف'}</Button></div>}
    <AlternativeDataDialog productId={product.id} open={alternativeOpen} onOpenChange={setAlternativeOpen} /><LabelQueueDialog open={labelQueueOpen} onOpenChange={setLabelQueueOpen} /><Dialog open={barcodeDialogOpen} onOpenChange={(open) => { setBarcodeDialogOpen(open); if (!open) { setBarcodeValue(''); updateProduct.reset() } }} size="md">
      <DialogHeader><DialogTitle>إضافة باركود للصنف</DialogTitle><DialogDescription>اكتب الباركود كما هو مطبوع على العبوة. الأصفار في بدايته هتفضل محفوظة.</DialogDescription></DialogHeader>
      <DialogContent>
        <FormField label="الباركود" htmlFor="product-barcode-value" required hint="لحد ١٢٠ حرفًا.">
          <Input id="product-barcode-value" value={barcodeValue} onChange={(event) => setBarcodeValue(event.target.value)} dir="ltr" inputMode="text" maxLength={120} autoFocus placeholder="مثال: 622..." onKeyDown={(event) => { if (event.key === 'Enter') { event.preventDefault(); saveBarcode() } }} />
        </FormField>
        {updateProduct.error && <p role="alert" className="text-sm text-destructive">{updateProduct.error instanceof ApiError && updateProduct.error.status === 409 ? 'الصنف اتعدل من مستخدم تاني. أعد تحميل بياناته وجرب تاني.' : updateProduct.error instanceof ApiError && updateProduct.error.status === 403 ? 'مش معاك صلاحية إضافة باركود.' : 'تعذرت إضافة الباركود. تأكد إنه مش مسجل لصنف تاني.'}</p>}
      </DialogContent>
      <DialogFooter><DialogCancelButton disabled={updateProduct.isPending}>إلغاء</DialogCancelButton><Button type="button" onClick={saveBarcode} disabled={!barcodeValue.trim() || updateProduct.isPending}>{updateProduct.isPending ? 'جاري الحفظ...' : 'حفظ الباركود'}</Button></DialogFooter>
    </Dialog>
    <Dialog open={lifecycleDialogOpen} onOpenChange={setLifecycleDialogOpen} size="md"><DialogHeader onClose={() => setLifecycleDialogOpen(false)}><DialogTitle>{isDraft ? 'اعتماد الصنف للبيع' : isRetired ? 'إعادة تفعيل الصنف' : 'إيقاف الصنف'}</DialogTitle><DialogDescription>{isDraft ? 'يتطلب الاعتماد مراجعة واعتماد دليل العبوة والأسعار الفعالة لكل وحدة قابلة للبيع.' : 'اكتب سببًا واضحًا ليظهر في سجل التدقيق.'}</DialogDescription></DialogHeader><DialogContent><FormField label="سبب تغيير الحالة" required><Textarea value={reason} onChange={(event) => setReason(event.target.value)} placeholder="مثال: تمت مراجعة بيانات الصنف واعتماد حالته التشغيلية." /></FormField>{lifecycleError && <p className="text-sm text-rose-700">تعذر تنفيذ العملية. راجع إعدادات الصنف وأعد تحميل الصفحة عند ظهور تعارض.</p>}</DialogContent><DialogFooter><DialogCancelButton onClick={() => setLifecycleDialogOpen(false)}>إلغاء</DialogCancelButton><Button onClick={submitLifecycleChange} disabled={!reason.trim() || lifecyclePending}>{lifecyclePending ? 'جاري الحفظ...' : 'تأكيد'}</Button></DialogFooter></Dialog>
  </div>
}

function Info({ label, value, bidi = false }: { label: string; value?: string | null; bidi?: boolean }) {
  return <div><p className="text-xs font-semibold text-slate-500">{label}</p><p className="mt-1 text-sm font-bold text-slate-900">{value ? (bidi ? <BidiText>{value}</BidiText> : value) : 'غير مسجل'}</p></div>
}

function archiveRowId(row: LegacyProductArchiveRow) {
  return `${row.sourceTable}-${row.rowOrdinal}`
}

function archiveValue(row: LegacyProductArchiveRow, fields: readonly string[]) {
  for (const field of fields) {
    const value = row.fields[field]
    if (value) return value
  }
  return null
}

function archiveBalance(row: LegacyProductArchiveRow, field: 'old_amount' | 'new_amount') {
  const value = archiveValue(row, [field])
  return value === null ? '—' : formatDecimalDisplay(value)
}

function archiveMovementQuantity(row: LegacyProductArchiveRow) {
  const before = archiveValue(row, ['old_amount'])
  const after = archiveValue(row, ['new_amount'])
  if (before !== null && after !== null && isValidDecimal(before) && isValidDecimal(after)) {
    const change = subtractExact(after, before)
    return `${change.startsWith('-') || change === '0' ? '' : '+'}${formatDecimalDisplay(change)}`
  }
  if (row.sourceTable === 'Product_Amount') return '—'
  return formatDecimalDisplay(archiveValue(row, ['amount', 'back_amount']))
}

function archiveDocumentNumber(row: LegacyProductArchiveRow) {
  const notice = archiveValue(row, ['form_notice'])
  return notice?.match(/فاتورة\s+(?:بيع|شراء)\s+رقم\s*([0-9٠-٩]+)/)?.[1] ?? null
}

function archiveDetails(row: LegacyProductArchiveRow): [string, string][] {
  const details: [string, string][] = []
  const notice = archiveValue(row, ['form_notice', 'note'])
  if (notice) details.push(['بيان الحركة', notice])
  const expiry = archiveValue(row, ['exp_date'])
  if (expiry) details.push(['الصلاحية', archiveExpiryDisplay(expiry)])
  if (details.length === 0) details.push(['بيان الحركة', 'لا توجد تفاصيل إضافية مسجلة'])
  return details
}

function archiveEventDate(row: LegacyProductArchiveRow) {
  const dates = ['insert_date', 'update_date', 'bill_date', 'purchase_date', 'sales_date', 'date']
    .map((field) => row.fields[field])
    .filter((value): value is string => Boolean(value))
  return dates.reduce<string | null>((latest, value) => latest === null || value > latest ? value : latest, null)
}

function archiveTimestampDisplay(value: string | null | undefined) {
  if (!value) return '—'
  return formatFullDateTime(value)
}

function archiveExpiryDisplay(value: string | null | undefined) {
  if (!value) return '—'
  return /^\d{4}-\d{2}-\d{2}/.test(value) ? value.slice(0, 10) : value
}

function archiveTableLabel(table: string) {
  const labels: Record<string, string> = { Product_Amount: 'رصيد الصنف', Product_amount_Change: 'تغيير رصيد', Product_amount_update: 'تعديل رصيد', Product_amount_reg_update: 'تسجيل تعديل رصيد', Product_Vendor: 'سعر الصنف عند المورّد', Purchase_details: 'فاتورة شراء', Back_purchase_details: 'مرتجع شراء', Sales_details: 'فاتورة بيع', Back_Sales_details: 'مرتجع بيع' }
  return labels[table] ?? table
}

