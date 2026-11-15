import { Activity, Languages, ShieldCheck } from 'lucide-react'
import { NavLink, Outlet } from 'react-router-dom'
import { Button } from '@/common/components/ui/button'

export function AppLayout() {
  return (
    <div className="min-h-screen bg-slate-50 text-slate-950" dir="rtl">
      <header className="border-b border-slate-200 bg-white">
        <div className="mx-auto flex max-w-6xl items-center justify-between gap-6 px-5 py-4 sm:px-8">
          <div className="flex items-center gap-3">
            <div className="flex size-10 items-center justify-center rounded-xl bg-teal-700 text-white shadow-sm">
              <Activity aria-hidden="true" className="size-5" />
            </div>
            <div>
              <p className="text-sm font-semibold tracking-wide text-teal-800">PharmaCore</p>
              <p className="text-xs text-slate-500">Pharmacy platform foundation</p>
            </div>
          </div>
          <nav aria-label="Primary navigation" className="flex items-center gap-2">
            <NavLink
              to="/platform"
              className={({ isActive }) => `rounded-md px-3 py-2 text-sm font-medium transition-colors ${isActive ? 'bg-teal-50 text-teal-800' : 'text-slate-600 hover:bg-slate-100 hover:text-slate-950'}`}
            >
              Platform status
            </NavLink>
            <Button variant="ghost" size="icon" aria-label="Arabic interface readiness">
              <Languages aria-hidden="true" />
            </Button>
          </nav>
        </div>
      </header>
      <main className="mx-auto w-full max-w-6xl px-5 py-8 sm:px-8 sm:py-12">
        <Outlet />
      </main>
      <footer className="border-t border-slate-200 bg-white">
        <div className="mx-auto flex max-w-6xl items-center gap-2 px-5 py-4 text-xs text-slate-500 sm:px-8">
          <ShieldCheck aria-hidden="true" className="size-4 text-teal-700" />
          Technical foundation mode · No pharmacy business data loaded
        </div>
      </footer>
    </div>
  )
}
