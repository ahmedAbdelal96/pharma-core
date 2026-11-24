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

    if (activeModuleId === module.id) {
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

  // Filter modules by user permissions
  const visibleModules = TOP_NAV_MODULES.filter((module) => {
    if (module.permission && !permissions.includes(module.permission)) {
      return false
    }
    return true
  })

  return (
    <div
      ref={navContainerRef}
      className="flex items-center h-full"
      onMouseLeave={handleMouseLeave}
    >
      {/* Top Bar Navigation Items - Single Row */}
      <nav className="flex items-center gap-1.5 h-full" aria-label="أقسام النظام الرئيسية">
        {visibleModules.map((module, idx) => {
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

          // Positioning helper for RTL:
          // Left-most items (like النظام والمنصة) should align to the left side or end to stay on screen
          const isEndItem = idx >= visibleModules.length - 2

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

              {/* Mega Menu Dropdown positioned directly under THIS tab */}
              {isOpen && module.columns && module.columns.length > 0 && (
                <div
                  onMouseEnter={() => {
                    if (hoverTimeoutRef.current) {
                      clearTimeout(hoverTimeoutRef.current)
                      hoverTimeoutRef.current = null
                    }
                  }}
                  className={cn(
                    'absolute top-[calc(100%+6px)] z-50 rounded-xl border border-border bg-white dark:bg-card p-4 shadow-2xl animate-in fade-in slide-in-from-top-1 duration-150',
                    isEndItem ? 'end-0' : 'start-0',
                    module.columns.length === 1
                      ? 'w-84'
                      : module.columns.length === 2
                      ? 'w-[540px]'
                      : 'w-[780px]'
                  )}
                >
                  <div
                    className={cn(
                      'grid gap-5',
                      module.columns.length === 1
                        ? 'grid-cols-1'
                        : module.columns.length === 2
                        ? 'grid-cols-2'
                        : 'grid-cols-3'
                    )}
                  >
                    {module.columns.map((col) => {
                      const visibleItems = col.items.filter(
                        (item) => !item.permission || permissions.includes(item.permission)
                      )
                      if (visibleItems.length === 0) return null

                      return (
                        <div key={col.id} className="space-y-2">
                          <div className="border-b border-border/80 pb-1.5 mb-1">
                            <h4 className="text-[11px] font-black uppercase tracking-wider text-foreground/70">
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
        'group flex items-start gap-3 rounded-lg p-2.5 text-start transition-all border',
        isExactActive
          ? 'bg-primary-muted text-primary font-bold border-primary/30 shadow-2xs'
          : 'border-transparent text-foreground hover:bg-muted/70 hover:border-border/60'
      )}
    >
      <div
        className={cn(
          'flex size-8.5 shrink-0 items-center justify-center rounded-lg border transition-colors shadow-2xs',
          isExactActive
            ? 'border-primary bg-primary text-primary-foreground'
            : 'border-border/70 bg-card text-foreground/80 group-hover:border-primary group-hover:text-primary group-hover:bg-primary-muted/50'
        )}
      >
        <Icon className="size-4.5" />
      </div>
      <div className="min-w-0 flex-1">
        <div className="flex items-center justify-between">
          <span className="text-xs font-extrabold text-foreground leading-tight">
            {item.title}
          </span>
          {item.hotkey && (
            <kbd className="rounded border border-border bg-muted px-1.5 py-0.5 font-mono text-[9px] font-bold text-muted-foreground">
              {item.hotkey}
            </kbd>
          )}
        </div>
        {item.description && (
          <p className="mt-1 text-[11px] font-medium leading-relaxed text-foreground/75 line-clamp-2">
            {item.description}
          </p>
        )}
      </div>
    </NavLink>
  )
}
