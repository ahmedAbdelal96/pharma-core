import { NavLink, useLocation } from 'react-router-dom'
import {
  PHARMACY_NAVIGATION_GROUPS,
  type NavBadge,
} from './navigation'
import { cn } from '@/common/utils/cn'
import { useCurrentUser } from '@/modules/identity/hooks/use-auth'

export interface SidebarProps {
  readonly collapsed?: boolean
  readonly onToggleCollapse?: () => void
  readonly className?: string
  readonly onItemClick?: () => void
}

export function Sidebar({
  collapsed = false,
  className = '',
  onItemClick,
}: SidebarProps) {
  const location = useLocation()
  const { data: user } = useCurrentUser()
  const permissions = user?.permissions ?? []

  return (
    <aside
      className={cn(
        'flex h-full flex-col justify-between border-e border-border bg-card transition-all duration-200 ease-in-out',
        collapsed ? 'w-16' : 'w-64',
        className
      )}
      aria-label="القائمة الجانبية للنظام"
    >
      {/* Scrollable Navigation Groups */}
      <div className="flex-1 overflow-y-auto px-2 py-3 space-y-4">
        {PHARMACY_NAVIGATION_GROUPS.map((group, groupIdx) => (
          <div key={group.id} className="space-y-1">
            {!collapsed ? (
              <h3 className="px-3 text-[11px] font-bold uppercase tracking-wider text-muted-foreground">
                {group.label}
              </h3>
            ) : groupIdx > 0 ? (
              <hr className="my-2 border-border-subtle" aria-hidden="true" />
            ) : null}

            <div className="space-y-0.5 pt-0.5">
              {group.items.filter((item) => !item.permission || permissions.includes(item.permission)).map((item) => {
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
                      cn(
                        'group relative flex items-center rounded-lg text-xs font-semibold transition-all',
                        collapsed ? 'justify-center p-2.5' : 'justify-between px-3 py-2',
                        isExactActive
                          ? 'bg-primary-muted text-primary font-bold border-s-[3px] border-primary shadow-2xs'
                          : 'text-muted-foreground hover:bg-muted/70 hover:text-foreground'
                      )
                    }
                  >
                    <div
                      className={cn(
                        'flex items-center gap-2.5 min-w-0',
                        collapsed && 'justify-center'
                      )}
                    >
                      <Icon
                        className={cn(
                          'size-4.5 shrink-0 transition-colors',
                          isExactActive
                            ? 'text-primary'
                            : 'text-muted-foreground group-hover:text-foreground'
                        )}
                      />
                      {!collapsed && <span className="truncate">{item.title}</span>}
                    </div>

                    {!collapsed && (
                      <div className="flex items-center gap-1.5 shrink-0">
                        {item.badge && <SidebarBadge badge={item.badge} />}
                        {item.hotkey && (
                          <kbd className="rounded border border-border bg-muted px-1.5 py-0.5 font-mono text-[10px] text-muted-foreground">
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
    </aside>
  )
}

function SidebarBadge({ badge }: { badge: NavBadge }) {
  const styles = {
    warning: 'bg-warning-muted text-warning-foreground border-warning/30',
    danger: 'bg-destructive-muted text-destructive border-destructive/30',
    info: 'bg-info-muted text-info border-info/30',
    neutral: 'bg-muted text-muted-foreground border-border',
  }[badge.variant]

  return (
    <span
      className={cn(
        'rounded-full border px-1.5 py-0.2 text-[10px] font-bold font-mono',
        styles
      )}
    >
      {badge.text}
    </span>
  )
}
