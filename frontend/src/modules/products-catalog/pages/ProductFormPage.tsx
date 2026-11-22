import { useEffect, useMemo, useState } from 'react'
import { Barcode, FileText, Languages, Plus, ShieldAlert, Trash2 } from 'lucide-react'
import { useNavigate, useParams } from 'react-router-dom'
import { ApiError } from '@/common/api/api-error'
import { Badge, BidiText, Button, Combobox, Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, FormActions, FormField, FormSection, Input, PageHeader, Textarea } from '@/common/components'
import { useCurrentUser } from '@/modules/identity'
import { useCreateProduct, useDuplicateCandidates, useProduct, useUpdateProduct } from '../hooks/use-products'
import type { ProductIdentifierInput, ProductIdentifierKind, ProductLifecycle, ProductResponse, ProductRequest } from '../types/products.types'

const kindOptions = [
  { value: 'ProductCode', label: 'كود الصنف' },
  { value: 'FastCode', label: 'الكود السريع' },
  { value: 'InternalCode', label: 'كود داخلي' },
  { value: 'PrintBarcode', label: 'باركود الطباعة' },
  { value: 'Other', label: 'معرّف آخر' },
]
const lifecycleOptions = [{ value: 'Active', label: 'نشط' }, { value: 'Draft', label: 'مسودة' }, { value: 'Retired', label: 'متوقف' }]

interface ProductFormState {
  nameAr: string
  nameEn: string
  scientificNameCandidate: string
  notes: string
  lifecycle: ProductLifecycle
  legacySourceSystem: string
  legacySourceTable: string
  legacySourceId: string
  identifiers: ProductIdentifierInput[]
}

const emptyState: ProductFormState = { nameAr: '', nameEn: '', scientificNameCandidate: '', notes: '', lifecycle: 'Active', legacySourceSystem: '', legacySourceTable: '', legacySourceId: '', identifiers: [] }

