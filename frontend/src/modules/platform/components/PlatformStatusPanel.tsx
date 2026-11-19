import {
  Activity,
  CheckCircle2,
  Cpu,
  Database,
  Radio,
  ServerCog,
  ShieldCheck,
  Workflow,
} from 'lucide-react'
import { Alert, AlertDescription, AlertTitle } from '@/common/components/ui/alert'
import { Skeleton } from '@/common/components/ui/skeleton'
import { Card, CardContent, CardHeader, CardTitle } from '@/common/components/ui/card'
import { ApiError } from '@/common/api/api-error'
import { usePlatformStatus } from '../hooks/usePlatformStatus'

export function PlatformStatusPanel() {
  const { data, error, isLoading } = usePlatformStatus()

  if (isLoading) {
    return (
      <div className="space-y-4" aria-label="Loading platform status">
        <Skeleton className="h-24 w-full rounded-xl" />
        <div className="grid gap-4 sm:grid-cols-3">
          <Skeleton className="h-32 rounded-xl" />
          <Skeleton className="h-32 rounded-xl" />
          <Skeleton className="h-32 rounded-xl" />
        </div>
      </div>
    )
  }

  if (error || !data) {
    const isAuthError =
      error instanceof ApiError && (error.status === 401 || error.status === 403)
    const isDbUnavailable = error instanceof ApiError && error.status === 503
    const traceNotice =
      error instanceof ApiError && error.traceId ? ` (معرف التتبع: ${error.traceId})` : ''

    const title = isAuthError
      ? 'النقطة محمية — يلزم تسجيل الدخول'
      : isDbUnavailable
      ? 'قاعدة البيانات غير متاحة مؤقتاً'
      : 'حالة المنصة غير متاحة'

    const detail = isAuthError
      ? `نقطة حالة المنصة محمية بجلسة دخول آمنة. سجّل الدخول بحساب لديه الصلاحية المطلوبة.${traceNotice}`
      : isDbUnavailable
      ? `تعذر استعلام منصة PostgreSQL في الوقت الحالي. تحقق من تشغيل خادم قاعدة البيانات.${traceNotice}`
      : error instanceof ApiError
      ? `${error.message}${traceNotice}`
      : 'تعذر الوصول إلى واجهة برمجة التطبيقات (API).'

    return (
      <Alert variant="destructive" className="border-rose-200 bg-rose-50 text-rose-900">
        <AlertTitle className="font-bold">{title}</AlertTitle>
        <AlertDescription className="text-rose-700">{detail}</AlertDescription>
      </Alert>
    )
  }

  const checkedDate = data.checkedAtUtc ? new Date(data.checkedAtUtc) : new Date()
  const formattedDate = !isNaN(checkedDate.getTime())
    ? new Intl.DateTimeFormat('ar-EG', { dateStyle: 'medium', timeStyle: 'short' }).format(
        checkedDate
      )
    : '—'

  return (
    <div className="space-y-6">
      {/* 1. Primary Live Connection Banner */}
      <div className="relative overflow-hidden rounded-2xl border border-emerald-200 bg-gradient-to-r from-emerald-50 via-teal-50/50 to-white p-5 shadow-xs">
        <div className="flex flex-col sm:flex-row items-start sm:items-center justify-between gap-4">
          <div className="flex items-center gap-3.5">
            <div className="relative flex size-11 items-center justify-center rounded-xl bg-emerald-600 text-white shadow-xs">
              <Activity className="size-6 font-bold" />
              <span className="absolute -top-0.5 -end-0.5 flex size-3">
                <span className="absolute inline-flex h-full w-full animate-ping rounded-full bg-emerald-400 opacity-75" />
                <span className="relative inline-flex size-3 rounded-full bg-emerald-500 border-2 border-white" />
              </span>
            </div>
            <div>
              <div className="flex items-center gap-2">
                <h3 className="text-base font-extrabold text-slate-900">
                  الخادم الأساسي وقاعدة البيانات متصلان
                </h3>
                <span className="rounded-full bg-emerald-100 px-2.5 py-0.5 text-xs font-semibold text-emerald-800">
                  متصل وجاهز للعمليات
                </span>
              </div>
              <p className="mt-0.5 text-xs text-slate-500">
                تم التحقق من استجابة واجهة ASP.NET Core 10 والاتصال المباشر بقاعدة PostgreSQL 17+.
              </p>
            </div>
          </div>

          <div className="flex items-center gap-2 rounded-lg border border-slate-200 bg-white px-3 py-1.5 text-xs text-slate-600 shadow-2xs font-mono">
            <Radio className="size-3 text-emerald-600 animate-pulse" />
            <span>آخر فحص: {formattedDate}</span>
          </div>
        </div>
      </div>

      {/* 2. Executive KPI Cards Grid */}
      <div className="grid gap-4 sm:grid-cols-3">
        <StatusCard
          icon={<ServerCog className="size-5" />}
          label="اسم المنظومة"
          value={data.productName}
          subtext="إصدار Modular Monolith الموحد"
          statusVariant="emerald"
        />
        <StatusCard
          icon={<Database className="size-5" />}
          label="محرك البيانات المعتمد"
          value={data.databaseProvider}
          subtext="مصدر الحقيقة لبيانات الصيدلية"
          statusVariant="blue"
        />
        <StatusCard
          icon={<CheckCircle2 className="size-5" />}
          label="بيئة التشغيل النشطة"
          value={data.environment}
          subtext="خادم التطوير المحلي"
          statusVariant="purple"
        />
      </div>

      {/* 3. System Architecture & Boundaries Overview */}
      <Card className="border-slate-200 bg-white shadow-xs">
        <CardHeader className="border-b border-slate-100 pb-3">
          <div className="flex items-center gap-2">
            <ShieldCheck className="size-5 text-emerald-600" />
            <CardTitle className="text-base font-bold text-slate-900">
              مؤشرات السلامة والمعمارية المعتمدة
            </CardTitle>
          </div>
        </CardHeader>
        <CardContent className="grid gap-4 p-5 sm:grid-cols-2 lg:grid-cols-3 text-xs">
          <div className="rounded-xl border border-slate-100 bg-slate-50/60 p-3.5 space-y-1">
            <div className="flex items-center gap-1.5 font-bold text-slate-900">
              <Cpu className="size-3.5 text-emerald-600" />
              <span>إدارة الجلسات والأمان</span>
            </div>
            <p className="text-slate-500 leading-relaxed">
              جلسات خادمية مشفرة في قاعدة البيانات ومحمية بـ HttpOnly Cookies لمنع تسريب الرموز.
            </p>
          </div>

          <div className="rounded-xl border border-slate-100 bg-slate-50/60 p-3.5 space-y-1">
            <div className="flex items-center gap-1.5 font-bold text-slate-900">
              <Workflow className="size-3.5 text-blue-600" />
              <span>فصل الوحدات الصيدلية</span>
            </div>
            <p className="text-slate-500 leading-relaxed">
              كل موديول يمتلك كياناته وقواعده دون تداخل؛ لا استعلامات عشوائية بين الموديولات.
            </p>
          </div>

          <div className="rounded-xl border border-slate-100 bg-slate-50/60 p-3.5 space-y-1 sm:col-span-2 lg:col-span-1">
            <div className="flex items-center gap-1.5 font-bold text-slate-900">
              <ShieldCheck className="size-3.5 text-purple-600" />
              <span>سجل التدقيق غير القابل للتعديل</span>
            </div>
            <p className="text-slate-500 leading-relaxed">
              كل حركة أمنية أو تعديل في الصلاحيات مسجل بصورة دائمة لأغراض الرقابة والمطابقة.
            </p>
          </div>
        </CardContent>
      </Card>
    </div>
  )
}

