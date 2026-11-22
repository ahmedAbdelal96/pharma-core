import { useMemo, useState } from 'react'
import {
  Alert,
  AlertDescription,
  AlertTitle,
  Badge,
  BidiText,
  Button,
  Card,
  CardContent,
  Combobox,
  DataTable,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  FilterBar,
  KpiCard,
  PageHeader,
  Pagination,
  SearchField,
} from '@/common/components'
import { ApiError } from '@/common/api/api-error'
import type { ColumnDef } from '@/common/types/grid.types'
import { AlertCircle, Clock3, FileClock, Info, RefreshCw, TriangleAlert } from 'lucide-react'
import { usePlatformLogDays, usePlatformLogs } from '../hooks/usePlatformStatus'
import type { PlatformLog } from '../types/platform.types'

const today = () => {
  const now = new Date()
  const offset = now.getTimezoneOffset() * 60_000
  return new Date(now.getTime() - offset).toISOString().slice(0, 10)
}

const levelOptions = [
  { value: '', label: 'كل المستويات' },
  { value: 'Information', label: 'معلومات' },
  { value: 'Warning', label: 'تنبيه' },
  { value: 'Error', label: 'مشكلة' },
  { value: 'Critical', label: 'مشكلة حرجة' },
]

function formatDate(value: string) {
  const parsed = new Date(`${value}T12:00:00`)
  return Number.isNaN(parsed.getTime()) ? value : new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium' }).format(parsed)
}

function formatDateTime(value: string) {
  const parsed = new Date(value)
  return Number.isNaN(parsed.getTime())
    ? value
    : new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'medium' }).format(parsed)
}

function levelMeta(level: string) {
  const meta: Record<string, { label: string; variant: 'info' | 'warning' | 'destructive' | 'purple' | 'outline' }> = {
    Information: { label: 'معلومات', variant: 'info' },
    Warning: { label: 'تنبيه', variant: 'warning' },
    Error: { label: 'مشكلة', variant: 'destructive' },
    Critical: { label: 'حرجة', variant: 'purple' },
  }
  return meta[level] ?? { label: level, variant: 'outline' as const }
}

