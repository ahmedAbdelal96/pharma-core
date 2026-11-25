import { useMemo, useRef, useState } from 'react'
import { AlertCircle, CheckCircle2, DatabaseBackup, FileScan, RefreshCw, ShieldCheck } from 'lucide-react'
import { ApiError } from '@/common/api/api-error'
import { Alert, AlertDescription, AlertTitle, Badge, Button, Card, CardContent, CardHeader, CardTitle, Combobox, DataTable, EmptyState, ErrorState, PageHeader, Pagination, Skeleton, BidiText } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { useLatestLegacyImport, useLegacyBackups, useLegacyImportChanges, useRefreshLegacyImport, useUploadLegacyImport } from '../hooks/use-legacy-import'
import type { LegacyImportChange, LegacyImportRun } from '../types/legacy-import.types'

export function LegacyImportPage() {
  const user = useCurrentUser()
  const backups = useLegacyBackups()
  const latest = useLatestLegacyImport()
  const refresh = useRefreshLegacyImport()
  const upload = useUploadLegacyImport()
  const fileInput = useRef<HTMLInputElement>(null)
  const [selectedBackup, setSelectedBackup] = useState('')
  const [page, setPage] = useState(0)
  const run = latest.data
  const changes = useLegacyImportChanges(run?.id, page + 1)
  const permissions = useMemo(() => new Set(user.data?.permissions ?? []), [user.data?.permissions])
  const canRefresh = permissions.has('legacy.import.initiate')

  const submit = () => { if (selectedBackup) refresh.mutate(selectedBackup) }
  const chooseFile = (file: File | undefined) => { if (!file) return; upload.mutate(file, { onSuccess: (backup) => setSelectedBackup(backup.fileName) }); if (fileInput.current) fileInput.current.value = '' }
  const error = backups.error ?? (latest.error instanceof ApiError && latest.error.status === 404 ? null : latest.error)

  if (backups.isLoading || latest.isLoading) return <div className="space-y-4"><Skeleton className="h-28 w-full" /><Skeleton className="h-44 w-full" /><Skeleton className="h-80 w-full" /></div>
  if (error) return <ErrorState title="تعذر تحميل شاشة فحص النسخ القديمة" message="اتأكد إن الخدمة شغالة وإن صلاحيتك تسمح بعرض بيانات الاستيراد." onRetry={() => { void backups.refetch(); void latest.refetch() }} />

  const backupOptions = (backups.data ?? []).map((backup) => ({ value: backup.fileName, label: backup.originalFileName ? `${backup.originalFileName} · ${backup.fileName}` : backup.fileName, description: `${formatBytes(backup.sizeBytes)} · ${formatDate(backup.lastWriteTimeUtc)}` }))
  return <div className="space-y-5">
    <PageHeader title="فحص النسخة القديمة" subtitle="اختار أحدث نسخة احتياطية واضغط فحص وتحديث البيانات. النتائج تفضل دليل مراجعة ولا تغيّر الأصناف أو الرصيد المعتمد تلقائيًا." status={<span className="rounded-full border border-blue-200 bg-blue-50 px-2.5 py-1 text-xs font-semibold text-blue-700">دليل مرحلي فقط</span>} />
    <Card className="border-slate-200 bg-white shadow-xs"><CardHeader><CardTitle className="flex items-center gap-2"><DatabaseBackup className="size-5 text-emerald-600" />النسخ الاحتياطية المتاحة</CardTitle><p className="text-xs text-slate-500">اختار ملف من المجلد المحلي أو ارفعه مباشرة؛ الملف بيتحفظ باسم آمن على جهاز الـ API.</p></CardHeader><CardContent className="space-y-4"><div className="flex flex-wrap items-end gap-3"><div className="min-w-64 flex-1"><Combobox id="legacy-backup" label="آخر نسخة احتياطية" options={backupOptions} value={selectedBackup || null} onChange={(value) => setSelectedBackup(value ?? '')} placeholder="اختار ملف .bak" searchPlaceholder="دور باسم الملف..." emptyMessage="مفيش ملفات مطابقة" disabled={!canRefresh || backupOptions.length === 0} /></div><input ref={fileInput} type="file" accept=".bak,application/octet-stream" className="sr-only" onChange={(event) => chooseFile(event.target.files?.[0])} /><Button type="button" onClick={() => fileInput.current?.click()} disabled={!canRefresh || upload.isPending} className="gap-2">{upload.isPending ? <RefreshCw className="size-4 animate-spin" /> : <DatabaseBackup className="size-4" />}رفع نسخة .bak</Button><Button type="button" onClick={submit} disabled={!canRefresh || !selectedBackup || refresh.isPending} className="gap-2">{refresh.isPending ? <RefreshCw className="size-4 animate-spin" /> : <FileScan className="size-4" />}فحص وتحديث البيانات</Button></div>{!canRefresh && <Alert variant="info"><ShieldCheck className="me-2 inline size-4" /><AlertTitle className="inline">صلاحية المراجعة فقط</AlertTitle><AlertDescription className="mt-1">تقدر تشوف النتائج، لكن تشغيل تحديث نسخة جديدة أو رفع ملف يحتاج صلاحية مسؤول الاستيراد.</AlertDescription></Alert>}{upload.isError && <Alert variant="destructive"><AlertCircle className="me-2 inline size-4" /><AlertTitle className="inline">الرفع ما اكتملش</AlertTitle><AlertDescription className="mt-1">{upload.error instanceof ApiError ? upload.error.problem.detail ?? 'راجع حجم الملف وامتداده ومساحة مجلد الاستيراد.' : 'حصلت مشكلة أثناء رفع النسخة.'}</AlertDescription></Alert>}{(backups.data ?? []).length === 0 && <EmptyState title="مفيش نسخ احتياطية في المجلد" description="ارفع ملف .bak من جهازك أو حطّه في مجلد الاستيراد المحلي، وبعدها اعمل فحص وتحديث." />}</CardContent></Card>
    {refresh.isError && <Alert variant="destructive"><AlertCircle className="me-2 inline size-4" /><AlertTitle className="inline">الفحص ما اكتملش</AlertTitle><AlertDescription className="mt-1">{refresh.error instanceof ApiError ? refresh.error.problem.detail ?? 'راجع ملف النسخة وإعدادات SQL Server المحلي.' : 'حصلت مشكلة أثناء قراءة النسخة. جرّب مرة تانية بعد مراجعة المصدر.'}</AlertDescription></Alert>}
    {run && <RunSummary run={run} />}
    {run && <ChangesTable changes={changes.data?.items ?? []} isLoading={changes.isLoading} error={changes.error} page={page} totalCount={changes.data?.totalCount ?? 0} onPageChange={setPage} onRetry={() => void changes.refetch()} />}
  </div>
}

