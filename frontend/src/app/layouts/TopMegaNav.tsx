import { useState, useRef, useEffect } from 'react'
import { NavLink, useLocation } from 'react-router-dom'
import { ChevronDown } from 'lucide-react'
import { TOP_NAV_MODULES, type TopNavModule, type MegaMenuItem } from './top-nav-config'
import { cn } from '@/common/utils/cn'

interface TopMegaNavProps {
  readonly permissions: readonly string[]
}

export function TopMegaNav({ permissions }: TopMegaNavProps) {
  const location = useLocation()
  const [activeModuleId, setActiveModuleId] = useState<string | null>(null)
  const [isPinned, setIsPinned] = useState(false)
  const navContainerRef = useRef<HTMLDivElement>(null)
  const hoverTimeoutRef = useRef<ReturnType<typeof setTimeout> | null>(null)

  // Close menu on route change
  useEffect(() => {
    setActiveModuleId(null)
    setIsPinned(false)
  }, [location.pathname, location.search])

  // Close menu when clicking outside
  useEffect(() => {
    function handleClickOutside(event: MouseEvent) {
      if (navContainerRef.current && !navContainerRef.current.contains(event.target as Node)) {
        setActiveModuleId(null)
        setIsPinned(false)
      }
    }
    document.addEventListener('mousedown', handleClickOutside)
    return () => document.removeEventListener('mousedown', handleClickOutside)
  }, [])

  // Handle Mouse Enter on Module Button
  const handleMouseEnter = (moduleId: string, hasColumns: boolean) => {
    if (hoverTimeoutRef.current) {
      clearTimeout(hoverTimeoutRef.current)
      hoverTimeoutRef.current = null
    }
    if (isPinned) return

    if (hasColumns) {
      setActiveModuleId(moduleId)
    }
  }

  // Handle Mouse Leave on Module or Dropdown
  const handleMouseLeave = () => {
    if (isPinned) return

    hoverTimeoutRef.current = setTimeout(() => {
      setActiveModuleId(null)
    }, 150)
  }

  // Handle Click on Module Button
  const handleModuleClick = (module: TopNavModule) => {
    if (!module.columns || module.columns.length === 0) {
      setActiveModuleId(null)
      setIsPinned(false)
      return
    }

    if (activeModuleId === module.id && isPinned) {
      setActiveModuleId(null)
      setIsPinned(false)
    } else {
      setActiveModuleId(module.id)
      setIsPinned(true)
    }
  }

  // Check if current route belongs to this module
  const isModuleActive = (module: TopNavModule): boolean => {
    if (module.directPath) {
      return location.pathname.startsWith(module.directPath)
    }
    if (!module.columns) return false
    return module.columns.some((col) =>
      col.items.some((item) => location.pathname.startsWith(item.path.split('?')[0]))
    )
  }

  // Filter modules by user permissions:
  // A module is visible if it has at least one permitted destination for the current user
  const isItemPermitted = (item: MegaMenuItem) => !item.permission || permissions.includes(item.permission)

  const visibleModules = TOP_NAV_MODULES.filter((module) => {
    if (module.columns && module.columns.length > 0) {
      const hasPermittedChild = module.columns.some((col) => col.items.some(isItemPermitted))
      if (module.permission) {
        return permissions.includes(module.permission) || hasPermittedChild
      }
      return hasPermittedChild
    }
    if (module.permission && !permissions.includes(module.permission)) {
      return false
    }
    return true
  })

  return (
    <div
      ref={navContainerRef}
      className="flex min-w-0 items-center"
      onMouseLeave={handleMouseLeave}
    >
      {/* Top Bar Navigation Items - Single Row */}
      <nav className="flex min-w-0 flex-wrap items-center gap-1.5" aria-label="أقسام النظام الرئيسية">
        {visibleModules.map((module) => {
          const Icon = module.icon
          const hasColumns = Boolean(module.columns && module.columns.length > 0)
          const isOpen = activeModuleId === module.id
          const isActive = isModuleActive(module)

          if (module.directPath && !hasColumns) {
            return (
              <NavLink
                key={module.id}
                to={module.directPath}
                className={cn(
                  'flex items-center gap-1.5 px-3 py-1.5 rounded-lg text-xs font-bold transition-all whitespace-nowrap',
                  isActive
                    ? 'bg-primary-muted text-primary border border-primary/20'
                    : 'text-foreground/80 hover:bg-muted hover:text-foreground'
                )}
              >
                <Icon className="size-4 shrink-0" />
                <span>{module.title}</span>
              </NavLink>
            )
          }

          return (
            <div key={module.id} className="relative flex items-center h-full">
              <button
                type="button"
                onClick={() => handleModuleClick(module)}
                onMouseEnter={() => handleMouseEnter(module.id, hasColumns)}
                aria-expanded={isOpen}
                className={cn(
                  'flex items-center gap-1.5 px-3 py-1.5 rounded-lg text-xs font-bold transition-all whitespace-nowrap cursor-pointer select-none',
                  isOpen
                    ? 'bg-primary text-primary-foreground shadow-sm ring-2 ring-primary/20'
                    : isActive
                    ? 'bg-primary-muted text-primary border border-primary/20'
                    : 'text-foreground/85 hover:bg-muted hover:text-foreground'
                )}
              >
                <Icon className="size-4 shrink-0" />
                <span>{module.title}</span>
                <ChevronDown
                  className={cn(
                    'size-3.5 opacity-80 transition-transform duration-200',
                    isOpen && 'rotate-180 opacity-100'
                  )}
                />
              </button>

              {/* Mega Menu Dropdown positioned directly under THIS tab (start-0 aligns with the tab's start in RTL) */}
              {isOpen && module.columns && module.columns.length > 0 && (
                <div
                  onMouseEnter={() => {
                    if (hoverTimeoutRef.current) {
                      clearTimeout(hoverTimeoutRef.current)
                      hoverTimeoutRef.current = null
                    }
                  }}
                  className={cn(
                    'absolute top-[calc(100%+6px)] start-0 z-50 rounded-2xl border-2 border-slate-200/90 dark:border-slate-700 bg-white dark:bg-slate-900 p-4 shadow-2xl animate-in fade-in slide-in-from-top-1 duration-150 ring-1 ring-black/5 dark:ring-white/5',
                    module.columns.length === 1
                      ? 'w-[min(21rem,calc(100vw-2rem))]'
                      : module.columns.length === 2
                      ? 'w-[min(540px,calc(100vw-2rem))]'
                      : 'w-[min(780px,calc(100vw-2rem))]'
                  )}
                >
                  <div
                    className={cn(
                      'grid gap-5',
                      module.columns.length === 1
                        ? 'grid-cols-1'
                        : module.columns.length === 2
                        ? 'grid-cols-1 sm:grid-cols-2'
                        : 'grid-cols-1 sm:grid-cols-3'
                    )}
                  >
                    {module.columns.map((col) => {
                      const visibleItems = col.items.filter(
                        (item) => !item.permission || permissions.includes(item.permission)
                      )
                      if (visibleItems.length === 0) return null

                      return (
                        <div key={col.id} className="space-y-2">
                          <div className="border-b border-slate-200 dark:border-slate-800 pb-2 mb-1.5 flex items-center gap-1.5">
                            <span className="size-2 rounded-full bg-primary shrink-0" />
                            <h4 className="text-xs font-black uppercase tracking-wider text-slate-900 dark:text-slate-100">
                              {col.title}
                            </h4>
                          </div>

                          <div className="space-y-1">
                            {visibleItems.map((item) => (
                              <MegaMenuLink
                                key={item.id}
                                item={item}
                                onClick={() => {
                                  setActiveModuleId(null)
                                  setIsPinned(false)
                                }}
                              />
                            ))}
                          </div>
                        </div>
                      )
                    })}
                  </div>
                </div>
              )}
            </div>
          )
        })}
      </nav>
    </div>
  )
}

