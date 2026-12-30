import { useState } from 'react'
import { Link } from 'react-router-dom'
import { AlertTriangle, CheckCircle2, ClipboardCheck, ExternalLink, HelpCircle, XCircle } from 'lucide-react'
import { ApiError } from '@/common/api/api-error'
import { Badge, Button, Card, CardContent, CardHeader, CardTitle, Combobox, Dialog, DialogCancelButton, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, EmptyState, ErrorState, FormField, KpiCard, PageHeader, Textarea } from '@/common/components'
import { useCurrentUser } from '@/modules/identity'
import { useAttestFieldAcceptance, useFieldAcceptance } from '../hooks/usePlatformStatus'
import type { FieldAcceptanceItem } from '../types/platform.types'

const statusMeta: Record<string, { label: string; variant: 'success'|'destructive'|'warning'|'secondary'; icon: typeof CheckCircle2 }> = {
  Pass: { label: 'تمام', variant: 'success', icon: CheckCircle2 },
  Fail: { label: 'فيه مشكلة', variant: 'destructive', icon: XCircle },
  Unknown: { label: 'مش معروف', variant: 'warning', icon: HelpCircle },
  ManualPending: { label: 'محتاج تأكيد ميداني', variant: 'secondary', icon: ClipboardCheck },
}

