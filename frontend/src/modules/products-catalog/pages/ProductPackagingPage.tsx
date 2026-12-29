import { formatFullDateTime } from '@/common/utils/date-formatter'
import { useEffect, useMemo, useState } from 'react'
import { ArrowRight, Check, History, PackageOpen, Plus, Save, ShieldAlert } from 'lucide-react'
import { useNavigate, useParams } from 'react-router-dom'
import { ApiError } from '@/common/api/api-error'
import { Badge, BidiText, Button, Card, CardContent, CardHeader, CardTitle, Combobox, DataTable, Dialog, DialogCancelButton, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, ErrorState, FormField, FormSection, Input, PageHeader, Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { useProduct } from '../hooks/use-products'
import { useApprovePackaging, useCreatePackagingDraft, useCreateUnit, usePackagingDefinition, usePackagingHistory, usePackagingUnits, usePreviewPackaging } from '../hooks/use-packaging'
import { cumulativePackagingFactors, dividePackagingFactors } from '../utils/packaging-decimal'
import type { PackagingLevelInput } from '../services/packaging.api'
import type { PackagingHistoryItem } from '../types/packaging.types'

type LevelDraft = { levelOrder: number; unitDefinitionId: string | null; unitsInPreviousLevel: string; sellable: boolean; purchasable: boolean }

const statusLabels = { Draft: 'مسودة', Approved: 'معتمدة', Superseded: 'نسخة سابقة', Rejected: 'مرفوضة' } as const

const newLevel = (order: number): LevelDraft => ({ levelOrder: order, unitDefinitionId: null, unitsInPreviousLevel: '1', sellable: true, purchasable: order === 1 })

export function ProductPackagingPage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const user = useCurrentUser()
  const product = useProduct(id)
  const units = usePackagingUnits()
  const [selectedDefinitionId, setSelectedDefinitionId] = useState<string>()
  const definition = usePackagingDefinition(id, selectedDefinitionId)
  const createDraft = useCreatePackagingDraft()
  const approve = useApprovePackaging()
  const createUnit = useCreateUnit()
  const preview = usePreviewPackaging()
  const canEdit = user.data?.permissions.includes('products.packaging.edit') ?? false
  const canApprove = user.data?.permissions.includes('products.packaging.approve') ?? false
  const [levels, setLevels] = useState<LevelDraft[]>([newLevel(1)])
  const [reason, setReason] = useState('')
  const [approvalReason, setApprovalReason] = useState('')
  const [unitDialogOpen, setUnitDialogOpen] = useState(false)
  const [approvalDialogOpen, setApprovalDialogOpen] = useState(false)
  const [unitNameAr, setUnitNameAr] = useState('')
  const [unitNameEn, setUnitNameEn] = useState('')
  const [unitCode, setUnitCode] = useState('')
  const [fromLevel, setFromLevel] = useState(1)
  const [toLevel, setToLevel] = useState(2)
  const [quantity, setQuantity] = useState('1')
  const [page, setPage] = useState(1)
  const history = usePackagingHistory(id, page, 25)

  useEffect(() => {
    const loaded = definition.data
    if (!loaded) return
    const ordered = [...loaded.levels].sort((left, right) => left.levelOrder - right.levelOrder)
    setLevels(ordered.map((level, index) => ({ levelOrder: level.levelOrder, unitDefinitionId: level.unit.id, unitsInPreviousLevel: index === 0 ? '1' : dividePackagingFactors(level.unitsPerReferenceUnit, ordered[index - 1].unitsPerReferenceUnit) ?? '', sellable: level.sellable, purchasable: level.purchasable })))
  }, [definition.data])

  const unitOptions = useMemo(() => (units.data?.items ?? []).map((unit) => ({ value: unit.id, label: unit.nameAr, description: unit.nameEn ?? unit.code ?? undefined })), [units.data])
  const historyColumns: ColumnDef<PackagingHistoryItem>[] = [
    { id: 'version', header: 'الإصدار', cell: ({ row }) => <BidiText>v{row.versionNumber}</BidiText> },
    { id: 'status', header: 'الحالة', cell: ({ row }) => <Badge variant={row.status === 'Approved' ? 'success' : row.status === 'Draft' ? 'warning' : 'secondary'}>{statusLabels[row.status]}</Badge> },
    { id: 'validation', header: 'المراجعة', cell: ({ row }) => row.validationStatus === 'Valid' ? <Badge variant="success">صالحة</Badge> : <Badge variant="warning">تحتاج مراجعة</Badge> },
    { id: 'created', header: 'تاريخ الإنشاء', cell: ({ row }) => <BidiText>{formatFullDateTime(row.createdAtUtc)}</BidiText> },
  ]

  if (product.isLoading) return <div className="py-16 text-center text-sm text-slate-500">جاري تحميل بيانات الصنف...</div>
  if (product.isError || !product.data || !id) return <ErrorState message="تعذر تحميل بيانات الصنف." onRetry={() => void product.refetch()} />

  const activeDefinition = definition.data
  const definitionMissing = definition.isError && definition.error instanceof ApiError && definition.error.status === 404
  const updateLevel = (index: number, patch: Partial<LevelDraft>) => setLevels((current) => current.map((level, levelIndex) => levelIndex === index ? { ...level, ...patch } : level))
  const removeLevel = (removedIndex: number) => setLevels((current) => {
    const cumulative = cumulativePackagingFactors(current.map((level) => level.unitsInPreviousLevel))
    const remaining = current.map((level, index) => ({ level, index })).filter((item) => item.index !== removedIndex)
    return remaining.map(({ level, index }, nextIndex) => ({
      ...level,
      levelOrder: nextIndex + 1,
      unitsInPreviousLevel: nextIndex === 0 ? '1' : cumulative ? dividePackagingFactors(cumulative[index], cumulative[remaining[nextIndex - 1].index]) ?? '' : '',
    }))
  })
  const saveDraft = () => {
    const cumulativeFactors = cumulativePackagingFactors(levels.map((level) => level.unitsInPreviousLevel))
    if (!id || !cumulativeFactors || levels.some((level) => !level.unitDefinitionId)) return
    const requestLevels: PackagingLevelInput[] = levels.map((level, index) => ({ levelOrder: level.levelOrder, unitDefinitionId: level.unitDefinitionId!, unitsPerReferenceUnit: cumulativeFactors[index], sellable: level.sellable, purchasable: level.purchasable }))
    createDraft.mutate({ productId: id, request: { reason: reason.trim() || undefined, levels: requestLevels } }, { onSuccess: (created) => setSelectedDefinitionId(created.id) })
  }
  const submitUnit = () => {
    if (!unitNameAr.trim()) return
    createUnit.mutate({ nameAr: unitNameAr.trim(), nameEn: unitNameEn.trim() || null, code: unitCode.trim() || null }, { onSuccess: () => { setUnitDialogOpen(false); setUnitNameAr(''); setUnitNameEn(''); setUnitCode('') } })
  }
  const submitApproval = () => {
    if (!id || !activeDefinition || !approvalReason.trim()) return
    approve.mutate({ productId: id, definitionId: activeDefinition.id, request: { concurrencyToken: activeDefinition.concurrencyToken, reason: approvalReason.trim() } }, { onSuccess: () => { setApprovalDialogOpen(false); setApprovalReason('') } })
  }
  const runPreview = () => { if (id && quantity.trim()) preview.mutate({ productId: id, request: { definitionId: activeDefinition?.id, fromLevel, toLevel, quantity } }) }

  return <div className="mx-auto max-w-7xl space-y-5">
    <Button variant="ghost" size="sm" className="gap-2" onClick={() => navigate(`/products/${id}`)}><ArrowRight className="size-4" />العودة لبيانات الصنف</Button>
    <PageHeader title={`وحدات وعبوات ${product.data.nameAr}`} subtitle="ابدأ بالعبوة الأساسية، وبعدها أضف الوحدات الأصغر. المعامل هو عدد الوحدة داخل العبوة الأساسية." />
    {!canEdit && <div className="flex items-center gap-2 rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-900"><ShieldAlert className="size-4" />أنت في وضع العرض فقط. لا تملك صلاحية تعديل تعريف العبوة.</div>}
    <div className="grid gap-5 xl:grid-cols-[minmax(0,1fr)_360px]">
      <FormSection title="وحدات الصنف" description="المستوى الأول هو العبوة الأساسية ومعامله 1. أضف الشريط أو القرص أو أي وحدة أصغر ومعاملها داخل العبوة." icon={<PackageOpen className="size-4" />}>
        {definitionMissing && <div className="rounded-xl border border-slate-200 bg-slate-50 p-4 text-sm text-slate-700">لم يتم تعريف عبوة لهذا الصنف حتى الآن. ابدأ بمستوى واحد أو أضف وحدات جديدة.</div>}
        {definition.isError && !definitionMissing && <ErrorState message="تعذر تحميل تعريف العبوة الحالي." onRetry={() => void definition.refetch()} />}
        <div className="space-y-3">
          {levels.map((level, index) => <div key={level.levelOrder} className="grid gap-3 rounded-xl border border-slate-200 p-4 lg:grid-cols-[130px_minmax(0,1fr)_190px_150px] lg:items-end">
            <div><p className="text-xs font-semibold text-slate-500">الترتيب</p><p className="mt-1 font-bold">{level.levelOrder === 1 ? 'العبوة الأساسية' : `وحدة أصغر ${level.levelOrder - 1}`}</p></div>
            <FormField label="الوحدة" required><Combobox options={unitOptions} value={level.unitDefinitionId} onChange={(value) => updateLevel(index, { unitDefinitionId: value })} placeholder="اختر الوحدة..." searchPlaceholder="ابحث عن الوحدة..." isLoading={units.isLoading} disabled={!canEdit} /></FormField>
            <FormField label={index === 0 ? 'معامل العبوة الأساسية' : `عددها داخل ${units.data?.items.find((unit) => unit.id === levels[index - 1]?.unitDefinitionId)?.nameAr ?? 'الوحدة الأكبر'}`} required hint={index === 0 ? 'العبوة الأساسية تساوي 1' : `مثال: 10 أقراص داخل شريط`}><Input type="number" min="0.000000000001" step="any" value={level.unitsInPreviousLevel} disabled={!canEdit || index === 0} onChange={(event) => updateLevel(index, { unitsInPreviousLevel: event.target.value })} /></FormField>
            <div className="flex flex-wrap gap-3 pb-2 text-xs font-semibold"><label className="flex items-center gap-2"><Input className="size-4 h-4 w-4" type="checkbox" checked={level.sellable} disabled={!canEdit} onChange={(event) => updateLevel(index, { sellable: event.target.checked })} />تباع</label><label className="flex items-center gap-2"><Input className="size-4 h-4 w-4" type="checkbox" checked={level.purchasable} disabled={!canEdit} onChange={(event) => updateLevel(index, { purchasable: event.target.checked })} />تشترى</label></div>
            {canEdit && levels.length > 1 && <Button type="button" variant="ghost" size="sm" className="justify-self-start text-rose-700" onClick={() => removeLevel(index)}>حذف المستوى</Button>}
          </div>)}
        </div>
        {levels.length > 1 && levels.some((level, index) => index > 0 && level.unitsInPreviousLevel === '') && <p className="text-xs text-amber-700">فيه تحويل محفوظ مش ممكن كتابته كعدد عشري منتهي. راجع عدد الوحدات بين العبوات قبل حفظ نسخة جديدة.</p>}
        {canEdit && <div className="flex flex-wrap gap-2"><Button type="button" variant="outline" size="sm" className="gap-2" disabled={levels.length >= 3} onClick={() => setLevels((current) => [...current, newLevel(current.length + 1)])}><Plus className="size-4" />إضافة مستوى</Button><Button type="button" variant="outline" size="sm" onClick={() => setUnitDialogOpen(true)}>إضافة وحدة جديدة</Button></div>}
        {activeDefinition?.validation.warnings.length ? <div className="rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm text-amber-900">{activeDefinition.validation.warnings.map((warning) => <p key={warning}>{warning}</p>)}</div> : null}
        {canEdit && <div className="grid gap-3 md:grid-cols-[minmax(0,1fr)_auto] md:items-end"><FormField label="ملاحظة الإصدار"><Input value={reason} onChange={(event) => setReason(event.target.value)} placeholder="مثال: مراجعة وحدات الصنف" /></FormField><Button className="gap-2" disabled={createDraft.isPending || levels.some((level) => !level.unitDefinitionId) || !cumulativePackagingFactors(levels.map((level) => level.unitsInPreviousLevel))} onClick={saveDraft}><Save className="size-4" />{createDraft.isPending ? 'جاري الحفظ...' : 'حفظ كمسودة'}</Button></div>}
      </FormSection>

      <div className="space-y-5">
        {approve.isError && <div role="alert" className="rounded-xl border border-amber-200 bg-amber-50 p-4 text-sm leading-7 text-amber-900">{approve.error instanceof ApiError && approve.error.status === 409 ? 'تم تغيير هذا الإصدار أو اعتماده من مستخدم آخر. أعد تحميل الحالة وراجع سجل الإصدارات قبل المحاولة مرة أخرى.' : 'تعذر اعتماد الإصدار. راجع البيانات والصلاحيات ثم حاول مرة أخرى.'}</div>}
        <Card><CardHeader><CardTitle className="flex items-center gap-2"><Check className="size-4 text-emerald-600" />حالة الإصدار الحالي</CardTitle></CardHeader><CardContent>{activeDefinition ? <div className="space-y-3 text-sm"><div className="flex items-center justify-between"><span className="text-slate-500">الإصدار</span><BidiText className="font-bold">v{activeDefinition.versionNumber}</BidiText></div><div className="flex items-center justify-between"><span className="text-slate-500">الحالة</span><Badge variant={activeDefinition.status === 'Approved' ? 'success' : activeDefinition.status === 'Draft' ? 'warning' : 'secondary'}>{statusLabels[activeDefinition.status]}</Badge></div><div className="flex items-center justify-between"><span className="text-slate-500">المراجعة</span><span>{activeDefinition.validationStatus === 'Valid' ? 'صالحة' : 'تحتاج مراجعة'}</span></div>{canApprove && activeDefinition.status === 'Draft' && <Button className="w-full" onClick={() => setApprovalDialogOpen(true)}>اعتماد الإصدار</Button>}</div> : <p className="text-sm leading-7 text-slate-600">لا يوجد إصدار محفوظ بعد.</p>}</CardContent></Card>
        <Card><CardHeader><CardTitle>معاينة التحويل</CardTitle></CardHeader><CardContent className="space-y-3"><div className="grid gap-3 grid-cols-2"><FormField label="من مستوى"><Input type="number" min="1" max="3" value={fromLevel} onChange={(event) => setFromLevel(Number(event.target.value))} /></FormField><FormField label="إلى مستوى"><Input type="number" min="1" max="3" value={toLevel} onChange={(event) => setToLevel(Number(event.target.value))} /></FormField></div><FormField label="الكمية"><Input type="number" min="0.000000000001" step="any" value={quantity} onChange={(event) => setQuantity(event.target.value)} /></FormField><Button variant="outline" className="w-full" disabled={!activeDefinition || preview.isPending || !quantity.trim()} onClick={runPreview}>احسب بدقة</Button>{preview.data && <div className="rounded-xl border border-emerald-200 bg-emerald-50 p-3 text-sm text-emerald-900"><p className="font-bold">{preview.data.decimalQuantity !== undefined && preview.data.decimalQuantity !== null ? preview.data.decimalQuantity : `${preview.data.exactNumerator}/${preview.data.exactDenominator}`}</p><p className="mt-1 text-xs">{preview.data.message}</p></div>}</CardContent></Card>
      </div>
    </div>
    <FormSection title="سجل إصدارات تعريف العبوة" description="كل إصدار محفوظ للمراجعة؛ الاعتماد لا يحذف النسخ السابقة." icon={<History className="size-4" />}>
      <DataTable columns={historyColumns} data={history.data?.items ?? []} isLoading={history.isLoading} error={history.isError ? 'تعذر تحميل سجل الإصدارات.' : null} onRetry={() => void history.refetch()} onRowClick={(row) => setSelectedDefinitionId(row.id)} emptyTitle="لا توجد إصدارات" emptyDescription="لم يتم حفظ تعريف عبوة لهذا الصنف بعد." />
      <Pagination pageIndex={page - 1} pageSize={25} totalCount={history.data?.totalCount ?? 0} onPageChange={(next) => setPage(next + 1)} />
    </FormSection>

    <Dialog open={unitDialogOpen} onOpenChange={setUnitDialogOpen} size="md"><DialogHeader onClose={() => setUnitDialogOpen(false)}><DialogTitle>إضافة وحدة عبوة</DialogTitle><DialogDescription>الوحدة الجديدة تُحفظ كقاموس مستقل ولا يتم دمجها تلقائيًا مع وحدات legacy متشابهة الاسم.</DialogDescription></DialogHeader><DialogContent className="space-y-3"><FormField label="اسم الوحدة بالعربية" required><Input value={unitNameAr} onChange={(event) => setUnitNameAr(event.target.value)} placeholder="مثال: علبة" /></FormField><FormField label="الاسم بالإنجليزية"><Input value={unitNameEn} onChange={(event) => setUnitNameEn(event.target.value)} /></FormField><FormField label="كود الوحدة"><Input value={unitCode} onChange={(event) => setUnitCode(event.target.value)} /></FormField></DialogContent><DialogFooter><DialogCancelButton onClick={() => setUnitDialogOpen(false)}>إلغاء</DialogCancelButton><Button disabled={!unitNameAr.trim() || createUnit.isPending} onClick={submitUnit}>حفظ الوحدة</Button></DialogFooter></Dialog>
    <Dialog open={approvalDialogOpen} onOpenChange={setApprovalDialogOpen} size="md"><DialogHeader onClose={() => setApprovalDialogOpen(false)}><DialogTitle>اعتماد تعريف العبوة</DialogTitle><DialogDescription>الاعتماد يحدد لقطة التحويل التي يمكن للعمليات التشغيلية قراءتها لاحقًا.</DialogDescription></DialogHeader><DialogContent><FormField label="سبب الاعتماد" required><Input value={approvalReason} onChange={(event) => setApprovalReason(event.target.value)} placeholder="مثال: تمّت مطابقة الوحدات مع سجل المصدر" /></FormField></DialogContent><DialogFooter><DialogCancelButton onClick={() => setApprovalDialogOpen(false)}>إلغاء</DialogCancelButton><Button disabled={!approvalReason.trim() || approve.isPending} onClick={submitApproval}>تأكيد الاعتماد</Button></DialogFooter></Dialog>
  </div>
}
