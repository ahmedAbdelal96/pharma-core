import { useEffect, useMemo, useState } from 'react'
import { Barcode, Languages, PackageOpen, Plus, ShieldAlert, Trash2 } from 'lucide-react'
import { useNavigate, useParams } from 'react-router-dom'
import { ApiError } from '@/common/api/api-error'
import { Badge, BidiText, Button, Combobox, Dialog, DialogCancelButton, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, FormActions, FormField, FormSection, Input, PageHeader, SearchField, Textarea } from '@/common/components'
import { useCurrentUser } from '@/modules/identity'
import { useCreateProduct, useCreateProductPrice, useDuplicateCandidates, useProduct, useProductPrices, useUpdateProduct } from '../hooks/use-products'
import { useApprovePackaging, useCreatePackagingDraft, usePackagingDefinition, usePackagingUnits } from '../hooks/use-packaging'
import { deriveUnitPriceText, dividePackagingFactors, manualPriceDiffersFromDerived, multiplyPackagingFactors } from '../utils/packaging-decimal'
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
  isExpiryTracked: boolean
  nameEn: string
  scientificNameCandidate: string
  notes: string
  lifecycle: ProductLifecycle
  identifiers: ProductIdentifierInput[]
}

interface PackagingFormRow {
  unitDefinitionId: string | null
  unitsInPreviousLevel: string
  priceText: string
  isManualPrice: boolean
}

function isPositiveMoneyText(text: string): boolean {
  const value = text.trim()
  if (!/^\d+(?:\.\d{1,4})?$/.test(value)) return false
  return /[1-9]/.test(value)
}

const emptyState: ProductFormState = { nameAr: '', isExpiryTracked: true, nameEn: '', scientificNameCandidate: '', notes: '', lifecycle: 'Active', identifiers: [] }

