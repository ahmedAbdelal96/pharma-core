import { useState } from 'react'
import { ArrowRight, Check, History, PackageOpen, Pencil, RotateCcw, ShieldAlert, Tag, Trash2 } from 'lucide-react'
import { useNavigate, useParams } from 'react-router-dom'
import { ApiError } from '@/common/api/api-error'
import { Badge, BidiText, Button, Card, CardContent, CardHeader, CardTitle, Dialog, DialogCancelButton, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, ErrorState, FormField, PageHeader, Textarea } from '@/common/components'
import { useCurrentUser } from '@/modules/identity'
import { useActivateProduct, useProduct, useProductHistory, useRestoreProduct, useRetireProduct } from '../hooks/use-products'
import type { ProductLifecycle } from '../types/products.types'

const lifecycleLabels: Record<ProductLifecycle, string> = { Draft: 'مسودة', Active: 'نشط', Retired: 'متوقف' }
const lifecycleVariants: Record<ProductLifecycle, 'secondary' | 'success' | 'warning'> = { Draft: 'secondary', Active: 'success', Retired: 'warning' }

export function ProductDetailPage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const user = useCurrentUser()
  const productQuery = useProduct(id)
  const canEdit = user.data?.permissions.includes('products.edit') ?? false
  const canDelete = user.data?.permissions.includes('products.delete') ?? false
  const canViewAudit = user.data?.permissions.includes('identity.audit.view') ?? false
  const canViewPackaging = user.data?.permissions.includes('products.packaging.view') ?? false
  const canViewLegacyEvidence = user.data?.permissions.includes('legacy.staging.view') || user.data?.permissions.includes('products.import') || false
  const [activeTab, setActiveTab] = useState<'details' | 'identifiers' | 'audit'>('details')
  const [lifecycleDialogOpen, setLifecycleDialogOpen] = useState(false)
  const [reason, setReason] = useState('')
  const retire = useRetireProduct()
  const restore = useRestoreProduct()
  const activate = useActivateProduct()
  const historyQuery = useProductHistory(id, canViewAudit && activeTab === 'audit')

  if (productQuery.isLoading) return <div className="py-16 text-center text-sm text-slate-500">جاري تحميل بيانات الصنف...</div>
  if (productQuery.isError || !productQuery.data) return <ErrorState onRetry={() => void productQuery.refetch()} message="تعذر تحميل بيانات الصنف. تأكد من الصلاحية وحاول مرة تانية." />

  const product = productQuery.data
  const isRetired = product.lifecycle === 'Retired'
  const isDraft = product.lifecycle === 'Draft'
  const LifecycleIcon = isRetired ? RotateCcw : Trash2
  const lifecycleMutation = isRetired ? restore : retire
  const lifecycleError = activate.error ?? retire.error ?? restore.error
  const lifecyclePending = activate.isPending || retire.isPending || restore.isPending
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
    {canViewPackaging && <div className="flex justify-end"><Button variant="outline" className="gap-2" onClick={() => navigate(`/products/${product.id}/packaging`)}><PackageOpen className="size-4" />تعريف العبوة والوحدات</Button></div>}
    {!canEdit && <div className="flex items-center gap-2 rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-900"><ShieldAlert className="size-4" />أنت في وضع العرض فقط. لا تملك صلاحية تعديل الصنف.</div>}
    {(activate.isError || retire.isError || restore.isError) && <div role="alert" className="rounded-xl border border-rose-200 bg-rose-50 p-4 text-sm text-rose-800">{lifecycleError instanceof ApiError && lifecycleError.status === 409 ? 'الصنف اتعدل من مستخدم آخر. أعد تحميل الصفحة قبل تغيير حالته.' : 'تعذر تغيير حالة الصنف.'}</div>}
    <div className="flex gap-2 overflow-x-auto border-b border-slate-200" role="tablist" aria-label="أقسام بيانات الصنف">
      {([{ id: 'details', label: 'البيانات الأساسية', icon: null }, { id: 'identifiers', label: 'المعرّفات والباركود', icon: null }, { id: 'audit', label: 'سجل التدقيق', icon: <History className="size-4" /> }] as const).map((tab) => <button key={tab.id} type="button" role="tab" aria-selected={activeTab === tab.id} onClick={() => setActiveTab(tab.id)} className={`flex items-center gap-2 border-b-2 px-4 py-3 text-sm font-semibold ${activeTab === tab.id ? 'border-emerald-600 text-emerald-800' : 'border-transparent text-slate-500 hover:text-slate-900'}`}>{tab.icon}{tab.label}</button>)}
    </div>

    {activeTab === 'details' && <div className="grid gap-5 lg:grid-cols-2">
      <Card><CardHeader><CardTitle>هوية الصنف</CardTitle></CardHeader><CardContent className="grid gap-4 sm:grid-cols-2"><Info label="الاسم بالعربية" value={product.nameAr} /><Info label="الاسم بالإنجليزية" value={product.nameEn} bidi /><Info label="المادة الفعالة المرشحة" value={product.scientificNameCandidate} bidi /><Info label="الحالة" value={lifecycleLabels[product.lifecycle]} /><Info label="آخر تحديث" value={new Date(product.updatedAtUtc).toLocaleString('ar-EG')} bidi /></CardContent></Card>
      <Card><CardHeader><CardTitle>هوية المصدر</CardTitle></CardHeader><CardContent className="grid gap-4 sm:grid-cols-2"><Info label="النظام المصدر" value={product.legacySourceSystem} bidi /><Info label="جدول المصدر" value={product.legacySourceTable} bidi /><Info label="رقم المصدر" value={product.legacySourceId} bidi /><Info label="دليل العبوة" value={product.unitEvidence.message} /><Info label="حالة دليل العبوة" value={product.unitEvidence.status === 'Approved' ? 'معتمد' : 'غير محسوم'} /></CardContent></Card>
      {product.legacySourceSystem && canViewLegacyEvidence && <Card className="lg:col-span-2"><CardHeader><CardTitle>بيانات النسخة القديمة للمراجعة</CardTitle></CardHeader><CardContent className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3"><Info label="الشركة المسجلة" value={product.legacyEvidenceCandidates.companyNameAr} /><Info label="اسم الشركة بالإنجليزية" value={product.legacyEvidenceCandidates.companyNameEn} bidi /><Info label="المجموعة" value={product.legacyEvidenceCandidates.groupNameAr} /><Info label="الوصف" value={product.legacyEvidenceCandidates.descriptionNameAr} /><Info label="الوحدة الأولى المسجلة" value={product.legacyEvidenceCandidates.unit1Name} /><Info label="الوحدة الثانية المسجلة" value={product.legacyEvidenceCandidates.unit2Name} /><Info label="الوحدة الثالثة المسجلة" value={product.legacyEvidenceCandidates.unit3Name} /><Info label="سعر البيع في النسخة" value={product.legacyEvidenceCandidates.sellPrice} bidi /><Info label="سعر الشراء في النسخة" value={product.legacyEvidenceCandidates.buyPrice} bidi /><Info label="السعر الضريبي في النسخة" value={product.legacyEvidenceCandidates.taxPrice} bidi /><p className="text-xs leading-6 text-amber-800 sm:col-span-2 lg:col-span-3">الأسعار والوحدات دي محفوظة للمراجعة فقط. مفيش سعر بيع أو تحويل عبوة اتفعّل من بيانات النسخة القديمة.</p></CardContent></Card>}
      <Card className="lg:col-span-2"><CardHeader><CardTitle>ملاحظات الصنف</CardTitle></CardHeader><CardContent><p className="whitespace-pre-wrap text-sm leading-7 text-slate-700">{product.notes || 'لا توجد ملاحظات مسجلة.'}</p></CardContent></Card>
    </div>}

    {activeTab === 'identifiers' && <Card><CardHeader><CardTitle className="flex items-center gap-2"><Tag className="size-4" />المعرّفات المسجلة</CardTitle></CardHeader><CardContent>{product.identifiers.length === 0 ? <p className="py-8 text-center text-sm text-slate-500">لا توجد معرّفات مسجلة لهذا الصنف.</p> : <div className="space-y-2">{product.identifiers.map((identifier) => <div key={identifier.id} className="grid gap-2 rounded-xl border border-slate-200 p-3 sm:grid-cols-[180px_minmax(0,1fr)_160px] sm:items-center"><div><p className="text-xs text-slate-500">نوع المعرّف</p><p className="font-semibold">{identifier.kind}</p></div><div><p className="text-xs text-slate-500">القيمة الخام</p><BidiText className="font-semibold">{identifier.rawValue}</BidiText></div><Badge variant={identifier.conflictStatus === 'AMBIGUOUS' ? 'warning' : 'success'}>{identifier.conflictStatus === 'AMBIGUOUS' ? 'يحتاج اختيار' : 'واضح'}</Badge></div>)}</div>}</CardContent></Card>}

    {activeTab === 'audit' && <Card><CardHeader><CardTitle>سجل تدقيق الصنف</CardTitle></CardHeader><CardContent>{!canViewAudit ? <p className="py-8 text-center text-sm text-slate-500">سجل التدقيق متاح للمستخدمين المصرح لهم فقط.</p> : historyQuery.isLoading ? <p className="py-8 text-center text-sm text-slate-500">جاري تحميل سجل التدقيق...</p> : historyQuery.data?.items.length ? <div className="divide-y divide-slate-100">{historyQuery.data.items.map((event) => <div key={event.id} className="flex items-start justify-between gap-4 py-3"><div><p className="font-semibold">{event.eventType}</p><p className="text-xs text-slate-500">{event.reason || 'بدون سبب مسجل'}</p></div><BidiText className="text-xs text-slate-400">{new Date(event.occurredAtUtc).toLocaleString('ar-EG')}</BidiText></div>)}</div> : <p className="py-8 text-center text-sm text-slate-500">لا توجد أحداث تدقيق للصنف حتى الآن.</p>}</CardContent></Card>}

    {isDraft && canEdit && <div className="flex justify-end"><Button variant="outline" className="gap-2 text-emerald-800" onClick={() => setLifecycleDialogOpen(true)}><Check className="size-4" />اعتماد الصنف للبيع</Button></div>}
    {!isDraft && canDelete && <div className="flex justify-end"><Button variant="outline" className="gap-2 text-amber-800" onClick={() => setLifecycleDialogOpen(true)}><LifecycleIcon className="size-4" />{isRetired ? 'إعادة تفعيل الصنف' : 'إيقاف الصنف'}</Button></div>}
    <Dialog open={lifecycleDialogOpen} onOpenChange={setLifecycleDialogOpen} size="md"><DialogHeader onClose={() => setLifecycleDialogOpen(false)}><DialogTitle>{isDraft ? 'اعتماد الصنف للبيع' : isRetired ? 'إعادة تفعيل الصنف' : 'إيقاف الصنف'}</DialogTitle><DialogDescription>{isDraft ? 'يتطلب الاعتماد مراجعة واعتماد دليل العبوة والأسعار الفعالة لكل وحدة قابلة للبيع.' : 'اكتب سببًا واضحًا ليظهر في سجل التدقيق.'}</DialogDescription></DialogHeader><DialogContent><FormField label="سبب تغيير الحالة" required><Textarea value={reason} onChange={(event) => setReason(event.target.value)} placeholder="مثال: تمت مراجعة بيانات الصنف واعتماد حالته التشغيلية." /></FormField>{lifecycleError && <p className="text-sm text-rose-700">تعذر تنفيذ العملية. راجع إعدادات الصنف وأعد تحميل الصفحة عند ظهور تعارض.</p>}</DialogContent><DialogFooter><DialogCancelButton onClick={() => setLifecycleDialogOpen(false)}>إلغاء</DialogCancelButton><Button onClick={submitLifecycleChange} disabled={!reason.trim() || lifecyclePending}>{lifecyclePending ? 'جاري الحفظ...' : 'تأكيد'}</Button></DialogFooter></Dialog>
  </div>
}

function Info({ label, value, bidi = false }: { label: string; value?: string | null; bidi?: boolean }) {
  return <div><p className="text-xs font-semibold text-slate-500">{label}</p><p className="mt-1 text-sm font-bold text-slate-900">{value ? (bidi ? <BidiText>{value}</BidiText> : value) : 'غير مسجل'}</p></div>
}