interface StatusCardProps {
  icon: React.ReactNode
  label: string
  value: string
  subtext: string
  statusVariant: 'emerald' | 'blue' | 'purple'
}

function StatusCard({ icon, label, value, subtext, statusVariant }: StatusCardProps) {
  const variantStyles = {
    emerald: {
      border: 'border-emerald-200/80',
      iconBg: 'bg-emerald-50 text-emerald-700',
      badge: 'bg-emerald-50 text-emerald-800',
    },
    blue: {
      border: 'border-blue-200/80',
      iconBg: 'bg-blue-50 text-blue-700',
      badge: 'bg-blue-50 text-blue-800',
    },
    purple: {
      border: 'border-purple-200/80',
      iconBg: 'bg-purple-50 text-purple-700',
      badge: 'bg-purple-50 text-purple-800',
    },
  }[statusVariant]

  return (
    <div className={`rounded-xl border ${variantStyles.border} bg-white p-5 shadow-xs transition-shadow hover:shadow-sm`}>
      <div className="flex items-center justify-between mb-3">
        <div className={`flex size-10 items-center justify-center rounded-xl ${variantStyles.iconBg}`}>
          {icon}
        </div>
        <span className="inline-flex items-center gap-1.5 text-[11px] font-semibold text-emerald-700 bg-emerald-50 px-2 py-0.5 rounded-full border border-emerald-200">
          <span className="size-1.5 rounded-full bg-emerald-500" />
          نشط ومؤكد
        </span>
      </div>
      <p className="text-xs font-semibold text-slate-500 uppercase tracking-wider">{label}</p>
      <p className="mt-1 text-xl font-extrabold text-slate-900 tracking-tight">{value}</p>
      <p className="mt-1 text-xs text-slate-400">{subtext}</p>
    </div>
  )
}
