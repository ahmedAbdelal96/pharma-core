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
    const detail = error instanceof ApiError ? `${error.message}${error.traceId ? ` (Trace ID: ${error.traceId})` : ''}` : 'The API could not be reached.'
    return (
      <Alert variant="destructive">
        <AlertTitle>Platform status unavailable</AlertTitle>
        <AlertDescription>{detail}</AlertDescription>
      </Alert>
    )
  }

  return (
    <div className="space-y-5">
      <Alert className="border-teal-200 bg-teal-50 text-teal-950">
        <CheckCircle2 className="mb-2 size-5 text-teal-700" aria-hidden="true" />
        <AlertTitle>Foundation is connected</AlertTitle>
        <AlertDescription className="text-teal-900">
          The frontend reached the PharmaCore API and the API verified its PostgreSQL connection.
        </AlertDescription>
      </Alert>
      <div className="grid gap-4 sm:grid-cols-3">
        <StatusItem icon={<ServerCog aria-hidden="true" />} label="Application" value={data.productName} />
        <StatusItem icon={<Database aria-hidden="true" />} label="Database" value={data.databaseProvider} />
        <StatusItem icon={<CheckCircle2 aria-hidden="true" />} label="Environment" value={data.environment} />
      </div>
      <p className="text-xs text-slate-500">
        Checked {new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(data.checkedAtUtc))}
      </p>
    </div>
  )
}

function StatusItem({ icon, label, value }: { icon: React.ReactNode; label: string; value: string }) {
  return (
    <div className="rounded-xl border border-slate-200 bg-white p-5 shadow-sm">
      <div className="mb-4 flex size-9 items-center justify-center rounded-lg bg-slate-100 text-teal-700">{icon}</div>
      <p className="text-xs font-medium uppercase tracking-wide text-slate-500">{label}</p>
      <p className="mt-1 text-lg font-semibold text-slate-950">{value}</p>
    </div>
  )
}