function RunSummary({ run }: { readonly run: LegacyImportRun }) {
  const cards = [['جديد', run.newCount, 'border-emerald-200 bg-emerald-50 text-emerald-800'], ['اتغير', run.changedCount, 'border-amber-200 bg-amber-50 text-amber-800'], ['من غير تغيير', run.unchangedCount, 'border-slate-200 bg-slate-50 text-slate-800'], ['محتاج مراجعة', run.reviewCount, 'border-red-200 bg-red-50 text-red-800'], ['مش موجود في الأحدث', run.missingCount, 'border-blue-200 bg-blue-50 text-blue-800']] as const
  return <Card className="border-slate-200 bg-white shadow-xs"><CardHeader><div className="flex flex-wrap items-start justify-between gap-3"><div><CardTitle className="flex items-center gap-2"><CheckCircle2 className="size-5 text-emerald-600" />آخر فحص للبيانات</CardTitle><p className="mt-1 text-xs text-slate-500">الملف: <BidiText>{run.backupFileName}</BidiText> · قاعدة المصدر: <BidiText>{run.sourceDatabaseName}</BidiText> · baseline: {run.isCurrentBaseline ? 'الأحدث حسب وقت المصدر' : 'نسخة تاريخية لا تغيّر الأحدث'}</p></div><Badge variant={run.alreadyProcessed ? 'secondary' : 'default'}>{run.alreadyProcessed ? 'النسخة اتفحصت قبل كده' : 'تم فحص البيانات'}</Badge></div></CardHeader><CardContent><div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">{cards.map(([label, value, style]) => <div key={label} className={`rounded-xl border p-3 ${style}`}><p className="text-xs font-semibold">{label}</p><p className="mt-1 text-2xl font-extrabold tabular-nums"><BidiText>{value}</BidiText></p></div>)}</div><div className="mt-4 flex flex-wrap gap-x-5 gap-y-2 text-xs text-slate-600"><span>الأصناف المفحوصة: <BidiText>{run.productRowCount}</BidiText></span><span>صفوف الرصيد المرحلي: <BidiText>{run.inventoryRowCount}</BidiText></span><span>رقم الـ FILE: <BidiText>{run.backupSetPosition}</BidiText></span><span>البصمة: <BidiText>{run.snapshotFingerprint.slice(0, 16)}…</BidiText></span></div><Alert variant="info" className="mt-4"><ShieldCheck className="me-2 inline size-4" /><AlertDescription>النتيجة دليل مراجعة فقط. مفيش رصيد مخزون أو سعر معتمد أو فاتورة اتغيرت بسبب الفحص.</AlertDescription></Alert></CardContent></Card>
}

