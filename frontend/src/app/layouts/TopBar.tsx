import { Menu, Activity, Store, User, LogOut, PanelLeftClose, PanelLeftOpen } from 'lucide-react'
import { Link } from 'react-router-dom'
import { useState } from 'react'

export interface TopBarProps {
  readonly sidebarCollapsed: boolean
  readonly onToggleCollapse: () => void
  readonly onToggleMobileSidebar: () => void
  readonly pharmacyName?: string
  readonly branchName?: string
  readonly userName?: string
  readonly userRole?: string
}

export function TopBar({
  sidebarCollapsed,
  onToggleCollapse,
  onToggleMobileSidebar,
  pharmacyName = 'PharmaCore',
  branchName,
  userName = 'المستخدم الحالي',
  userRole = 'صيدلي',
}: TopBarProps) {
  const [showUserMenu, setShowUserMenu] = useState(false)

  return (
    <header className="sticky top-0 z-30 flex h-14 w-full items-center justify-between border-b border-slate-200 bg-white/95 px-3 backdrop-blur-md sm:px-4 shadow-2xs">
      {/* Right side: Toggle Button + Brand Logo & Title */}
      <div className="flex items-center gap-2 sm:gap-3">
        {/* Mobile menu trigger */}
        <button
          type="button"
          onClick={onToggleMobileSidebar}
          className="inline-flex size-8 items-center justify-center rounded-lg border border-slate-200 text-slate-600 hover:bg-slate-100 lg:hidden"
          aria-label="فتح القائمة الرئيسية"
        >
          <Menu className="size-4.5" />
        </button>

        {/* Desktop Sidebar Collapse Toggle */}
        <button
          type="button"
          onClick={onToggleCollapse}
          className="hidden lg:inline-flex size-8 items-center justify-center rounded-lg border border-slate-200 text-slate-600 hover:bg-slate-100 hover:text-slate-900 transition-colors"
          title={sidebarCollapsed ? 'توسيع القائمة الجانبية' : 'طي القائمة الجانبية'}
          aria-label={sidebarCollapsed ? 'توسيع القائمة الجانبية' : 'طي القائمة الجانبية'}
        >
          {sidebarCollapsed ? (
            <PanelLeftOpen className="size-4.5" />
          ) : (
            <PanelLeftClose className="size-4.5" />
          )}
        </button>

        <Link to="/" className="flex items-center gap-2 group">
          <div className="flex size-8 items-center justify-center rounded-lg bg-teal-700 text-white shadow-xs group-hover:bg-teal-800 transition-colors">
            <Activity className="size-4.5" />
          </div>
          <span className="text-sm font-extrabold tracking-tight text-slate-900 group-hover:text-teal-800 transition-colors">
            PharmaCore
          </span>
        </Link>

        {branchName && (
          <>
            <span className="hidden sm:inline-block h-4 w-px bg-slate-200" aria-hidden="true" />
            <div className="hidden sm:flex items-center gap-1.5 rounded-md border border-slate-200 bg-slate-50 px-2 py-0.5 text-xs text-slate-600">
              <Store className="size-3 text-teal-700" />
              <span className="font-semibold text-slate-800">{pharmacyName}</span>
              <span className="text-slate-300">·</span>
              <span>{branchName}</span>
            </div>
          </>
        )}
      </div>

      {/* Center: System Status */}
      <div className="hidden md:flex items-center gap-2 text-xs text-slate-500">
        <span className="size-2 rounded-full bg-emerald-500" />
        <span>النظام متصل</span>
      </div>

      {/* Left side: User Session Menu */}
      <div className="flex items-center gap-2">
        <div className="relative">
          <button
            type="button"
            onClick={() => setShowUserMenu(!showUserMenu)}
            className="flex items-center gap-2 rounded-lg border border-slate-200 bg-white px-2 py-1 text-xs text-slate-700 hover:bg-slate-50 focus:outline-hidden"
          >
            <div className="flex size-6 items-center justify-center rounded-md bg-teal-700 text-white font-bold text-[11px]">
              <User className="size-3.5" />
            </div>
            <div className="hidden text-start sm:block">
              <p className="font-bold text-slate-900 leading-tight">{userName}</p>
              <p className="text-[10px] text-slate-500 leading-tight">{userRole}</p>
            </div>
          </button>

          {showUserMenu && (
            <div className="absolute start-0 mt-2 w-48 rounded-xl border border-slate-200 bg-white p-1.5 shadow-lg z-50">
              <div className="border-b border-slate-100 pb-1.5 px-2 pt-1">
                <p className="font-bold text-xs text-slate-900">{userName}</p>
                <p className="text-[11px] text-slate-500">{userRole}</p>
              </div>
              <div className="py-1">
                <Link
                  to="/platform"
                  onClick={() => setShowUserMenu(false)}
                  className="flex items-center gap-2 rounded-lg px-2.5 py-1.5 text-xs text-slate-700 hover:bg-slate-100"
                >
                  <Activity className="size-3.5 text-slate-400" />
                  <span>حالة المنصة</span>
                </Link>
                <button
                  type="button"
                  onClick={() => setShowUserMenu(false)}
                  className="w-full flex items-center gap-2 rounded-lg px-2.5 py-1.5 text-xs text-red-700 hover:bg-red-50 text-start"
                >
                  <LogOut className="size-3.5 text-red-500" />
                  <span>تسجيل الخروج</span>
                </button>
              </div>
            </div>
          )}
        </div>
      </div>
    </header>
  )
}
