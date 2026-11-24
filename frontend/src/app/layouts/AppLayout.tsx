import { Outlet } from 'react-router-dom'
import { TopBar } from './TopBar'

export function AppLayout() {
  return (
    <div className="min-h-screen bg-slate-50/50 text-foreground flex flex-col" dir="rtl">
      {/* Sticky Single-Row TopBar with Logo + MegaNav + System Status */}
      <TopBar />

      {/* Enterprise Fluid Full-Width Workspace Layout */}
      <main className="flex-1 min-w-0 overflow-y-auto px-4 py-5 sm:px-6 lg:px-8 w-full max-w-[1600px] mx-auto">
        <Outlet />
      </main>
    </div>
  )
}
