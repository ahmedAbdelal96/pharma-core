import { NavLink, useLocation } from 'react-router-dom'
import {
  PHARMACY_NAVIGATION_GROUPS,
  type NavBadge,
} from './navigation'
import { Shield, ChevronRight, ChevronLeft } from 'lucide-react'

export interface SidebarProps {
  readonly collapsed?: boolean
  readonly onToggleCollapse?: () => void
  readonly className?: string
  readonly onItemClick?: () => void
}

export function Sidebar({
  collapsed = false,
  onToggleCollapse,
  className = '',
  onItemClick,
}: SidebarProps) {
  const location = useLocation()

  return (
    <aside
      className={`flex h-full flex-col justify-between border-e border-slate-200 bg-white transition-all duration-200 ease-in-out ${
        collapsed ? 'w-16' : 'w-64'
      } ${className}`}
      aria-label="القائمة الجانبية للنظام"
    >
      {/* Scrollable Navigation Groups */}
      <div className="flex-1 overflow-y-auto px-2 py-3 space-y-4">
        {PHARMACY_NAVIGATION_GROUPS.map((group, groupIdx) => (
          <div key={group.id} className="space-y-1">
            {!collapsed ? (
              <h3 className="px-3 text-[11px] font-bold uppercase tracking-wider text-slate-400">
                {group.label}
              </h3>
            ) : groupIdx > 0 ? (
              <hr className="my-2 border-slate-100" aria-hidden="true" />
            ) : null}

            <div className="space-y-0.5 pt-0.5">
              {group.items.map((item) => {
                const Icon = item.icon
                const isExactActive = item.path.includes('?')
                  ? `${location.pathname}${location.search}` === item.path
                  : location.pathname === item.path

                return (
                  <NavLink
                    key={item.id}
                    to={item.path}
                    onClick={onItemClick}
                    title={collapsed ? item.title : undefined}
                    className={() =>
                      `group relative flex items-center rounded-lg text-xs font-semibold transition-all ${
                        collapsed
                          ? 'justify-center p-2.5'
                          : 'justify-between px-3 py-2'
                      } ${
                        isExactActive
                          ? 'bg-teal-50 text-teal-900 font-bold border-s-[3px] border-teal-700 shadow-2xs'
                          : 'text-slate-600 hover:bg-slate-100/80 hover:text-slate-900'
                      }`
                    }
                  >
                    <div
                      className={`flex items-center gap-2.5 min-w-0 ${
                        collapsed ? 'justify-center' : ''
                      }`}
                    >
                      <Icon
                        className={`size-4.5 shrink-0 transition-colors ${
                          isExactActive
                            ? 'text-teal-700'
                            : 'text-slate-400 group-hover:text-slate-700'
                        }`}
                      />
                      {!collapsed && <span className="truncate">{item.title}</span>}
                    </div>

                    {!collapsed && (
                      <div className="flex items-center gap-1.5 shrink-0">
                        {item.badge && <SidebarBadge badge={item.badge} />}
                        {item.hotkey && (
                          <kbd className="rounded border border-slate-200 bg-slate-100 px-1.5 py-0.5 font-mono text-[10px] text-slate-500">
                            {item.hotkey}
                          </kbd>
                        )}
                      </div>
                    )}
                  </NavLink>
                )
              })}
            </div>
          </div>
        ))}
      </div>

      {/* Footer / Toggle & Platform Indicator */}
      <div className="border-t border-slate-200 p-2 bg-slate-50/50">
        {onToggleCollapse && (
          <button
            type="button"
            onClick={onToggleCollapse}
            className={`hidden lg:flex w-full items-center rounded-lg p-2 text-xs font-semibold text-slate-500 hover:bg-slate-100 hover:text-slate-900 transition-colors ${
              collapsed ? 'justify-center' : 'justify-between'
            }`}
            title={collapsed ? 'توسيع القائمة [Ctrl+B]' : 'طي القائمة [Ctrl+B]'}
          >
            {!collapsed && (
              <span className="flex items-center gap-1.5 text-slate-600">
                <Shield className="size-3.5 text-teal-700" />
                <span>PharmaCore Platform</span>
              </span>
            )}
            {collapsed ? (
              <ChevronLeft className="size-4" />
            ) : (
              <ChevronRight className="size-4" />
            )}
          </button>
        )}
      </div>
    </aside>
  )
}

function SidebarBadge({ badge }: { badge: NavBadge }) {
  const variantStyles = {
    warning: 'bg-amber-100 text-amber-900 border-amber-300',
    danger: 'bg-rose-100 text-rose-900 border-rose-300 font-bold',
    info: 'bg-teal-100 text-teal-900 border-teal-300',
    neutral: 'bg-slate-100 text-slate-700 border-slate-200',
  }[badge.variant]

  return (
    <span
      className={`inline-flex items-center justify-center rounded-full border px-2 py-0.5 text-[11px] font-mono font-bold leading-none ${variantStyles}`}
    >
      {badge.text}
    </span>
  )
}