export function ProductFormPage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const user = useCurrentUser()
  const permissions = useMemo(() => new Set(user.data?.permissions ?? []), [user.data?.permissions])
  const isEdit = Boolean(id)
  const product = useProduct(id)
  const packaging = usePackagingDefinition(id)
  const packagingUnits = usePackagingUnits()
  const prices = useProductPrices(id, isEdit)
  const create = useCreateProduct()
  const update = useUpdateProduct()
  const createPackagingDraft = useCreatePackagingDraft()
  const approvePackaging = useApprovePackaging()
  const createPrice = useCreateProductPrice()
  const canEdit = permissions.has('products.edit')
  const canCreate = permissions.has('products.create')
  const canManageIdentifiers = permissions.has('products.barcode.manage')
  const canViewPackaging = permissions.has('products.packaging.view')
  const canManageCommercialSetup = permissions.has('products.packaging.edit') && permissions.has('products.packaging.approve') && permissions.has('products.prices.edit')
  const [form, setForm] = useState<ProductFormState>(emptyState)
  const [token, setToken] = useState(0)
  const [duplicatesOpen, setDuplicatesOpen] = useState(false)
  const [duplicateRequested, setDuplicateRequested] = useState(false)
  const [packagingRows, setPackagingRows] = useState<PackagingFormRow[]>([{ unitDefinitionId: null, unitsInPreviousLevel: '1', priceText: '', isManualPrice: true }])
  const [unitSearch, setUnitSearch] = useState('')
  const [setupHydratedFor, setSetupHydratedFor] = useState<string>()
  const [pendingDefinition, setPendingDefinition] = useState<{ id: string; concurrencyToken: number }>()
  const [pendingPriceRows, setPendingPriceRows] = useState<PackagingFormRow[]>([])
  const [definitionApproved, setDefinitionApproved] = useState(false)
  const [approvalReason, setApprovalReason] = useState('')
  const [approvalDialogOpen, setApprovalDialogOpen] = useState(false)
  const [setupError, setSetupError] = useState('')
  const [setupNotice, setSetupNotice] = useState('')
  const duplicateQuery = useDuplicateCandidates(form.nameAr, form.nameEn, id, duplicateRequested)
  const mutationError = create.error ?? update.error
  const canSubmit = isEdit ? canEdit : canCreate
  const isSaving = create.isPending || update.isPending

  useEffect(() => {
    if (!product.data) return
    setForm({ nameAr: product.data.nameAr, isExpiryTracked: product.data.isExpiryTracked ?? true, nameEn: product.data.nameEn ?? '', scientificNameCandidate: product.data.scientificNameCandidate ?? '', notes: product.data.notes ?? '', lifecycle: product.data.lifecycle, identifiers: product.data.identifiers.map((item) => ({ id: item.id, kind: item.kind, rawValue: item.rawValue, sourceField: item.sourceField })) })
    setToken(product.data.concurrencyToken)
  }, [product.data?.id])

  useEffect(() => {
    if (!id || setupHydratedFor === id || prices.isLoading || packaging.isLoading) return
    if (!packaging.data && !(packaging.isError && packaging.error instanceof ApiError && packaging.error.status === 404)) return
    const ordered = [...(packaging.data?.levels ?? [])].sort((left, right) => left.levelOrder - right.levelOrder)
    const activePrices = (prices.data ?? []).filter((item) => item.status === 'Active' && !item.effectiveToUtc)
    setPackagingRows(ordered.length === 0 ? [{ unitDefinitionId: null, unitsInPreviousLevel: '1', priceText: '', isManualPrice: true }] : ordered.map((level, index) => {
      const previous = ordered[index - 1]
      const price = activePrices.find((item) => item.unitDefinitionId === level.unit.id)
      return { unitDefinitionId: level.unit.id, unitsInPreviousLevel: index === 0 ? '1' : dividePackagingFactors(level.unitsPerReferenceUnit, previous.unitsPerReferenceUnit) ?? '', priceText: price?.priceText ?? '', isManualPrice: index === 0 || price?.priceKind === 'Manual' }
    }))
    setSetupHydratedFor(id)
  }, [id, setupHydratedFor, prices.data, prices.isLoading, packaging.data, packaging.error, packaging.isError, packaging.isLoading])

  const setField = <K extends keyof ProductFormState>(field: K, value: ProductFormState[K]) => setForm((current) => ({ ...current, [field]: value }))
  const setIdentifier = (index: number, patch: Partial<ProductIdentifierInput>) => setForm((current) => ({ ...current, identifiers: current.identifiers.map((item, itemIndex) => itemIndex === index ? { ...item, ...patch } : item) }))
  const addIdentifier = () => setForm((current) => ({ ...current, identifiers: [...current.identifiers, { kind: 'ProductCode', rawValue: '', sourceField: '' }] }))
  const removeIdentifier = (index: number) => setForm((current) => ({ ...current, identifiers: current.identifiers.filter((_, itemIndex) => itemIndex !== index) }))

  const save = () => {
    const request: ProductRequest = { nameAr: form.nameAr, isExpiryTracked: form.isExpiryTracked, nameEn: form.nameEn || null, scientificNameCandidate: form.scientificNameCandidate || null, notes: form.notes || null, lifecycle: isEdit ? undefined : form.lifecycle, identifiers: canManageIdentifiers ? form.identifiers : undefined }
    if (isEdit && id) update.mutate({ id, request: { ...request, concurrencyToken: token } }, { onSuccess: (result) => navigate(`/products/${(result as ProductResponse).id}`) })
    else create.mutate(request, { onSuccess: (result) => navigate(`/products/${(result as ProductResponse).id}`) })
  }

  const checkDuplicates = async () => {
    setDuplicateRequested(true)
    const result = await duplicateQuery.refetch()
    setDuplicatesOpen((result.data?.length ?? 0) > 0)
  }

  const updatePackagingRow = (index: number, patch: Partial<PackagingFormRow>) => setPackagingRows((current) => current.map((row, rowIndex) => rowIndex === index ? { ...row, ...patch } : row))
  const savePackagingAndPrices = () => {
    if (!id || !canManageCommercialSetup) return
    const lastConfiguredIndex = packagingRows.reduce((last, row, index) => row.unitDefinitionId ? index : last, -1)
    const configured = packagingRows.slice(0, lastConfiguredIndex + 1)
    if (configured.length < 1 || configured.some((row, index) => !row.unitDefinitionId || (index > 0 && !row.unitsInPreviousLevel.trim()) || (index === 0 && !row.priceText.trim()) || (index > 0 && row.isManualPrice && !row.priceText.trim()))) {
      setSetupError('اختار الوحدة واكتب عددها وسعرها لكل سطر مستخدم.'); return
    }
    if (packagingRows.slice(lastConfiguredIndex + 1).some((row) => row.unitsInPreviousLevel.trim() || row.priceText.trim())) { setSetupError('كمّل السطر اللي بدأته قبل ما تسيب سطر فاضي.'); return }
    if (configured.some((row, index) => configured.findIndex((item) => item.unitDefinitionId === row.unitDefinitionId) !== index)) { setSetupError('كل وحدة لازم تظهر مرة واحدة في سطور الصنف.'); return }
    const cumulative = ['1']
    for (const row of configured.slice(1)) {
      const previous = cumulative[cumulative.length - 1]
      const next = multiplyPackagingFactors(previous, row.unitsInPreviousLevel)
      if (!next) { setSetupError('راجع أعداد العبوات؛ حاصل التحويل أكبر من الدقة المسموح بها.'); return }
      cumulative.push(next)
    }
    const pricedRows = configured.map((row, index) => ({ ...row, priceText: index === 0 || row.isManualPrice ? row.priceText.trim() : deriveUnitPriceText(configured[0].priceText.trim(), cumulative[index]) ?? '' }))
    if (pricedRows.some((row) => !isPositiveMoneyText(row.priceText))) { setSetupError('اكتب سعر جمهور موجب للعبوة الأساسية، وسعرًا صحيحًا لأي وحدة سعرها يدوي.'); return }
    setSetupError('')
    createPackagingDraft.mutate({ productId: id, request: { reason: 'تعديل وحدات وأسعار الصنف من شاشة التعديل', levels: configured.map((row, index) => ({ levelOrder: index + 1, unitDefinitionId: row.unitDefinitionId!, unitsPerReferenceUnit: cumulative[index], sellable: true, purchasable: true })) } }, {
      onSuccess: (created) => { setPendingDefinition({ id: created.id, concurrencyToken: created.concurrencyToken }); setPendingPriceRows(pricedRows); setDefinitionApproved(false); setApprovalDialogOpen(true) },
      onError: () => setSetupError('تعذر حفظ وحدات الصنف كمسودة. راجع البيانات وحاول مرة تانية.'),
    })
  }

  const approveAndSavePrices = async () => {
    if (!id || !pendingDefinition || !approvalReason.trim()) return
    setSetupError('')
    let approvedThisAttempt = definitionApproved
    try {
      if (!definitionApproved) {
        await approvePackaging.mutateAsync({ productId: id, definitionId: pendingDefinition.id, request: { concurrencyToken: pendingDefinition.concurrencyToken, reason: approvalReason.trim() } })
        approvedThisAttempt = true
        setDefinitionApproved(true)
      }
      const current = (prices.data ?? []).filter((item) => item.status === 'Active' && !item.effectiveToUtc)
      const remaining = [...pendingPriceRows]
      for (const row of remaining) {
        if (!current.some((item) => item.unitDefinitionId === row.unitDefinitionId && item.priceText === row.priceText.trim()))
          await createPrice.mutateAsync({ id, request: { unitDefinitionId: row.unitDefinitionId!, priceText: row.priceText.trim(), priceKind: row.isManualPrice ? 'Manual' : 'Derived', baseUnitDefinitionId: row.isManualPrice ? null : pendingPriceRows[0]?.unitDefinitionId ?? null } })
        setPendingPriceRows((rows) => rows.filter((item) => item.unitDefinitionId !== row.unitDefinitionId))
      }
      setSetupNotice('اتحفظت الوحدات والأسعار.')
      setApprovalDialogOpen(false)
      setApprovalReason('')
      setPendingDefinition(undefined)
      setDefinitionApproved(false)
      void packaging.refetch()
      void prices.refetch()
    } catch {
      setSetupError(approvedThisAttempt ? 'اتعمدت الوحدات، لكن حفظ بعض الأسعار ماكملش. اضغط «إعادة المحاولة» عشان يكمل الأسعار الباقية.' : 'تعذر اعتماد الوحدات. راجع الصلاحية والبيانات وحاول تاني.')
    }
  }

  if (isEdit && product.isLoading) return <div className="py-16 text-center text-sm text-slate-500">جاري تحميل بيانات الصنف...</div>
  if (isEdit && (product.isError || !product.data)) return <div className="rounded-xl border border-rose-200 bg-rose-50 p-6 text-sm text-rose-800">تعذر تحميل بيانات الصنف. ارجع للقائمة وحاول مرة تانية.</div>

  const packagingMissing = packaging.isError && packaging.error instanceof ApiError && packaging.error.status === 404
  const unitOptionsById = new Map((packagingUnits.data?.items ?? []).map((unit) => [unit.id, unit]))
  for (const level of packaging.data?.levels ?? []) unitOptionsById.set(level.unit.id, level.unit)
  const unitOptions = [...unitOptionsById.values()].map((unit) => ({ value: unit.id, label: unit.nameAr, description: unit.nameEn ?? unit.code ?? undefined }))

  return <div className="mx-auto max-w-6xl space-y-4">
    <PageHeader title={isEdit ? 'تعديل بيانات الصنف' : 'إضافة صنف جديد'} breadcrumbs={[{ label: 'الأصناف', href: '/products' }, { label: isEdit ? 'تعديل' : 'صنف جديد' }]} subtitle="عدّل الاسم والملاحظات والمعرّفات من هنا، وراجع وحدات الصنف وعبواته في نفس الشاشة." />
    {!canSubmit && <div className="rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-900"><ShieldAlert className="me-2 inline size-4" />البيانات للعرض فقط؛ لا تملك صلاحية تعديل الصنف.</div>}
    {mutationError && <div role="alert" className="rounded-xl border border-rose-200 bg-rose-50 p-4 text-sm text-rose-800">{mutationError instanceof ApiError && mutationError.status === 409 ? 'الصنف اتعدل من مستخدم آخر. أعد تحميل الصفحة وراجع التعديلات.' : mutationError instanceof ApiError && mutationError.status === 403 ? 'لا تملك الصلاحية المطلوبة لتنفيذ التعديل.' : 'تعذر حفظ بيانات الصنف. راجع الحقول وحاول مرة تانية.'}</div>}
    <form onSubmit={(event) => { event.preventDefault(); if (canSubmit) save() }} className="space-y-4">
      <FormSection title="بيانات الصنف الأساسية" description="الأسماء والاسم العلمي المرشح للبحث فقط." icon={<Languages className="size-4" />}>
        <div className="grid gap-x-4 gap-y-3 md:grid-cols-2">
          <FormField label="اسم الصنف بالعربية" required><Input value={form.nameAr} onChange={(event) => setField('nameAr', event.target.value)} disabled={!canSubmit} placeholder="مثال: باراسيتامول 500 مجم" /></FormField>
          <FormField label="الاسم بالإنجليزية"><Input value={form.nameEn} onChange={(event) => setField('nameEn', event.target.value)} disabled={!canSubmit} dir="ltr" placeholder="مثال: Paracetamol 500 mg" /></FormField>
          <FormField label="المادة الفعالة المرشحة" hint="بيانات بحثية مرشحة وليست قرار تكافؤ علاجي."><Input value={form.scientificNameCandidate} onChange={(event) => setField('scientificNameCandidate', event.target.value)} disabled={!canSubmit} placeholder="مثال: Paracetamol" dir="ltr" /></FormField>
          {!isEdit && <FormField label="حالة الصنف"><Combobox value={form.lifecycle} onChange={(value) => setField('lifecycle', value as ProductLifecycle)} options={lifecycleOptions} disabled={!canSubmit} /></FormField>}
        </div>
        <label className="flex cursor-pointer items-start gap-2.5 rounded-xl border border-slate-200 bg-slate-50/60 p-3">
          <input type="checkbox" checked={form.isExpiryTracked} disabled={!canSubmit} onChange={(event) => setField('isExpiryTracked', event.target.checked)} className="mt-0.5 size-4 accent-emerald-600" />
          <span className="text-sm"><span className="font-bold text-slate-900">الصنف ده بيتلاحق بتاريخ الصلاحية</span><span className="mt-0.5 block text-xs text-slate-500">لو متعلم عليها، فاتورة الشراء مش هتتحفظ من غير تاريخ صلاحية للصنف ده. شيل العلامة للأصناف اللي مالهاش صلاحية زي بعض المستلزمات.</span></span>
        </label>
        <FormField label="ملاحظات الصنف"><Textarea className="min-h-20" rows={2} value={form.notes} onChange={(event) => setField('notes', event.target.value)} disabled={!canSubmit} placeholder="ملاحظات تساعد في شغل الصيدلية" /></FormField>
        <Button type="button" variant="outline" size="sm" onClick={() => void checkDuplicates()} disabled={!form.nameAr.trim() || duplicateQuery.isFetching} className="gap-2"><SearchIcon />{duplicateQuery.isFetching ? 'جاري المراجعة...' : 'مراجعة الأصناف المتشابهة'}</Button>
      </FormSection>

      {isEdit && canViewPackaging && <FormSection title="وحدات الصنف وأسعارها" description="اختار العبوة الأساسية وسعر جمهورها، وبعدين الوحدات الأصغر وعدد كل واحدة داخل اللي قبلها. سعر الوحدة الأصغر بيتحسب لوحده، وتقدر تكتبه بإيدك لو عايز سعر ثابت مختلف." icon={<PackageOpen className="size-4" />}>
        {packaging.isLoading || packagingUnits.isLoading || prices.isLoading ? <p className="text-sm text-slate-500">جاري تحميل وحدات وأسعار الصنف...</p> : packaging.isError && !packagingMissing ? <div className="flex flex-wrap items-center justify-between gap-3"><p className="text-sm text-rose-700">تعذر تحميل بيانات الوحدات.</p><Button type="button" variant="outline" size="sm" onClick={() => { void packaging.refetch(); void packagingUnits.refetch(); void prices.refetch() }}>إعادة المحاولة</Button></div> : <>
          <div className="mb-3 max-w-lg"><SearchField value={unitSearch} onChange={setUnitSearch} placeholder="ابحث عن وحدة زي أقراص أو شريط أو علبة..." /><p className="mt-1 text-xs text-slate-500">البحث بيجيب الوحدات من كل الصفحات، مش أول ١٠٠ وحدة بس.</p></div>
          <div className="mb-3 grid grid-cols-[minmax(130px,1.1fr)_minmax(120px,0.8fr)_minmax(130px,0.8fr)] gap-2 px-2 text-xs font-semibold text-slate-500"><span>الوحدة</span><span>عددها داخل الوحدة الأكبر</span><span>سعر الجمهور / الوحدة</span></div>
          <div className="space-y-2">
            {packagingRows.map((row, index) => {
              const cumulativeFactor = packagingRows.slice(1, index + 1).reduce<string | null>((acc, item) => acc && item.unitsInPreviousLevel.trim() ? multiplyPackagingFactors(acc, item.unitsInPreviousLevel.trim()) : null, '1')
              const derived = index > 0 && cumulativeFactor ? deriveUnitPriceText(packagingRows[0].priceText.trim(), cumulativeFactor) : null
              const differs = index > 0 && row.isManualPrice && cumulativeFactor ? manualPriceDiffersFromDerived(row.priceText, packagingRows[0].priceText.trim(), cumulativeFactor) : false
              return <div key={index} className="rounded-lg border border-slate-200 bg-slate-50/60 p-2">
              <div className="grid items-end gap-2 sm:grid-cols-[minmax(130px,1.1fr)_minmax(120px,0.8fr)_minmax(130px,0.8fr)_auto]">
              <FormField label={index === 0 ? 'العبوة الأساسية' : `الوحدة ${index + 1}`}><Combobox options={unitOptions} value={row.unitDefinitionId} onChange={(value) => updatePackagingRow(index, { unitDefinitionId: value, priceText: value === row.unitDefinitionId ? row.priceText : '' })} placeholder="اختار الوحدة" disabled={!canManageCommercialSetup} /></FormField>
              <FormField label={index === 0 ? 'العدد' : `داخل ${unitOptions.find((unit) => unit.value === packagingRows[index - 1].unitDefinitionId)?.label ?? 'الوحدة الأكبر'}`}><Input inputMode="decimal" dir="ltr" value={row.unitsInPreviousLevel} disabled={!canManageCommercialSetup || index === 0} onChange={(event) => updatePackagingRow(index, { unitsInPreviousLevel: event.target.value })} /></FormField>
              <FormField label={index === 0 ? 'سعر الجمهور' : 'سعر الوحدة'}><Input type="text" inputMode="decimal" dir="ltr" value={index > 0 && !row.isManualPrice ? derived ?? '' : row.priceText} disabled={!canManageCommercialSetup || !row.unitDefinitionId} onChange={(event) => updatePackagingRow(index, { priceText: event.target.value, isManualPrice: true })} placeholder={index === 0 ? 'مثال: 100' : derived ?? 'بيتحسب لوحده'} /></FormField>
              {index > 0 && canManageCommercialSetup ? <Button type="button" variant="outline" size="sm" aria-label={`حذف الوحدة ${index + 1}`} className="gap-1 text-rose-700 hover:bg-rose-50" onClick={() => setPackagingRows((current) => current.filter((_, rowIndex) => rowIndex !== index))}><Trash2 className="size-4" />حذف</Button> : <span />}
              </div>
              {index > 0 && <div className="mt-1.5 flex flex-wrap items-center gap-2 text-xs">{row.isManualPrice ? <><span className="font-semibold text-slate-600">سعر يدوي ثابت — مش هيتغير لو سعر العبوة اتغير.</span>{differs && <span className="rounded-md border border-amber-300 bg-amber-50 px-2 py-1 font-bold text-amber-900">مختلف عن المحسوب تلقائيًا ({derived} ج.م)</span>}{canManageCommercialSetup && <button type="button" className="font-bold text-emerald-700 underline" onClick={() => updatePackagingRow(index, { isManualPrice: false, priceText: '' })}>ارجع للسعر التلقائي</button>}</> : <span className="text-slate-500">{derived ? `بيتحسب تلقائيًا من سعر جمهور العبوة: ${derived} ج.م — اكتب فوقه لو عايز سعر ثابت مختلف.` : 'اكتب سعر جمهور العبوة وعدد الوحدة عشان سعرها يتحسب لوحده.'}</span>}</div>}
            </div>})}
            {canManageCommercialSetup && <Button type="button" variant="outline" size="sm" className="gap-1.5" onClick={() => setPackagingRows((current) => [...current, { unitDefinitionId: null, unitsInPreviousLevel: '', priceText: '', isManualPrice: false }])}><Plus className="size-4" />ضيف وحدة أصغر</Button>}
          </div>
          {!canManageCommercialSetup && <p className="mt-3 text-xs text-slate-500">تعديل الوحدات والأسعار محتاج صلاحيات إدارة واعتماد العبوات والأسعار.</p>}
          {setupError && <p role="alert" className="mt-3 rounded-lg border border-rose-200 bg-rose-50 p-3 text-sm text-rose-800">{setupError}</p>}
          {setupNotice && <p role="status" className="mt-3 rounded-lg border border-emerald-200 bg-emerald-50 p-3 text-sm text-emerald-800">{setupNotice}</p>}
          {canManageCommercialSetup && <div className="mt-3 flex flex-wrap items-center justify-between gap-3 border-t border-slate-100 pt-3"><p className="text-xs text-slate-500">المعاملات والأسعار تتسجل مع كل وحدة، والرصيد ما بيتغيرش.</p><Button type="button" size="sm" disabled={createPackagingDraft.isPending || approvePackaging.isPending || createPrice.isPending || packagingRows[0].unitDefinitionId === null} onClick={savePackagingAndPrices}>{createPackagingDraft.isPending ? 'جاري الحفظ...' : 'حفظ الوحدات والأسعار'}</Button></div>}
        </>}
      </FormSection>}

      <FormSection title="المعرّفات والباركود" description="القيم الخام محفوظة كما أدخلتها، والأصفار في بداية الباركود لا تُحذف." icon={<Barcode className="size-4" />}>
        {!canManageIdentifiers && <div className="rounded-lg border border-slate-200 bg-slate-50 p-3 text-xs text-slate-600">لا تملك صلاحية إدارة المعرّفات؛ بيانات الباركود الحالية للعرض فقط.</div>}
        <div className="space-y-3">
          {form.identifiers.map((identifier, index) => <div key={`${index}-${identifier.kind}`} className="grid gap-2 rounded-lg border border-slate-200 bg-slate-50/60 p-2 sm:grid-cols-[minmax(150px,0.7fr)_minmax(0,1.5fr)_auto] sm:items-end">
            <FormField label="النوع"><Combobox value={identifier.kind} onChange={(value) => setIdentifier(index, { kind: value as ProductIdentifierKind })} options={kindOptions} disabled={!canManageIdentifiers} /></FormField>
            <FormField label="الباركود أو الكود" required><Input value={identifier.rawValue} onChange={(event) => setIdentifier(index, { rawValue: event.target.value })} disabled={!canManageIdentifiers} dir="ltr" placeholder="000123" /></FormField>
            {canManageIdentifiers && <Button type="button" variant="outline" size="sm" onClick={() => removeIdentifier(index)} aria-label="حذف المعرّف" className="gap-1 text-rose-700 hover:bg-rose-50"><Trash2 className="size-4" />حذف</Button>}
            {identifier.sourceField && <details className="text-xs text-slate-500 sm:col-span-3"><summary className="w-fit cursor-pointer">تفاصيل الحقل المرتبط</summary><div className="mt-1">محفوظ مع المعرّف: <BidiText>{identifier.sourceField}</BidiText></div></details>}
          </div>)}
        </div>
        {canManageIdentifiers && <Button type="button" variant="outline" onClick={addIdentifier} className="gap-2"><Plus className="size-4" />إضافة معرّف</Button>}
      </FormSection>

      <div className="rounded-lg border border-slate-200 bg-slate-50 px-4 py-3 text-sm text-slate-600">تعديل الاسم والملاحظات لا يغيّر الرصيد. الوحدات والأسعار تتحفظ من القسم الموجود فوق.</div>
      <FormActions onSubmit={save} onCancel={() => navigate(isEdit && id ? `/products/${id}` : '/products')} submitLabel={isEdit ? 'حفظ التعديلات' : 'حفظ الصنف'} isSubmitting={isSaving} canSubmit={canSubmit} sticky />
    </form>

    <Dialog open={approvalDialogOpen} onOpenChange={setApprovalDialogOpen} size="md"><DialogHeader onClose={() => setApprovalDialogOpen(false)}><DialogTitle>تأكيد وحدات الصنف وأسعاره</DialogTitle><DialogDescription>{definitionApproved ? 'الوحدات اتعمدت؛ أكد عشان يكمل حفظ الأسعار.' : 'اكتب سبب التعديل، وبعد التأكيد هيتحفظ تعريف الوحدات وأسعار البيع.'}</DialogDescription></DialogHeader><DialogContent><FormField label="سبب التعديل" required><Input value={approvalReason} onChange={(event) => setApprovalReason(event.target.value)} placeholder="مثال: تصحيح عدد الشرائط والأقراص" /></FormField>{setupError && <p role="alert" className="mt-3 text-sm text-rose-700">{setupError}</p>}</DialogContent><DialogFooter><DialogCancelButton onClick={() => setApprovalDialogOpen(false)}>إلغاء</DialogCancelButton><Button disabled={!approvalReason.trim() || approvePackaging.isPending || createPrice.isPending} onClick={() => void approveAndSavePrices()}>{approvePackaging.isPending || createPrice.isPending ? 'جاري الحفظ...' : definitionApproved ? 'إعادة محاولة حفظ الأسعار' : 'تأكيد وحفظ الوحدات والأسعار'}</Button></DialogFooter></Dialog>

    <Dialog open={duplicatesOpen} onOpenChange={setDuplicatesOpen} size="lg">
      <DialogHeader onClose={() => setDuplicatesOpen(false)}><DialogTitle>راجع تشابه الأصناف</DialogTitle><DialogDescription>النتائج متشابهة بالاسم فقط، ولن يتم دمجها أو اعتبارها تكرارًا مؤكدًا تلقائيًا.</DialogDescription></DialogHeader>
      <DialogContent><div className="space-y-2">{(duplicateQuery.data ?? []).map((candidate) => <button key={candidate.id} type="button" onClick={() => { setDuplicatesOpen(false); navigate(`/products/${candidate.id}`) }} className="flex w-full items-center justify-between rounded-lg border border-slate-200 p-3 text-start hover:bg-emerald-50/50"><span><span className="block font-bold">{candidate.nameAr}</span><span className="text-xs text-slate-500">{candidate.nameEn ? <BidiText>{candidate.nameEn}</BidiText> : 'بدون اسم إنجليزي'} · {candidate.lifecycle === 'Retired' ? 'متوقف' : 'نشط'}</span></span><Badge variant="warning">تشابه اسم</Badge></button>)}</div></DialogContent>
      <DialogFooter><DialogCancelButton onClick={() => setDuplicatesOpen(false)}>إغلاق</DialogCancelButton></DialogFooter>
    </Dialog>
  </div>
}

function SearchIcon() { return <span aria-hidden="true">⌕</span> }