function ChangesTable({ changes, isLoading, error, page, totalCount, onPageChange, onRetry }: { readonly changes: readonly LegacyImportChange[]; readonly isLoading: boolean; readonly error: Error | null; readonly page: number; readonly totalCount: number; readonly onPageChange: (page: number) => void; readonly onRetry: () => void }) {
  const columns: readonly ColumnDef<LegacyImportChange>[] = [
    { id: 'kind', header: 'الحالة', cell: ({ row }) => <StatusBadge kind={row.changeKind} /> },
    { id: 'domain', header: 'المجال', cell: ({ row }) => row.domain === 'ProductsCatalog' ? 'الأصناف' : row.domain === 'Inventory' ? 'دليل رصيد قديم' : row.domain },
    { id: 'name', header: 'الصنف', cell: ({ row }) => row.displayName ? <BidiText>{row.displayName}</BidiText> : <span className="text-slate-500">—</span> },
    { id: 'source', header: 'المعرّف القديم', cell: ({ row }) => <BidiText>{`${row.sourceTable}:${row.sourceRecordId}`}</BidiText> },
    { id: 'reason', header: 'ملاحظة', cell: ({ row }) => row.reviewReason || '—' },
  ]
  return <Card className="border-slate-200 bg-white shadow-xs"><CardHeader><CardTitle>التغييرات اللي محتاجة انتباه</CardTitle><p className="text-xs text-slate-500">المقارنة مبنية على هوية المصدر والبصمة، والاختفاء لا يعتبر حذفًا تلقائيًا.</p></CardHeader><CardContent className="p-0"><DataTable columns={columns} data={changes} isLoading={isLoading} error={error} onRetry={onRetry} getRowId={(row) => row.id} emptyTitle="مفيش تغييرات مسجلة" emptyDescription="النسخة الحالية اتفحصت من غير سجلات تحتاج عرض." />{!isLoading && !error && <Pagination pageIndex={page} pageSize={25} totalCount={totalCount} onPageChange={onPageChange} />}</CardContent></Card>
}

function StatusBadge({ kind }: { readonly kind: string }) { const map: Record<string, { label: string; className: string }> = { New: { label: 'جديد', className: 'border-emerald-200 bg-emerald-50 text-emerald-700' }, Changed: { label: 'اتغير', className: 'border-amber-200 bg-amber-50 text-amber-700' }, Unchanged: { label: 'من غير تغيير', className: 'border-slate-200 bg-slate-50 text-slate-700' }, NeedsReview: { label: 'محتاج مراجعة', className: 'border-red-200 bg-red-50 text-red-700' }, MissingFromLatestSnapshot: { label: 'مش موجود في الأحدث', className: 'border-blue-200 bg-blue-50 text-blue-700' } }; const value = map[kind] ?? { label: kind, className: 'border-slate-200 bg-slate-50 text-slate-700' }; return <span className={`inline-flex rounded-full border px-2 py-0.5 text-xs font-semibold ${value.className}`}>{value.label}</span> }
function formatBytes(value: number) { if (value < 1024 * 1024) return `${Math.round(value / 1024)} KB`; return `${(value / 1024 / 1024).toFixed(1)} MB` }
function formatDate(value: string) { return new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(value)) }