export function FieldAcceptancePage() {
  const user = useCurrentUser()
  const query = useFieldAcceptance()
  const attest = useAttestFieldAcceptance()
  const canManage = user.data?.permissions.includes('platform.acceptance.manage') ?? false
  const [selected, setSelected] = useState<FieldAcceptanceItem | null>(null)
  const [result, setResult] = useState<'Passed'|'Failed'|'Pending'>('Passed')
  const [note, setNote] = useState('')
  const [error, setError] = useState<string | null>(null)

  if (query.isLoading) return <div className="p-8 text-sm text-muted-foreground" dir="rtl">جاري تحميل قائمة القبول الميداني…</div>
  if (query.isError || !query.data) {
    const forbidden = query.error instanceof ApiError && query.error.status === 403
    return <div dir="rtl"><PageHeader title="القبول الميداني" subtitle="جاهزية الصيدلية للاعتماد على PharmaCore." /><ErrorState title={forbidden ? 'مش متاح لحسابك' : 'تعذر تحميل القبول الميداني'} message={forbidden ? 'القائمة دي للمالك أو من عنده صلاحية عرض القبول الميداني.' : query.error instanceof Error ? query.error.message : 'حاول تاني.'} onRetry={() => void query.refetch()} /></div>
  }
  const data = query.data
  const openAttest = (item: FieldAcceptanceItem) => { setSelected(item); setResult((item.attestationResult as typeof result) || 'Passed'); setNote(item.attestationNote ?? ''); setError(null); attest.reset() }
  const save = async () => {
    if (!selected) return
    if (result !== 'Pending' && !note.trim()) { setError('اكتب ملحوظة قصيرة: عملت إيه وشفت إيه؟'); return }
    try { await attest.mutateAsync({ itemCode: selected.code, request: { result, note: note.trim() || null } }); setSelected(null) }
    catch (err) { setError(err instanceof ApiError ? err.message : 'تعذر حفظ التأكيد. راجع الاتصال وحاول تاني.') }
  }
  return <div className="space-y-5" dir="rtl">
    <PageHeader title="القبول الميداني" subtitle={`تاريخ الشغل ${data.businessDate} · المنطقة الزمنية ${data.timeZoneId}. البنود الميدانية ما بتتأكدش إلا على جهاز الصيدلية وبياناتها وأجهزتها الحقيقية.`} secondaryActions={<Button type="button" variant="outline" onClick={() => void query.refetch()}>تحديث الأدلة</Button>} />
    <Card className={data.decision === 'Go' ? 'border-success/40 bg-success-muted/30' : 'border-warning/40 bg-warning-muted/30'}>
      <CardContent className="flex flex-wrap items-center justify-between gap-3 p-5">
        <div className="flex items-start gap-3">{data.decision === 'Go' ? <CheckCircle2 className="mt-0.5 size-6 text-success" /> : <AlertTriangle className="mt-0.5 size-6 text-warning" />}<div><h2 className="text-lg font-extrabold">{data.decision === 'Go' ? 'جاهز للاعتماد (Go)' : 'لسه مش جاهز للاعتماد (No-Go)'}</h2><p className="mt-1 text-sm text-muted-foreground">{data.decisionAr}</p></div></div>
        <Badge variant={data.decision === 'Go' ? 'success' : 'warning'}>{data.passedCount} من {data.items.length} تمام</Badge>
      </CardContent>
    </Card>
    <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-4">
      <KpiCard title="تمام" value={data.passedCount} accent="green" />
      <KpiCard title="فيه مشكلة" value={data.failedCount} accent="destructive" />
      <KpiCard title="مش معروف" value={data.unknownCount} accent="amber" />
      <KpiCard title="محتاج تأكيد" value={data.manualPendingCount} accent="blue" />
    </div>
    <Card><CardHeader><CardTitle>دليل النسخ الاحتياطي</CardTitle></CardHeader><CardContent className="space-y-1 text-sm"><p>{data.backup.messageAr}</p><p className="text-muted-foreground">الحالة: {data.backup.state ?? 'غير معروفة'} · نسخة خارجية: {data.backup.offsiteConfigured ? 'متظبطة' : 'مش متظبطة'}{data.backup.finishedAtUtc ? ` · آخر انتهاء: ${new Date(data.backup.finishedAtUtc).toLocaleString('ar-EG')}` : ''}</p>{data.backup.errorCode && <p className="text-destructive">كود الخطأ: {data.backup.errorCode}</p>}</CardContent></Card>
    {data.items.length === 0 ? <EmptyState title="مفيش بنود قبول" description="الخادم ما رجعش بنود قبول ميداني." /> : <div className="grid gap-3 lg:grid-cols-2">{data.items.map(item => { const meta = statusMeta[item.status] ?? statusMeta.Unknown; const Icon = meta.icon; return <Card key={item.code}><CardContent className="space-y-3 p-4">
      <div className="flex flex-wrap items-start justify-between gap-2"><div className="flex items-start gap-2"><Icon className="mt-0.5 size-5 text-primary" /><div><h3 className="font-extrabold">{item.titleAr}</h3><p className="mt-1 text-sm text-muted-foreground">{item.descriptionAr}</p></div></div><Badge variant={meta.variant}>{meta.label}</Badge></div>
      <p className="rounded-lg bg-muted/60 p-3 text-sm leading-6">{item.evidenceAr}</p>
      {item.attestationNote && <p className="text-sm"><span className="font-bold">ملحوظة التأكيد:</span> {item.attestationNote}{item.attestedAtUtc ? <span className="text-muted-foreground"> · {new Date(item.attestedAtUtc).toLocaleString('ar-EG')}</span> : null}</p>}
      <div className="flex flex-wrap gap-2">{item.href && <Button asChild type="button" size="sm" variant="outline"><Link to={item.href}><ExternalLink className="me-1 size-4" />افتح مكان الفحص</Link></Button>}{item.requiresAttestation && canManage && <Button type="button" size="sm" onClick={() => openAttest(item)}>سجل نتيجة الفحص</Button>}{item.requiresAttestation && !canManage && <span className="text-xs text-muted-foreground">التأكيد للمالك فقط.</span>}</div>
    </CardContent></Card> })}</div>}
    <Dialog open={Boolean(selected)} onOpenChange={open => !open && setSelected(null)} size="md">
      <DialogHeader onClose={() => setSelected(null)}><DialogTitle>{selected?.titleAr}</DialogTitle><DialogDescription>سجل اللي حصل فعلًا في الصيدلية. ما تختارش «تمام» إلا بعد التجربة والمطابقة.</DialogDescription></DialogHeader>
      <DialogContent className="space-y-4">
        <FormField label="النتيجة" required><Combobox value={result} onChange={value => setResult((value as typeof result) || 'Pending')} options={[{value:'Passed',label:'تمام — اتجرب ونجح'},{value:'Failed',label:'فيه مشكلة'},{value:'Pending',label:'لسه ما اتعملش'}]} clearable={false} /></FormField>
        <FormField label="ملحوظة ودليل مختصر" required={result !== 'Pending'} hint="مثال: اتطبع إيصال على طابعة الكاشير، أو اتطابقت عينة أرصدة بتاريخ كذا."><Textarea value={note} onChange={event => { setNote(event.target.value); setError(null) }} rows={4} autoFocus /></FormField>
        {error && <p role="alert" className="text-sm font-semibold text-destructive">{error}</p>}
      </DialogContent>
      <DialogFooter><DialogCancelButton onClick={() => setSelected(null)}>إلغاء</DialogCancelButton><Button type="button" disabled={attest.isPending} onClick={() => void save()}>{attest.isPending ? 'جاري الحفظ…' : 'حفظ التأكيد'}</Button></DialogFooter>
    </Dialog>
  </div>
}
