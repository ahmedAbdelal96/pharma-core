import { CheckCircle2, Database, ServerCog } from 'lucide-react'
import { Alert, AlertDescription, AlertTitle } from '@/common/components/ui/alert'
import { Skeleton } from '@/common/components/ui/skeleton'
import { ApiError } from '@/common/api/api-error'
import { usePlatformStatus } from '../hooks/usePlatformStatus'

export function PlatformStatusPanel() {
  const { data, error, isLoading } = usePlatformStatus()

  if (isLoading) {
    return (
      <div className="space-y-4" aria-label="Loading platform status">
        <Skeleton className="h-20 w-full" />
        <div className="grid gap-4 sm:grid-cols-3">
          <Skeleton className="h-24" />
          <Skeleton className="h-24" />
          <Skeleton className="h-24" />
        </div>
      </div>
    )
  }

  if (error || !data) {
    const isAuthError = error instanceof ApiError && (error.status === 401 || error.status === 403)
    const isDbUnavailable = error instanceof ApiError && error.status === 503
    const traceNotice = error instanceof ApiError && error.traceId ? ` (معرف التتبع: ${error.traceId})` : ''

    const title = isAuthError
      ? 'نقطة النهاية محمية — يلزم تسجيل الدخول'
      : isDbUnavailable
      ? 'قاعدة البيانات غير متاحة مؤقتاً'
      : 'حالة المنصة غير متاحة'

    const detail = isAuthError
      ? `نقطة نهاية حالة المنصة مؤمنة بسياسة ProtectedApi. خارج بيئة التطوير، تتطلب الطلبات توكن مصادقة JWT صالح.${traceNotice}`
      : isDbUnavailable
      ? `تعذر استعلام منصة PostgreSQL في الوقت الحالي. تحقق من تشغيل خادم قاعدة البيانات.${traceNotice}`
      : error instanceof ApiError
      ? `${error.message}${traceNotice}`
      : 'تعذر الوصول إلى واجهة برمجة التطبيقات (API).'

    return (
      <Alert variant="destructive">
        <AlertTitle>{title}</AlertTitle>
        <AlertDescription>{detail}</AlertDescription>
      </Alert>
    )
  }

  const checkedDate = data.checkedAtUtc ? new Date(data.checkedAtUtc) : new Date()
  const formattedDate = !isNaN(checkedDate.getTime())
    ? new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' }).format(checkedDate)
    : '—'

  return (
    <div className="space-y-5">
      <Alert variant="default" className="border-primary/30 bg-primary-muted/50 text-foreground">
        <CheckCircle2 className="mb-2 size-5 text-primary" aria-hidden="true" />
        <AlertTitle className="text-foreground font-bold">Foundation is connected</AlertTitle>
        <AlertDescription className="text-muted-foreground">
          The frontend reached the PharmaCore API and the API verified its PostgreSQL connection.
        </AlertDescription>
      </Alert>
      <div className="grid gap-4 sm:grid-cols-3">
        <StatusItem icon={<ServerCog aria-hidden="true" />} label="Application" value={data.productName} />
        <StatusItem icon={<Database aria-hidden="true" />} label="Database" value={data.databaseProvider} />
        <StatusItem icon={<CheckCircle2 aria-hidden="true" />} label="Environment" value={data.environment} />
      </div>
      <p className="text-xs text-muted-foreground">
        Checked {formattedDate}
      </p>
    </div>
  )
}

function StatusItem({ icon, label, value }: { icon: React.ReactNode; label: string; value: string }) {
  return (
    <div className="rounded-xl border border-border bg-card p-5 shadow-xs">
      <div className="mb-4 flex size-9 items-center justify-center rounded-lg bg-primary-muted text-primary shadow-2xs">
        {icon}
      </div>
      <p className="text-xs font-medium uppercase tracking-wide text-muted-foreground">{label}</p>
      <p className="mt-1 text-lg font-semibold text-foreground">{value}</p>
    </div>
  )
}