export function PlatformLogsPage() {
  const [date, setDate] = useState(today)
  const [level, setLevel] = useState('')
  const [search, setSearch] = useState('')
  const [pageIndex, setPageIndex] = useState(0)
  const [pageSize, setPageSize] = useState(25)
  const [selected, setSelected] = useState<PlatformLog>()

  const daysQuery = usePlatformLogDays()
  const logsQuery = usePlatformLogs({ date, level: level || undefined, search: search || undefined, page: pageIndex + 1, pageSize })
  const summary = logsQuery.data?.summary ?? { total: 0, information: 0, warning: 0, error: 0, critical: 0, other: 0 }

  const dayOptions = useMemo(() => {
    const values = new Set((daysQuery.data ?? []).map((item) => item.date))
    values.add(date)
    return [...values].sort((a, b) => b.localeCompare(a)).map((item) => ({
      value: item,
      label: formatDate(item),
      description: item,
      badge: `${daysQuery.data?.find((day) => day.date === item)?.entryCount ?? 0} سجل`,
    }))
  }, [date, daysQuery.data])

  const resetFilters = () => {
    setDate(today())
    setLevel('')
    setSearch('')
    setPageIndex(0)
  }

  const columns: ColumnDef<PlatformLog>[] = [
    {
      id: 'time',
      header: 'التوقيت',
      width: '190px',
      cell: ({ row }) => (
        <div className="flex items-center gap-1.5 whitespace-nowrap text-xs">
          <Clock3 className="size-3.5 text-slate-400" />
          <BidiText>{formatDateTime(row.timestampUtc)}</BidiText>
        </div>
      ),
    },
    {
      id: 'level',
      header: 'الحالة',
      width: '110px',
      cell: ({ row }) => {
        const meta = levelMeta(row.level)
        return <Badge variant={meta.variant} dot>{meta.label}</Badge>
      },
    },
    {
      id: 'message',
      header: 'الحدث والمشكلة',
      cell: ({ row }) => (
        <div className="min-w-[280px] max-w-[560px] leading-tight">
          <p className="truncate text-xs font-semibold text-slate-900" title={row.message}>{row.message}</p>
          <p className="mt-0.5 truncate font-mono text-[10px] text-slate-400" title={row.category}>
            <BidiText>{row.category}</BidiText>
          </p>
        </div>
      ),
    },
    {
      id: 'request',
      header: 'الطلب',
      width: '220px',
      cell: ({ row }) => (
        <div className="leading-tight">
          {row.requestPath ? (
            <p className="truncate text-xs font-medium text-slate-700">
              <BidiText>{row.httpMethod ? `${row.httpMethod} ` : ''}{row.requestPath}</BidiText>
            </p>
          ) : <span className="text-xs text-slate-400">—</span>}
          {row.statusCode !== undefined && (
            <span className={`text-[10px] font-semibold ${row.statusCode >= 500 ? 'text-rose-700' : row.statusCode >= 400 ? 'text-amber-700' : 'text-emerald-700'}`}>
              <BidiText>HTTP {row.statusCode}</BidiText>
            </span>
          )}
        </div>
      ),
    },
    {
      id: 'duration',
      header: 'المدة',
      align: 'end',
      width: '90px',
      cell: ({ row }) => <BidiText>{row.durationMs === undefined ? '—' : `${row.durationMs.toFixed(0)} مللي`}</BidiText>,
    },
  ]

  const isForbidden = logsQuery.error instanceof ApiError && logsQuery.error.status === 403

  return (
    <div className="space-y-6" dir="rtl">
      <PageHeader
        title="سجل تشغيل المنصة"
        subtitle="متابعة يومية للطلبات، التنبيهات، والمشاكل مع رقم تتبع واضح لكل حدث. السجلات لا تعرض كلمات مرور أو رموز جلسات."
        breadcrumbs={[{ label: 'المنصة', href: '/platform' }, { label: 'سجل التشغيل' }]}
        status={<Badge variant="teal" dot>ملفات يومية</Badge>}
        secondaryActions={<Button type="button" variant="outline" size="sm" className="gap-2" onClick={() => void logsQuery.refetch()} disabled={logsQuery.isFetching}><RefreshCw className={`size-4 ${logsQuery.isFetching ? 'animate-spin' : ''}`} />تحديث</Button>}
      />

      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <KpiCard title="كل السجلات" value={summary.total} icon={<FileClock className="size-5" />} accent="teal" subtitle="في اليوم المحدد" />
        <KpiCard title="معلومات" value={summary.information} icon={<Info className="size-5" />} accent="blue" />
        <KpiCard title="تنبيهات" value={summary.warning} icon={<TriangleAlert className="size-5" />} accent="amber" />
        <KpiCard title="مشاكل" value={summary.error + summary.critical} icon={<AlertCircle className="size-5" />} accent="destructive" subtitle={summary.critical > 0 ? `${summary.critical} حرجة` : undefined} />
      </div>

      <FilterBar
        searchInput={<SearchField value={search} onChange={(value) => { setSearch(value); setPageIndex(0) }} placeholder="ابحث في الرسالة أو المسار أو التصنيف..." autoFocus />}
        activeFilterCount={(level ? 1 : 0) + (date ? 1 : 0) + (search ? 1 : 0)}
        onResetFilters={resetFilters}
      >
        <div className="w-full sm:w-64">
          <Combobox id="platform-log-date" value={date} onChange={(value) => { if (value) { setDate(value); setPageIndex(0) } }} options={dayOptions} placeholder="اختار يوم السجل" searchPlaceholder="ابحث بالتاريخ..." startIcon={<FileClock className="size-4" />} />
        </div>
        <div className="w-full sm:w-48">
          <Combobox id="platform-log-level" value={level} onChange={(value) => { setLevel(value ?? ''); setPageIndex(0) }} options={levelOptions} placeholder="كل المستويات" searchPlaceholder="ابحث في الحالات..." startIcon={<TriangleAlert className="size-4" />} />
        </div>
      </FilterBar>

      {isForbidden ? (
        <Alert variant="destructive" className="border-rose-200 bg-rose-50 text-rose-900">
          <AlertTitle>السجل ده متاح للمراجعة المصرّح لها فقط</AlertTitle>
          <AlertDescription>حسابك لا يملك صلاحية عرض سجل تشغيل المنصة.</AlertDescription>
        </Alert>
      ) : (
        <Card className="border-slate-200 bg-white shadow-xs">
          <CardContent className="p-0">
            <DataTable
              columns={columns}
              data={logsQuery.data?.items ?? []}
              isLoading={logsQuery.isLoading}
              error={logsQuery.isError ? 'تعذر تحميل سجل التشغيل. تأكد من تشغيل النظام ثم جرّب إعادة المحاولة.' : null}
              onRetry={() => void logsQuery.refetch()}
              onRowClick={setSelected}
              isFiltered={Boolean(level || search)}
              onResetFilters={resetFilters}
              emptyTitle="لا توجد سجلات في اليوم ده"
              emptyDescription="مافيش أحداث مسجلة أو إن الفلاتر الحالية ما جابتش نتائج."
              filteredEmptyTitle="لا توجد نتائج مطابقة"
              filteredEmptyDescription="جرّب تعديل البحث أو مسح الفلاتر."
            />
            <Pagination
              pageIndex={pageIndex}
              pageSize={pageSize}
              totalCount={logsQuery.data?.totalCount ?? 0}
              onPageChange={setPageIndex}
              onPageSizeChange={(size) => { setPageSize(size); setPageIndex(0) }}
            />
          </CardContent>
        </Card>
      )}

      <Dialog open={Boolean(selected)} onOpenChange={(open) => { if (!open) setSelected(undefined) }} size="xl">
        {selected && <>
          <DialogHeader onClose={() => setSelected(undefined)}>
            <DialogTitle>تفاصيل سجل التشغيل</DialogTitle>
            <DialogDescription>بيانات الحدث الفنية كما سُجلت في ملف اليوم، من غير محتوى حساس.</DialogDescription>
          </DialogHeader>
          <DialogContent>
            <div className="grid gap-3 sm:grid-cols-2">
              <Detail label="التوقيت" value={formatDateTime(selected.timestampUtc)} />
              <div><span className="text-xs font-semibold text-slate-500">الحالة</span><div className="mt-1"><Badge variant={levelMeta(selected.level).variant} dot>{levelMeta(selected.level).label}</Badge></div></div>
              <Detail label="التصنيف" value={selected.category} bidi />
              <Detail label="رقم الحدث" value={String(selected.eventId)} bidi />
              {selected.requestPath && <Detail label="المسار" value={`${selected.httpMethod ?? ''} ${selected.requestPath}`} bidi />}
              {selected.statusCode !== undefined && <Detail label="الاستجابة" value={`HTTP ${selected.statusCode}`} bidi />}
              {selected.durationMs !== undefined && <Detail label="المدة" value={`${selected.durationMs.toFixed(2)} مللي ثانية`} bidi />}
              {selected.correlationId && <Detail label="معرف التتبع" value={selected.correlationId} bidi />}
              {selected.userId && <Detail label="معرف المستخدم" value={selected.userId} bidi />}
            </div>
            <div className="rounded-xl border border-slate-200 bg-slate-50 p-4">
              <p className="mb-1 text-xs font-bold text-slate-500">رسالة الحدث</p>
              <p className="whitespace-pre-wrap break-words text-sm leading-6 text-slate-900">{selected.message}</p>
            </div>
            {selected.exceptionMessage && (
              <div className="rounded-xl border border-rose-200 bg-rose-50 p-4 text-rose-900">
                <p className="mb-1 text-xs font-bold">تفاصيل المشكلة</p>
                {selected.exceptionType && <p className="font-mono text-xs"><BidiText>{selected.exceptionType}</BidiText></p>}
                <p className="mt-1 whitespace-pre-wrap break-words text-sm leading-6">{selected.exceptionMessage}</p>
              </div>
            )}
          </DialogContent>
          <DialogFooter><Button type="button" variant="outline" onClick={() => setSelected(undefined)}>إغلاق</Button></DialogFooter>
        </>}
      </Dialog>
    </div>
  )
}

function Detail({ label, value, bidi = false }: { readonly label: string; readonly value: string; readonly bidi?: boolean }) {
  return <div><span className="text-xs font-semibold text-slate-500">{label}</span><p className="mt-1 truncate text-sm font-medium text-slate-900">{bidi ? <BidiText>{value}</BidiText> : value}</p></div>
}