function MegaMenuLink({
  item,
  onClick,
}: {
  readonly item: MegaMenuItem
  readonly onClick: () => void
}) {
  const location = useLocation()
  const Icon = item.icon
  const isExactActive = item.path.includes('?')
    ? `${location.pathname}${location.search}` === item.path
    : location.pathname === item.path

  return (
    <NavLink
      to={item.path}
      onClick={onClick}
      className={cn(
        'group flex items-start gap-3 rounded-xl p-3 text-start transition-all border select-none',
        isExactActive
          ? 'bg-primary-muted text-primary font-bold border-primary/40 shadow-xs ring-1 ring-primary/20'
          : 'border-slate-100 dark:border-slate-800/80 bg-slate-50/60 dark:bg-slate-800/40 text-slate-900 dark:text-slate-100 hover:bg-emerald-50/60 dark:hover:bg-emerald-950/30 hover:border-emerald-300 dark:hover:border-emerald-700 hover:shadow-xs'
      )}
    >
      <div
        className={cn(
          'flex size-9.5 shrink-0 items-center justify-center rounded-xl border transition-all duration-150 shadow-2xs',
          isExactActive
            ? 'border-primary bg-primary text-primary-foreground shadow-xs'
            : 'border-slate-200 dark:border-slate-700 bg-white dark:bg-slate-800 text-slate-700 dark:text-slate-200 group-hover:border-emerald-500 group-hover:bg-emerald-600 group-hover:text-white group-hover:scale-105'
        )}
      >
        <Icon className="size-5" />
      </div>
      <div className="min-w-0 flex-1">
        <div className="flex items-center justify-between gap-1">
          <span className="text-xs font-black text-slate-900 dark:text-white group-hover:text-emerald-700 dark:group-hover:text-emerald-400 transition-colors leading-snug">
            {item.title}
          </span>
          {item.hotkey && (
            <kbd className="rounded border border-slate-200 dark:border-slate-700 bg-white dark:bg-slate-800 px-1.5 py-0.5 font-mono text-[10px] font-bold text-slate-600 dark:text-slate-300 shadow-2xs">
              {item.hotkey}
            </kbd>
          )}
        </div>
        {item.description && (
          <p className="mt-1 text-xs font-medium leading-relaxed text-slate-600 dark:text-slate-300 line-clamp-2">
            {item.description}
          </p>
        )}
      </div>
    </NavLink>
  )
}
