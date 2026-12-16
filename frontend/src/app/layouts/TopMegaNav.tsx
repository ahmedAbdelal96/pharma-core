import { useState, useRef, useEffect, useLayoutEffect, useCallback } from 'react'
import { NavLink, useLocation } from 'react-router-dom'
import { ChevronDown, Menu } from 'lucide-react'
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
const GROUP_WIDTH_MIN_PX = 208
const GROUP_WIDTH_MAX_PX = 256

export function TopMegaNav({ permissions }: TopMegaNavProps) {
  const location = useLocation()
  const [activeModuleId, setActiveModuleId] = useState<string | null>(null)
  const [isPinned, setIsPinned] = useState(false)
  const [isMobileMenuOpen, setIsMobileMenuOpen] = useState(false)
  const [mobileModuleId, setMobileModuleId] = useState<string | null>(null)
  const [mobileColumnId, setMobileColumnId] = useState<string | null>(null)
  const [viewportWidth, setViewportWidth] = useState(() => window.innerWidth)
  const navContainerRef = useRef<HTMLDivElement>(null)
  const panelRef = useRef<HTMLDivElement>(null)
  const mobilePanelRef = useRef<HTMLDivElement>(null)
  const mobileTriggerRef = useRef<HTMLButtonElement>(null)
  const mobileModuleTriggerRefs = useRef<Record<string, HTMLButtonElement | null>>({})
  const triggerRefs = useRef<Record<string, HTMLButtonElement | null>>({})
  const hoverTimeoutRef = useRef<ReturnType<typeof setTimeout> | null>(null)

  const closeMenu = useCallback((returnFocusToModuleId?: string | null) => {
    if (hoverTimeoutRef.current) {
      clearTimeout(hoverTimeoutRef.current)
      hoverTimeoutRef.current = null
    }
    setActiveModuleId(null)
    setIsPinned(false)
    setIsMobileMenuOpen(false)
    setMobileModuleId(null)
    setMobileColumnId(null)
    if (returnFocusToModuleId) {
      triggerRefs.current[returnFocusToModuleId]?.focus()
    }
  }, [])

  useEffect(() => {
    const handleResize = () => {
      const width = window.innerWidth
      setViewportWidth(width)
      if (width >= 1280) {
        setIsMobileMenuOpen(false)
        setMobileModuleId(null)
        setMobileColumnId(null)
      } else {
        setActiveModuleId(null)
        setIsPinned(false)
      }
    }
    window.addEventListener('resize', handleResize)
    return () => window.removeEventListener('resize', handleResize)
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
    if (!activeModuleId && !isMobileMenuOpen) return

    function handleKeyDown(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        event.preventDefault()
        if (activeModuleId) {
          closeMenu(activeModuleId)
        } else {
          closeMenu()
          mobileTriggerRef.current?.focus()
        }
      }
    }
    document.addEventListener('keydown', handleKeyDown)
    return () => document.removeEventListener('keydown', handleKeyDown)
  }, [activeModuleId, isMobileMenuOpen, closeMenu])

  // Clamp dropdown panel within viewport bounds synchronously before paint
  const adjustPanelPosition = useCallback((panel: HTMLDivElement | null) => {
    if (!panel) return

    panel.style.transform = ''
    const rect = panel.getBoundingClientRect()
    const currentViewportWidth = window.innerWidth
    if (currentViewportWidth <= 0 || rect.width === 0) return

    const delta = rect.left < VIEWPORT_PADDING_PX
      ? VIEWPORT_PADDING_PX - rect.left
      : rect.right > currentViewportWidth - VIEWPORT_PADDING_PX
        ? currentViewportWidth - VIEWPORT_PADDING_PX - rect.right
        : 0

    if (delta !== 0) panel.style.transform = `translateX(${delta}px)`
    const availableHeight = `${Math.max(0, window.innerHeight - rect.top - VIEWPORT_PADDING_PX)}px`
    const scrollSurface = panel.id.startsWith('mega-nav-panel-')
      ? panel.firstElementChild as HTMLDivElement | null
      : panel
    if (scrollSurface) scrollSurface.style.maxHeight = availableHeight
  }, [])

  useLayoutEffect(() => {
    if (!activeModuleId) return

    const adjust = () => adjustPanelPosition(panelRef.current)
    adjust()
    window.addEventListener('resize', adjust)
    return () => {
      window.removeEventListener('resize', adjust)
    }
  }, [activeModuleId, adjustPanelPosition, viewportWidth])

  useLayoutEffect(() => {
    if (!isMobileMenuOpen) return
    const adjust = () => adjustPanelPosition(mobilePanelRef.current)
    adjust()
    window.addEventListener('resize', adjust)
    return () => window.removeEventListener('resize', adjust)
  }, [isMobileMenuOpen, adjustPanelPosition, viewportWidth])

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
    if (module.permissionSetsAnyOf) {
      return module.permissionSetsAnyOf.some((requiredSet) => requiredSet.every((permission) => permissions.includes(permission)))
    }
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

  const getContentColumnWidth = (columns: readonly VisibleMegaMenuColumn[]) => {
    const longestLabel = Math.max(
      0,
      ...columns.flatMap((column) => [
        column.title.length,
        ...column.items.map((item) => item.title.length),
      ])
    )
    return Math.max(
      GROUP_WIDTH_MIN_PX,
      Math.min(GROUP_WIDTH_MAX_PX, Math.round(longestLabel * 7 + 56))
    )
  }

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
      className="relative flex w-full min-w-0 items-center xl:w-auto"
      onMouseLeave={handleMouseLeave}
    >
      <button
        ref={mobileTriggerRef}
        type="button"
        aria-expanded={isMobileMenuOpen}
        aria-controls="mobile-module-navigation"
        onClick={() => setIsMobileMenuOpen((open) => !open)}
        className="flex h-10 w-full items-center justify-center gap-2 rounded-lg px-3 text-sm font-bold text-primary hover:bg-primary-muted/60 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary xl:hidden"
      >
        <Menu className="size-5" aria-hidden="true" />
        <span>أقسام النظام</span>
        <ChevronDown className={cn('size-4 transition-transform', isMobileMenuOpen && 'rotate-180')} aria-hidden="true" />
      </button>

      {isMobileMenuOpen && (
        <div
          ref={mobilePanelRef}
          id="mobile-module-navigation"
          className="absolute start-0 top-[calc(100%+4px)] z-50 w-[calc(100vw-1.5rem)] max-w-[28rem] overflow-y-auto rounded-xl border border-border bg-popover p-2.5 shadow-lg shadow-slate-950/10 ring-1 ring-slate-950/5 dark:ring-white/5 xl:hidden"
        >
          <div className="mb-2 flex items-center gap-2 border-b border-border-subtle px-2 pb-2 text-sm font-bold text-foreground">
            <Menu className="size-4 text-muted-foreground" aria-hidden="true" />
            <span>أقسام النظام</span>
          </div>
          <nav className="space-y-1" aria-label="أقسام النظام الرئيسية">
            {mobileModuleId ? (
              (() => {
                const selected = visibleModules.find(({ module }) => module.id === mobileModuleId)
                if (!selected) return null
                const Icon = selected.module.icon
                return (
                  <div>
                    <button
                      type="button"
                      onClick={() => {
                        setMobileModuleId(null)
                        setMobileColumnId(null)
                        requestAnimationFrame(() => mobileModuleTriggerRefs.current[selected.module.id]?.focus())
                      }}
                      className="mb-1 flex min-h-10 w-full items-center gap-2 rounded-md px-2 text-sm font-semibold text-muted-foreground hover:bg-muted hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/50"
                    >
                      <ChevronDown className="size-4 rotate-90" aria-hidden="true" />
                      <span>رجوع للأقسام</span>
                    </button>
                    <div className="mb-1 flex items-center gap-2 border-b border-border-subtle px-2 pb-2 text-sm font-bold text-foreground">
                      <Icon className="size-4 text-muted-foreground" aria-hidden="true" />
                      <span>{selected.module.title}</span>
                    </div>
                    <div className="space-y-1">
                      {selected.visibleColumns.map((column) => {
                        const isColumnExpanded = mobileColumnId === column.id
                        return (
                          <section key={column.id}>
                            <button
                              type="button"
                              aria-expanded={isColumnExpanded}
                              onClick={() => setMobileColumnId(isColumnExpanded ? null : column.id)}
                              className="flex min-h-10 w-full items-center gap-2 rounded-sm border-b border-border-subtle px-2 text-start text-[13px] font-bold text-muted-foreground hover:bg-muted hover:text-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/50"
                            >
                              <span className="min-w-0 flex-1 truncate">{column.title}</span>
                              <ChevronDown className={cn('size-4 shrink-0 transition-transform', isColumnExpanded && 'rotate-180')} aria-hidden="true" />
                            </button>
                            {isColumnExpanded && (
                              <div className="space-y-0.5 py-1">
                                {column.items.map((item) => (
                                  <MegaMenuLink key={item.id} item={item} onClick={() => closeMenu()} />
                                ))}
                              </div>
                            )}
                          </section>
                        )
                      })}
                    </div>
                  </div>
                )
              })()
            ) : visibleModules.map(({ module, visibleColumns }) => {
              const Icon = module.icon
              const isActive = isModuleActive(module, visibleColumns)
              if (module.directPath && visibleColumns.length === 0) {
                return (
                  <NavLink
                    key={module.id}
                    to={module.directPath}
                    onClick={() => closeMenu()}
                    aria-current={isActive ? 'page' : undefined}
                    className={cn(
                      'flex min-h-11 items-center gap-2.5 rounded-md px-3 text-sm font-semibold text-foreground hover:bg-primary-muted/60 hover:text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary',
                      isActive && 'bg-primary-muted font-bold text-primary'
                    )}
                  >
                    <Icon className="size-[19px] shrink-0 text-muted-foreground" aria-hidden="true" />
                    <span className="truncate">{module.title}</span>
                  </NavLink>
                )
              }
              return (
                <button
                  key={module.id}
                  ref={(element) => {
                    mobileModuleTriggerRefs.current[module.id] = element
                  }}
                  type="button"
                  aria-expanded={false}
                  onClick={() => {
                    setMobileModuleId(module.id)
                    setMobileColumnId(null)
                  }}
                  className={cn(
                    'flex min-h-11 w-full items-center gap-2.5 rounded-md px-3 text-start text-sm font-semibold text-foreground hover:bg-primary-muted/60 hover:text-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary',
                    isActive && 'bg-primary-muted/60 font-bold text-primary'
                  )}
                >
                  <Icon className="size-[19px] shrink-0 text-muted-foreground" aria-hidden="true" />
                  <span className="min-w-0 flex-1 truncate">{module.title}</span>
                  <ChevronDown className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
                </button>
              )
            })}
          </nav>
        </div>
      )}

      {/* Keep the established single-row desktop navigation. */}
      <nav className="hidden min-w-0 items-center gap-0.5 xl:flex xl:flex-nowrap" aria-label="أقسام النظام الرئيسية">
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
                aria-current={isActive ? 'page' : undefined}
                className={cn(
                  'flex items-center gap-1 rounded-lg px-2 py-1.5 text-xs font-bold transition-all whitespace-nowrap',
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
          const columnWidth = getContentColumnWidth(visibleColumns)
          const panelWidth = Math.min(
            columnWidth * columnCount + Math.max(0, columnCount - 1) * 12 + 24,
            Math.max(240, viewportWidth - VIEWPORT_PADDING_PX * 2)
          )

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
                  'flex items-center gap-1 rounded-lg px-2 py-1.5 text-xs font-bold transition-all whitespace-nowrap cursor-pointer select-none focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary/40',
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
                    'absolute start-0 top-[calc(100%+6px)] z-50 max-w-[calc(100vw-1.5rem)]',
                    "before:absolute before:-top-2 before:inset-x-0 before:h-2 before:content-['']"
                  )}
                  style={{ width: `${panelWidth}px` }}
                >
                  <div className="overflow-y-auto rounded-xl border border-border bg-popover p-2.5 shadow-lg shadow-slate-950/10 ring-1 ring-slate-950/5 animate-in fade-in duration-150 dark:ring-white/5">
                    <div className="mb-2 flex items-center gap-2 border-b border-border-subtle px-2 pb-2 text-sm font-bold text-foreground">
                      <Icon className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
                      <span>{module.title}</span>
                    </div>
                    <div
                      className="grid gap-3"
                      style={{ gridTemplateColumns: `repeat(auto-fit, minmax(min(100%, ${columnWidth}px), 1fr))` }}
                    >
                      {visibleColumns.map((col, colIndex) => (
                        <div
                          key={col.id}
                          className={cn(
                            'min-w-0',
                            colIndex > 0 && 'border-s border-border-subtle ps-3'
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
        'group relative flex min-h-10 items-center gap-2 rounded-md px-2 py-1.5 text-start text-sm transition-colors select-none focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary',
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
      <span className="min-w-0 flex-1 truncate text-sm font-semibold leading-5">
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
