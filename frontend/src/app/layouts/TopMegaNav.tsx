import { useState, useRef, useEffect, useLayoutEffect, useCallback } from 'react'
import { NavLink, useLocation } from 'react-router-dom'
import { ChevronDown } from 'lucide-react'
import { TOP_NAV_MODULES, type TopNavModule, type MegaMenuItem } from './top-nav-config'
import { cn } from '@/common/utils/cn'

interface TopMegaNavProps {
  readonly permissions: readonly string[]
}

interface VisibleMegaMenuColumn {
  readonly id: string
  readonly title: string
  readonly items: readonly MegaMenuItem[]
}

const VIEWPORT_PADDING_PX = 12

export function TopMegaNav({ permissions }: TopMegaNavProps) {
  const location = useLocation()
  const [activeModuleId, setActiveModuleId] = useState<string | null>(null)
  const [isPinned, setIsPinned] = useState(false)
  const navContainerRef = useRef<HTMLDivElement>(null)
  const panelRef = useRef<HTMLDivElement>(null)
  const triggerRefs = useRef<Record<string, HTMLButtonElement | null>>({})
  const hoverTimeoutRef = useRef<ReturnType<typeof setTimeout> | null>(null)

  const closeMenu = useCallback((returnFocusToModuleId?: string | null) => {
    if (hoverTimeoutRef.current) {
      clearTimeout(hoverTimeoutRef.current)
      hoverTimeoutRef.current = null
    }
    setActiveModuleId(null)
    setIsPinned(false)
    if (returnFocusToModuleId) {
      triggerRefs.current[returnFocusToModuleId]?.focus()
    }
  }, [])

  // Close menu on route change
  useEffect(() => {
    closeMenu()
  }, [location.pathname, location.search, closeMenu])

  // Close menu when clicking outside
  useEffect(() => {
    function handleClickOutside(event: MouseEvent) {
      if (navContainerRef.current && !navContainerRef.current.contains(event.target as Node)) {
        closeMenu()
      }
    }
    document.addEventListener('mousedown', handleClickOutside)
    return () => document.removeEventListener('mousedown', handleClickOutside)
  }, [closeMenu])

  // Close menu on Escape key and restore focus to trigger
  useEffect(() => {
    if (!activeModuleId) return

    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        event.preventDefault()
        closeMenu(activeModuleId)
      }
    }
    document.addEventListener('keydown', handleKeyDown)
    return () => document.removeEventListener('keydown', handleKeyDown)
  }, [activeModuleId, closeMenu])

  // Clamp dropdown panel within viewport bounds synchronously before paint
  const adjustPanelPosition = useCallback(() => {
    const panel = panelRef.current
    if (!panel) return

    panel.style.transform = ''
    const rect = panel.getBoundingClientRect()
    const viewportWidth = window.innerWidth
    if (viewportWidth <= 0 || rect.width === 0) return

    let delta = 0
    if (rect.left < VIEWPORT_PADDING_PX) {
      delta = VIEWPORT_PADDING_PX - rect.left
    } else if (rect.right > viewportWidth - VIEWPORT_PADDING_PX) {
      delta = viewportWidth - VIEWPORT_PADDING_PX - rect.right
    }

    if (delta !== 0) {
      panel.style.transform = `translateX(${delta}px)`
    }
  }, [])

  useLayoutEffect(() => {
    if (!activeModuleId) return

    adjustPanelPosition()
    window.addEventListener('resize', adjustPanelPosition)
    return () => {
      window.removeEventListener('resize', adjustPanelPosition)
    }
  }, [activeModuleId, adjustPanelPosition])

  const clearHoverTimeout = () => {
    if (hoverTimeoutRef.current) {
      clearTimeout(hoverTimeoutRef.current)
      hoverTimeoutRef.current = null
    }
  }

  // Handle Mouse Enter on Module Button
  const handleMouseEnter = (moduleId: string, hasVisibleColumns: boolean) => {
    clearHoverTimeout()
    if (isPinned) return

    if (hasVisibleColumns) {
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
  const handleModuleClick = (moduleId: string, hasVisibleColumns: boolean) => {
    clearHoverTimeout()
    if (!hasVisibleColumns) {
      closeMenu()
      return
    }

    if (activeModuleId === moduleId && isPinned) {
      closeMenu()
    } else {
      setActiveModuleId(moduleId)
      setIsPinned(true)
    }
  }

  // Filter items and columns by user permissions
  const isItemPermitted = (item: MegaMenuItem) =>
    !item.permission || permissions.includes(item.permission)

  const getVisibleColumns = (module: TopNavModule): readonly VisibleMegaMenuColumn[] => {
    if (!module.columns || module.columns.length === 0) return []
    return module.columns
      .map((col) => ({
        id: col.id,
        title: col.title,
        items: col.items.filter(isItemPermitted),
      }))
      .filter((col) => col.items.length > 0)
  }

  // Check if current route belongs to this module
  const isModuleActive = (module: TopNavModule, visibleColumns: readonly VisibleMegaMenuColumn[]): boolean => {
    if (module.directPath) {
      return location.pathname.startsWith(module.directPath)
    }
    return visibleColumns.some((col) =>
      col.items.some((item) => location.pathname.startsWith(item.path.split('?')[0]))
    )
  }

  const visibleModules = TOP_NAV_MODULES.map((module) => ({
    module,
    visibleColumns: getVisibleColumns(module),
  })).filter(({ module, visibleColumns }) => {
    if (module.columns && module.columns.length > 0) {
      if (module.permission) {
        return permissions.includes(module.permission) || visibleColumns.length > 0
      }
      return visibleColumns.length > 0
    }
    if (module.permission && !permissions.includes(module.permission)) {
      return false
    }
    return true
  })

  const handleTriggerKeyDown = (
    event: React.KeyboardEvent<HTMLButtonElement>,
    moduleId: string,
    hasVisibleColumns: boolean
  ) => {
    if (!hasVisibleColumns) return
    if (event.key === 'ArrowDown') {
      event.preventDefault()
      setActiveModuleId(moduleId)
      setIsPinned(true)
      requestAnimationFrame(() => {
        const firstLink = panelRef.current?.querySelector<HTMLAnchorElement>('a[href]')
        firstLink?.focus()
      })
    }
  }

  const handlePanelKeyDown = (event: React.KeyboardEvent<HTMLDivElement>) => {
    const links = Array.from(
      panelRef.current?.querySelectorAll<HTMLAnchorElement>('a[href]') ?? []
    )
    if (links.length === 0) return

    const currentIndex = links.findIndex((el) => el === document.activeElement)
    if (event.key === 'ArrowDown') {
      event.preventDefault()
      const next = links[(currentIndex + 1) % links.length]
      next?.focus()
    } else if (event.key === 'ArrowUp') {
      event.preventDefault()
      const prev = links[(currentIndex - 1 + links.length) % links.length]
      prev?.focus()
    } else if (event.key === 'Home') {
      event.preventDefault()
      links[0]?.focus()
    } else if (event.key === 'End') {
      event.preventDefault()
      links[links.length - 1]?.focus()
    }
  }

  return (
    <div
      ref={navContainerRef}
      className="flex min-w-0 items-center"
      onMouseLeave={handleMouseLeave}
    >
      {/* Top Bar Navigation Items - Single Row */}
      <nav className="flex min-w-0 flex-wrap items-center gap-1.5" aria-label="أقسام النظام الرئيسية">
        {visibleModules.map(({ module, visibleColumns }) => {
          const Icon = module.icon
          const hasVisibleColumns = visibleColumns.length > 0
          const isOpen = activeModuleId === module.id && hasVisibleColumns
          const isActive = isModuleActive(module, visibleColumns)
          const panelId = `mega-nav-panel-${module.id}`

          if (module.directPath && !hasVisibleColumns) {
            return (
              <NavLink
                key={module.id}
                to={module.directPath}
                className={cn(
                  'flex items-center gap-1.5 rounded-lg px-3 py-1.5 text-xs font-bold transition-all whitespace-nowrap',
                  isActive
                    ? 'bg-primary-muted text-primary-hover border border-primary/35 shadow-2xs'
                    : 'text-slate-700 hover:bg-muted hover:text-foreground dark:text-slate-200'
                )}
              >
                <Icon className="size-4 shrink-0" aria-hidden="true" />
                <span>{module.title}</span>
              </NavLink>
            )
          }

          const columnCount = visibleColumns.length
          const panelWidthClass =
            columnCount === 1
              ? 'w-[min(18rem,calc(100vw-1.5rem))]'
              : columnCount === 2
              ? 'w-[min(34rem,calc(100vw-1.5rem))]'
              : 'w-[min(46rem,calc(100vw-1.5rem))]'

          const gridColsClass =
            columnCount === 1
              ? 'grid-cols-1'
              : columnCount === 2
              ? 'grid-cols-1 sm:grid-cols-2'
              : 'grid-cols-1 sm:grid-cols-2 md:grid-cols-3'

          return (
            <div key={module.id} className="relative flex h-full items-center">
              <button
                ref={(el) => {
                  triggerRefs.current[module.id] = el
                }}
                type="button"
                onClick={() => handleModuleClick(module.id, hasVisibleColumns)}
                onMouseEnter={() => handleMouseEnter(module.id, hasVisibleColumns)}
                onKeyDown={(e) => handleTriggerKeyDown(e, module.id, hasVisibleColumns)}
                aria-expanded={isOpen}
                aria-haspopup="true"
                aria-controls={isOpen ? panelId : undefined}
                className={cn(
                  'flex items-center gap-1.5 rounded-lg px-3 py-1.5 text-xs font-bold transition-all whitespace-nowrap cursor-pointer select-none focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40',
                  isOpen
                    ? 'bg-primary text-primary-foreground shadow-sm ring-2 ring-primary/25'
                    : isActive
                    ? 'bg-primary-muted text-primary-hover border border-primary/35 shadow-2xs'
                    : 'text-slate-700 hover:bg-muted hover:text-foreground dark:text-slate-200'
                )}
              >
                <Icon className="size-4 shrink-0" aria-hidden="true" />
                <span>{module.title}</span>
                <ChevronDown
                  aria-hidden="true"
                  className={cn(
                    'size-3.5 opacity-80 transition-transform duration-200',
                    isOpen && 'rotate-180 opacity-100'
                  )}
                />
              </button>

              {isOpen && (
                <div
                  ref={panelRef}
                  id={panelId}
                  role="region"
                  aria-label={`قائمة ${module.title}`}
                  onMouseEnter={clearHoverTimeout}
                  onKeyDown={handlePanelKeyDown}
                  className={cn(
                    'absolute top-[calc(100%+6px)] start-0 z-50',
                    "before:absolute before:-top-2 before:inset-x-0 before:h-2 before:content-['']",
                    panelWidthClass
                  )}
                >
                  <div className="max-h-[calc(100dvh-7rem)] overflow-y-auto rounded-xl border border-border bg-popover p-2.5 shadow-lg shadow-slate-950/10 ring-1 ring-slate-950/5 animate-in fade-in duration-150 md:max-h-[calc(100dvh-5rem)] dark:ring-white/5">
                    <div className={cn('grid gap-3', gridColsClass)}>
                      {visibleColumns.map((col, colIndex) => (
                        <div
                          key={col.id}
                          className={cn(
                            'min-w-0',
                            columnCount === 2 && colIndex > 0 && 'sm:border-s sm:border-border-subtle sm:ps-3',
                            columnCount >= 3 && colIndex > 0 && 'md:border-s md:border-border-subtle md:ps-3'
                          )}
                        >
                          <div className="mb-1.5 border-b border-border-subtle px-2 pb-1.5">
                            <h4 className="truncate text-xs font-bold text-muted-foreground">
                              {col.title}
                            </h4>
                          </div>

                          <div className="space-y-0.5">
                            {col.items.map((item) => (
                              <MegaMenuLink
                                key={item.id}
                                item={item}
                                onClick={() => closeMenu()}
                              />
                            ))}
                          </div>
                        </div>
                      ))}
                    </div>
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
      aria-current={isExactActive ? 'page' : undefined}
      className={cn(
        'group relative flex min-h-10 items-center gap-2 rounded-md px-2 py-1.5 text-start transition-colors select-none focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/50',
        isExactActive
          ? 'bg-primary-muted text-primary font-bold before:absolute before:inset-y-1 before:start-0 before:w-0.5 before:rounded-full before:bg-primary'
          : 'text-foreground hover:bg-primary-muted/60 hover:text-primary focus-visible:bg-primary-muted/60'
      )}
    >
      <Icon
        aria-hidden="true"
        className={cn(
          'size-[19px] shrink-0 transition-colors',
          isExactActive
            ? 'text-primary'
            : 'text-muted-foreground group-hover:text-primary'
        )}
      />
      <span className="min-w-0 flex-1 truncate text-[13px] font-semibold leading-5">
        {item.title}
      </span>
      {item.hotkey && (
        <kbd
          dir="ltr"
          className={cn(
            'ms-auto shrink-0 rounded-sm bg-muted/70 px-1.5 py-1 font-mono text-[10px] font-semibold leading-none text-muted-foreground transition-colors',
            isExactActive
              ? 'bg-primary/10 text-primary'
              : 'group-hover:bg-background group-hover:text-primary'
          )}
        >
          {item.hotkey}
        </kbd>
      )}
    </NavLink>
  )
}