export function ProductFormPage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const user = useCurrentUser()
  const permissions = useMemo(() => new Set(user.data?.permissions ?? []), [user.data?.permissions])
  const isEdit = Boolean(id)
  const product = useProduct(id)
  const create = useCreateProduct()
  const update = useUpdateProduct()
  const canEdit = permissions.has('products.edit')
  const canCreate = permissions.has('products.create')
  const canManageIdentifiers = permissions.has('products.barcode.manage')
  const [form, setForm] = useState<ProductFormState>(emptyState)
  const [token, setToken] = useState(0)
  const [duplicatesOpen, setDuplicatesOpen] = useState(false)
  const [duplicateRequested, setDuplicateRequested] = useState(false)
  const duplicateQuery = useDuplicateCandidates(form.nameAr, form.nameEn, id, duplicateRequested)
  const mutationError = create.error ?? update.error
  const canSubmit = isEdit ? canEdit : canCreate
  const isSaving = create.isPending || update.isPending

  useEffect(() => {
    if (!product.data) return
    setForm({ nameAr: product.data.nameAr, nameEn: product.data.nameEn ?? '', scientificNameCandidate: product.data.scientificNameCandidate ?? '', notes: product.data.notes ?? '', lifecycle: product.data.lifecycle, legacySourceSystem: product.data.legacySourceSystem ?? '', legacySourceTable: product.data.legacySourceTable ?? '', legacySourceId: product.data.legacySourceId ?? '', identifiers: product.data.identifiers.map((item) => ({ kind: item.kind, rawValue: item.rawValue, sourceField: item.sourceField })) })
    setToken(product.data.concurrencyToken)
  }, [product.data?.id])

  const setField = <K extends keyof ProductFormState>(field: K, value: ProductFormState[K]) => setForm((current) => ({ ...current, [field]: value }))
  const setIdentifier = (index: number, patch: Partial<ProductIdentifierInput>) => setForm((current) => ({ ...current, identifiers: current.identifiers.map((item, itemIndex) => itemIndex === index ? { ...item, ...patch } : item) }))
  const addIdentifier = () => setForm((current) => ({ ...current, identifiers: [...current.identifiers, { kind: 'ProductCode', rawValue: '', sourceField: '' }] }))
  const removeIdentifier = (index: number) => setForm((current) => ({ ...current, identifiers: current.identifiers.filter((_, itemIndex) => itemIndex !== index) }))

  const save = () => {
    const request: ProductRequest = { nameAr: form.nameAr, nameEn: form.nameEn || null, scientificNameCandidate: form.scientificNameCandidate || null, notes: form.notes || null, lifecycle: form.lifecycle, identifiers: canManageIdentifiers ? form.identifiers : undefined, legacySourceSystem: form.legacySourceSystem || null, legacySourceTable: form.legacySourceTable || null, legacySourceId: form.legacySourceId || null }
    if (isEdit && id) update.mutate({ id, request: { ...request, concurrencyToken: token } }, { onSuccess: (result) => navigate(`/products/${(result as ProductResponse).id}`) })
    else create.mutate(request, { onSuccess: (result) => navigate(`/products/${(result as ProductResponse).id}`) })
  }

  const checkDuplicates = async () => {
    setDuplicateRequested(true)
    const result = await duplicateQuery.refetch()
    setDuplicatesOpen((result.data?.length ?? 0) > 0)
  }

  if (isEdit && product.isLoading) return <div className="py-16 text-center text-sm text-slate-500">جاري تحميل بيانات الصنف...</div>
  if (isEdit && (product.isError || !product.data)) return <div className="rounded-xl border border-rose-200 bg-rose-50 p-6 text-sm text-rose-800">تعذر تحميل بيانات الصنف. ارجع للقائمة وحاول مرة تانية.</div>

  return <div className="space-y-5">
    <PageHeader title={isEdit ? 'تعديل بيانات الصنف' : 'إضافة صنف جديد'} breadcrumbs={[{ label: 'الأصناف', href: '/products' }, { label: isEdit ? 'تعديل' : 'صنف جديد' }]} subtitle="احفظ هوية الصنف والبيانات التي تم اعتمادها فقط. لا يتم إنشاء تحويلات عبوة أو أسعار تلقائية." />
    {!canSubmit && <div className="rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-900"><ShieldAlert className="me-2 inline size-4" />البيانات للعرض فقط؛ لا تملك صلاحية تعديل الصنف.</div>}
    {mutationError && <div role="alert" className="rounded-xl border border-rose-200 bg-rose-50 p-4 text-sm text-rose-800">{mutationError instanceof ApiError && mutationError.status === 409 ? 'الصنف اتعدل من مستخدم آخر. أعد تحميل الصفحة وراجع التعديلات.' : mutationError instanceof ApiError && mutationError.status === 403 ? 'لا تملك الصلاحية المطلوبة لتنفيذ التعديل.' : 'تعذر حفظ بيانات الصنف. راجع الحقول وحاول مرة تانية.'}</div>}
    <form onSubmit={(event) => { event.preventDefault(); if (canSubmit) save() }} className="space-y-5">
      <FormSection title="بيانات الصنف الأساسية" description="الأسماء والاسم العلمي المرشح للبحث فقط." icon={<Languages className="size-4" />}>
        <div className="grid gap-4 md:grid-cols-2">
          <FormField label="اسم الصنف بالعربية" required><Input value={form.nameAr} onChange={(event) => setField('nameAr', event.target.value)} disabled={!canSubmit} placeholder="مثال: باراسيتامول 500 مجم" /></FormField>
          <FormField label="الاسم بالإنجليزية"><Input value={form.nameEn} onChange={(event) => setField('nameEn', event.target.value)} disabled={!canSubmit} dir="ltr" placeholder="مثال: Paracetamol 500 mg" /></FormField>
          <FormField label="المادة الفعالة المرشحة" hint="بيانات بحثية مرشحة وليست قرار تكافؤ علاجي."><Input value={form.scientificNameCandidate} onChange={(event) => setField('scientificNameCandidate', event.target.value)} disabled={!canSubmit} placeholder="مثال: Paracetamol" dir="ltr" /></FormField>
          <FormField label="حالة الصنف"><Combobox value={form.lifecycle} onChange={(value) => setField('lifecycle', value as ProductLifecycle)} options={lifecycleOptions} disabled={!canSubmit} /></FormField>
        </div>
        <FormField label="ملاحظات الصنف"><Textarea value={form.notes} onChange={(event) => setField('notes', event.target.value)} disabled={!canSubmit} placeholder="ملاحظات تشغيلية آمنة، من غير تفسير لحقول قديمة غير محسومة." /></FormField>
        <Button type="button" variant="outline" onClick={() => void checkDuplicates()} disabled={!form.nameAr.trim() || duplicateQuery.isFetching} className="gap-2"><SearchIcon />{duplicateQuery.isFetching ? 'جاري المراجعة...' : 'مراجعة تشابه الأصناف'}</Button>
      </FormSection>

      <FormSection title="المعرّفات والباركود" description="القيم الخام محفوظة كما أدخلتها، والأصفار في بداية الباركود لا تُحذف." icon={<Barcode className="size-4" />}>
        {!canManageIdentifiers && <div className="rounded-lg border border-slate-200 bg-slate-50 p-3 text-xs text-slate-600">لا تملك صلاحية إدارة المعرّفات؛ بيانات الباركود الحالية للعرض فقط.</div>}
        <div className="space-y-3">
          {form.identifiers.map((identifier, index) => <div key={`${index}-${identifier.kind}`} className="grid gap-3 rounded-xl border border-slate-200 bg-slate-50/60 p-3 md:grid-cols-[180px_minmax(0,1fr)_minmax(0,1fr)_auto] md:items-end">
            <FormField label="نوع المعرّف"><Combobox value={identifier.kind} onChange={(value) => setIdentifier(index, { kind: value as ProductIdentifierKind })} options={kindOptions} disabled={!canManageIdentifiers} /></FormField>
            <FormField label="القيمة" required><Input value={identifier.rawValue} onChange={(event) => setIdentifier(index, { rawValue: event.target.value })} disabled={!canManageIdentifiers} dir="ltr" placeholder="000123" /></FormField>
            <FormField label="حقل المصدر إن وُجد"><Input value={identifier.sourceField ?? ''} onChange={(event) => setIdentifier(index, { sourceField: event.target.value })} disabled={!canManageIdentifiers} dir="ltr" placeholder="product_print_barcode" /></FormField>
            {canManageIdentifiers && <Button type="button" variant="outline" onClick={() => removeIdentifier(index)} aria-label="حذف المعرّف" className="gap-1 text-rose-700 hover:bg-rose-50"><Trash2 className="size-4" />حذف</Button>}
          </div>)}
        </div>
        {canManageIdentifiers && <Button type="button" variant="outline" onClick={addIdentifier} className="gap-2"><Plus className="size-4" />إضافة معرّف</Button>}
      </FormSection>

      <FormSection title="هوية المصدر ودليل البيانات" description="حقول المصدر محفوظة للتطابق والمراجعة، وليست تفسيرًا تلقائيًا لمعنى الصنف." icon={<FileText className="size-4" />}>
        <div className="grid gap-4 md:grid-cols-3">
          <FormField label="النظام المصدر"><Input value={form.legacySourceSystem} onChange={(event) => setField('legacySourceSystem', event.target.value)} disabled={!canSubmit} dir="ltr" placeholder="LegacySqlServer" /></FormField>
          <FormField label="جدول المصدر"><Input value={form.legacySourceTable} onChange={(event) => setField('legacySourceTable', event.target.value)} disabled={!canSubmit} dir="ltr" placeholder="Products" /></FormField>
          <FormField label="رقم الصنف في المصدر"><Input value={form.legacySourceId} onChange={(event) => setField('legacySourceId', event.target.value)} disabled={!canSubmit} dir="ltr" placeholder="33001" /></FormField>
        </div>
        <div className="rounded-lg border border-amber-200 bg-amber-50 p-3 text-xs leading-6 text-amber-900">بيانات العلبة والوحدة والتحويلات وأسعار الشراء والبيع تفضل غير محسومة لحد ما يتم اعتماد معناها من أصحاب المصلحة. لن يتم استخدامها لتعديل الرصيد.</div>
      </FormSection>
      <FormActions onSubmit={save} onCancel={() => navigate(isEdit && id ? `/products/${id}` : '/products')} submitLabel={isEdit ? 'حفظ التعديلات' : 'حفظ الصنف'} isSubmitting={isSaving} canSubmit={canSubmit} sticky />
    </form>

    <Dialog open={duplicatesOpen} onOpenChange={setDuplicatesOpen} size="lg">
      <DialogHeader onClose={() => setDuplicatesOpen(false)}><DialogTitle>راجع تشابه الأصناف</DialogTitle><DialogDescription>النتائج متشابهة بالاسم فقط، ولن يتم دمجها أو اعتبارها تكرارًا مؤكدًا تلقائيًا.</DialogDescription></DialogHeader>
      <DialogContent><div className="space-y-2">{(duplicateQuery.data ?? []).map((candidate) => <button key={candidate.id} type="button" onClick={() => { setDuplicatesOpen(false); navigate(`/products/${candidate.id}`) }} className="flex w-full items-center justify-between rounded-lg border border-slate-200 p-3 text-start hover:bg-emerald-50/50"><span><span className="block font-bold">{candidate.nameAr}</span><span className="text-xs text-slate-500">{candidate.nameEn ? <BidiText>{candidate.nameEn}</BidiText> : 'بدون اسم إنجليزي'} · {candidate.lifecycle === 'Retired' ? 'متوقف' : 'نشط'}</span></span><Badge variant="warning">تشابه اسم</Badge></button>)}</div></DialogContent>
      <DialogFooter><Button variant="outline" onClick={() => setDuplicatesOpen(false)}>إغلاق</Button></DialogFooter>
    </Dialog>
  </div>
}

function SearchIcon() { return <span aria-hidden="true">⌕</span> }
