import { PlatformStatusPanel } from '../components/PlatformStatusPanel'

export function PlatformStatusPage() {
  return (
    <section className="space-y-8">
      <div className="max-w-2xl">
        <p className="mb-3 text-sm font-semibold uppercase tracking-[0.18em] text-teal-700">Engineering foundation</p>
        <h1 className="text-3xl font-semibold tracking-tight text-slate-950 sm:text-4xl">PharmaCore platform status</h1>
        <p className="mt-4 text-base leading-7 text-slate-600">
          A small, real connectivity check for the application foundation. No pharmacy business workflows or sample records are loaded here.
        </p>
      </div>
      <PlatformStatusPanel />
    </section>
  )
}
