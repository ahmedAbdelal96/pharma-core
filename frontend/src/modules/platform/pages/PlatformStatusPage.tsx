import { PlatformStatusPanel } from '../components/PlatformStatusPanel'

export function PlatformStatusPage() {
  return (
    <section className="space-y-8">
      <div className="max-w-2xl">
        <p className="mb-3 text-sm font-semibold uppercase tracking-[0.18em] text-teal-700">الأساس التقني</p>
        <h1 className="text-3xl font-semibold tracking-tight text-slate-950 sm:text-4xl">حالة منصة PharmaCore</h1>
        <p className="mt-4 text-base leading-7 text-slate-600">
          فحص اتصال حقيقي لأساس التطبيق بقاعدة PostgreSQL. لا يتم تحميل أي عمليات صيدلية أو سجلات تجريبية من هذه الشاشة.
        </p>
      </div>
      <PlatformStatusPanel />
    </section>
  )
}
