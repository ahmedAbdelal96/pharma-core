import {
  useState,
  useRef,
  useEffect,
  useLayoutEffect,
  useCallback,
  useId,
  type CSSProperties,
  type ReactNode,
  type KeyboardEvent,
  type MouseEvent as ReactMouseEvent,
} from 'react'
import { createPortal } from 'react-dom'
import { Check, ChevronDown, Loader2, Search, X } from 'lucide-react'
import { BidiText } from './bidi-text'
import { Badge } from '@/common/components/ui/badge'
import { cn } from '@/common/utils/cn'

export interface ComboboxOption {
  readonly value: string
  readonly label: string
  readonly description?: string
  readonly badge?: string
  readonly icon?: ReactNode
  readonly disabled?: boolean
}

export interface ComboboxProps {
  readonly options?: readonly ComboboxOption[]
  readonly value?: string | null
  readonly onChange: (value: string | null) => void
  readonly onSearch?: (query: string) => void | Promise<void>
  readonly asyncSearch?: (query: string) => Promise<readonly ComboboxOption[]>
  readonly isLoading?: boolean
  readonly placeholder?: string
  readonly searchPlaceholder?: string
  readonly emptyMessage?: string
  readonly label?: string
  readonly startIcon?: ReactNode
  readonly clearable?: boolean
  readonly searchable?: boolean
  readonly disabled?: boolean
  readonly error?: boolean
  readonly className?: string
  readonly id?: string
  readonly debounceMs?: number
}

/**
 * High-contrast, RTL-native Combobox for PharmaCore.
 * Supports static option lists, debounced async search, stale response cancellation,
 * accessible keyboard navigation, and full ARIA listbox semantics.
 */
export function Combobox({
  options = [],
  value,
  onChange,
  onSearch,
  asyncSearch,
  isLoading: externalLoading = false,
  placeholder = 'اختر من القائمة...',
  searchPlaceholder = 'ابحث هنا...',
  emptyMessage = 'لا توجد نتائج مطابقة',
  label,
  startIcon,
  clearable = true,
  searchable = true,
  disabled = false,
  error = false,
  className,
  id: propId,
  debounceMs = 300,
}: ComboboxProps) {
  const generatedId = useId()
  const comboboxId = propId ?? generatedId
  const listboxId = `${comboboxId}-listbox`

  const [isOpen, setIsOpen] = useState(false)
  const [query, setQuery] = useState('')
  const [internalOptions, setInternalOptions] = useState<readonly ComboboxOption[]>(options)
  const [isAsyncLoading, setIsAsyncLoading] = useState(false)
  const [highlightedIndex, setHighlightedIndex] = useState<number>(-1)
  const [floatingStyle, setFloatingStyle] = useState<CSSProperties | null>(null)
  const [listMaxHeight, setListMaxHeight] = useState<number>(240)

  const containerRef = useRef<HTMLDivElement>(null)
  const triggerRef = useRef<HTMLButtonElement>(null)
  const dropdownRef = useRef<HTMLDivElement>(null)
  const searchInputRef = useRef<HTMLInputElement>(null)
  const listRef = useRef<HTMLUListElement>(null)
  const searchRequestIdRef = useRef<number>(0)

  const updatePosition = useCallback(() => {
    const trigger = triggerRef.current
    if (!trigger) return

    const rect = trigger.getBoundingClientRect()
    const viewportWidth = window.innerWidth
    const viewportHeight = window.innerHeight
    const margin = 8
    const gap = 6
    const maxAllowedWidth = Math.max(200, viewportWidth - margin * 2)
    const width = Math.min(Math.max(rect.width, 220), maxAllowedWidth)
    const spaceBelow = viewportHeight - rect.bottom - margin - gap
    const spaceAbove = rect.top - margin - gap
    const openUpward = spaceBelow < 220 && spaceAbove > spaceBelow
    const availableVertical = Math.max(120, openUpward ? spaceAbove : spaceBelow)
    const chromeHeight = searchable ? 56 : 16
    const nextMaxListHeight = Math.max(110, Math.min(280, availableVertical - chromeHeight))

    // In RTL, align right edge of dropdown with right edge of trigger, clamped to viewport
    const preferredLeft = rect.right - width
    const left = Math.max(margin, Math.min(preferredLeft, viewportWidth - width - margin))

    setListMaxHeight(nextMaxListHeight)
    setFloatingStyle({
      position: 'fixed',
      left,
      width,
      zIndex: 120,
      ...(openUpward
        ? { bottom: viewportHeight - rect.top + gap }
        : { top: rect.bottom + gap }),
    })
  }, [searchable])

  useLayoutEffect(() => {
    if (!isOpen) {
      setFloatingStyle(null)
      return
    }
    updatePosition()
    window.addEventListener('resize', updatePosition)
    window.addEventListener('scroll', updatePosition, true)
    return () => {
      window.removeEventListener('resize', updatePosition)
      window.removeEventListener('scroll', updatePosition, true)
    }
  }, [isOpen, updatePosition])

  // Keep internal options in sync when external options prop changes
  useEffect(() => {
    if (!asyncSearch) {
      setInternalOptions(options)
    }
  }, [options, asyncSearch])

  // Debounced async searching with race condition prevention
  useEffect(() => {
    if (!isOpen) return

    if (asyncSearch) {
      const requestId = ++searchRequestIdRef.current
      setIsAsyncLoading(true)

      const timer = setTimeout(async () => {
        try {
          const results = await asyncSearch(query)
          if (requestId === searchRequestIdRef.current) {
            setInternalOptions(results)
            setHighlightedIndex(results.length > 0 ? 0 : -1)
          }
        } catch {
          if (requestId === searchRequestIdRef.current) {
            setInternalOptions([])
          }
        } finally {
          if (requestId === searchRequestIdRef.current) {
            setIsAsyncLoading(false)
          }
        }
      }, debounceMs)

      return () => clearTimeout(timer)
    } else if (onSearch) {
      const timer = setTimeout(() => {
        onSearch(query)
      }, debounceMs)
      return () => clearTimeout(timer)
    }
  }, [query, isOpen, asyncSearch, onSearch, debounceMs])

  // Selected option lookup
  const selectedOption = (asyncSearch ? [...internalOptions, ...options] : internalOptions).find(
    (opt) => opt.value === value
  )

  // Filter options client-side only when not using server-side asyncSearch
  const displayedOptions = asyncSearch
    ? internalOptions
    : internalOptions.filter(
        (opt) =>
          opt.label.toLowerCase().includes(query.toLowerCase()) ||
          (opt.description && opt.description.toLowerCase().includes(query.toLowerCase()))
      )

  const isLoading = externalLoading || isAsyncLoading

  // Close on click outside (check both trigger container and portaled dropdown)
  useEffect(() => {
    function handleClickOutside(event: MouseEvent) {
      const target = event.target as Node
      if (
        containerRef.current?.contains(target) ||
        dropdownRef.current?.contains(target)
      ) {
        return
      }
      setIsOpen(false)
    }

    if (isOpen) {
      document.addEventListener('mousedown', handleClickOutside)
    }
    return () => {
      document.removeEventListener('mousedown', handleClickOutside)
    }
  }, [isOpen])

  // Focus management on open/close
  useEffect(() => {
    if (isOpen) {
      setQuery('')
      const selIdx = selectedOption
        ? displayedOptions.findIndex((o) => o.value === selectedOption.value)
        : 0
      setHighlightedIndex(selIdx >= 0 ? selIdx : 0)
      if (searchable) {
        setTimeout(() => searchInputRef.current?.focus(), 30)
      }
    }
  }, [isOpen, searchable])

  // Scroll active option into view
  useEffect(() => {
    if (isOpen && highlightedIndex >= 0 && listRef.current) {
      const activeItem = listRef.current.children[highlightedIndex] as HTMLElement | undefined
      activeItem?.scrollIntoView({ block: 'nearest' })
    }
  }, [highlightedIndex, isOpen])

  const handleSelect = (option: ComboboxOption) => {
    if (option.disabled) return
    onChange(option.value)
    setIsOpen(false)
    triggerRef.current?.focus()
  }

  const handleClear = (e: ReactMouseEvent) => {
    e.stopPropagation()
    onChange(null)
    triggerRef.current?.focus()
  }

  const handleTriggerKeyDown = (e: KeyboardEvent<HTMLButtonElement>) => {
    if (disabled) return

    if (isOpen && !searchable) {
      handleInputKeyDown(e as unknown as KeyboardEvent<HTMLInputElement>)
      return
    }

    if (e.key === 'ArrowDown' || e.key === 'ArrowUp' || e.key === 'Enter' || e.key === ' ') {
      e.preventDefault()
      setIsOpen(true)
    }
  }

  const handleInputKeyDown = (e: KeyboardEvent<HTMLInputElement>) => {
    switch (e.key) {
      case 'ArrowDown':
        e.preventDefault()
        setHighlightedIndex((prev) => (prev < displayedOptions.length - 1 ? prev + 1 : 0))
        break

      case 'ArrowUp':
        e.preventDefault()
        setHighlightedIndex((prev) => (prev > 0 ? prev - 1 : displayedOptions.length - 1))
        break

      case 'Enter':
        e.preventDefault()
        if (highlightedIndex >= 0 && highlightedIndex < displayedOptions.length) {
          handleSelect(displayedOptions[highlightedIndex])
        }
        break

      case 'Escape':
        e.preventDefault()
        e.stopPropagation()
        setIsOpen(false)
        triggerRef.current?.focus()
        break

      case 'Tab':
        setIsOpen(false)
        break
    }
  }

  const activeOptionId =
    highlightedIndex >= 0 && highlightedIndex < displayedOptions.length
      ? `${comboboxId}-option-${displayedOptions[highlightedIndex].value}`
      : undefined

  return (
    <div ref={containerRef} className={cn('relative w-full', className)} onKeyDown={(event) => {
      if (event.key === 'Escape' && isOpen) {
        event.preventDefault()
        setIsOpen(false)
        triggerRef.current?.focus()
      }
    }}>
      {/* Combobox Trigger Button */}
      <button
        ref={triggerRef}
        type="button"
        id={comboboxId}
        role="combobox"
        aria-label={label}
        aria-haspopup="listbox"
        aria-expanded={isOpen}
        aria-controls={listboxId}
        aria-disabled={disabled}
        disabled={disabled}
        onClick={() => !disabled && setIsOpen(!isOpen)}
        onKeyDown={handleTriggerKeyDown}
        className={cn(
          'flex h-10 w-full items-center justify-between rounded-lg border bg-card px-3 py-2 text-sm text-foreground transition-colors',
          'border-input focus-visible:border-primary focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring',
          'disabled:cursor-not-allowed disabled:bg-muted disabled:text-muted-foreground',
          error && 'border-destructive focus-visible:border-destructive focus-visible:ring-destructive/20',
          isOpen && 'border-primary ring-2 ring-ring'
        )}
      >
        <div className="flex items-center gap-2 overflow-hidden text-start">
          {startIcon && <span className="shrink-0 text-muted-foreground">{startIcon}</span>}
          {selectedOption ? (
            <span className="flex items-center gap-2 truncate">
              {selectedOption.icon}
              <span className="truncate font-medium">{selectedOption.label}</span>
              {selectedOption.badge && (
                <Badge variant="outline" size="sm" className="shrink-0">
                  {selectedOption.badge}
                </Badge>
              )}
            </span>
          ) : (
            <span className="text-muted-foreground truncate">{placeholder}</span>
          )}
        </div>

        <div className="flex items-center gap-1 ps-1">
          {clearable && selectedOption && !disabled && (
            <span
              role="button"
              tabIndex={0}
              onClick={handleClear}
              onKeyDown={(e) => {
                if (e.key === 'Enter' || e.key === ' ') {
                  e.preventDefault()
                  handleClear(e as unknown as ReactMouseEvent)
                }
              }}
              className="rounded p-0.5 text-muted-foreground hover:bg-muted hover:text-foreground transition-colors"
              aria-label="مسح الاختيار"
            >
              <X className="size-3.5" />
            </span>
          )}
          <ChevronDown
            className={cn(
              'size-4 text-muted-foreground transition-transform duration-200',
              isOpen && 'rotate-180'
            )}
            aria-hidden="true"
          />
        </div>
      </button>

      {/* Portaled Dropdown Menu & Search Input (never clipped by overflow containers) */}
      {isOpen &&
        typeof document !== 'undefined' &&
        createPortal(
          <div
            ref={dropdownRef}
            style={
              floatingStyle ?? {
                position: 'fixed',
                top: -9999,
                left: -9999,
                zIndex: 120,
              }
            }
            onKeyDown={(event) => {
              if (event.key === 'Escape') {
                event.preventDefault()
                event.stopPropagation()
                setIsOpen(false)
                triggerRef.current?.focus()
              }
            }}
            className="rounded-xl border border-border bg-card p-1.5 shadow-xl animate-in fade-in zoom-in-95"
            dir="rtl"
          >
            {/* Search box inside dropdown */}
            {searchable && (
              <div className="relative mb-1.5 flex items-center border-b border-border-subtle pb-1.5 px-1">
                {isLoading ? (
                  <Loader2 className="size-4 text-primary animate-spin absolute start-2" />
                ) : (
                  <Search className="size-4 text-muted-foreground absolute start-2" />
                )}
                <input
                  ref={searchInputRef}
                  type="text"
                  role="searchbox"
                  aria-label={searchPlaceholder}
                  value={query}
                  onChange={(e) => setQuery(e.target.value)}
                  onKeyDown={handleInputKeyDown}
                  placeholder={searchPlaceholder}
                  className="w-full rounded-md bg-muted/50 py-1.5 pe-2 ps-8 text-xs text-foreground placeholder:text-muted-foreground focus:outline-none"
                />
                {query && (
                  <button
                    type="button"
                    onClick={() => setQuery('')}
                    className="absolute end-2 rounded p-0.5 text-muted-foreground hover:text-foreground"
                    aria-label="مسح نص البحث"
                  >
                    <X className="size-3.5" />
                  </button>
                )}
              </div>
            )}

            {/* Listbox */}
            <ul
              ref={listRef}
              id={listboxId}
              role="listbox"
              aria-activedescendant={activeOptionId}
              style={{ maxHeight: listMaxHeight }}
              className="overflow-y-auto space-y-0.5 p-0.5 text-sm"
            >
              {isLoading && displayedOptions.length === 0 ? (
                <li className="flex items-center justify-center py-6 text-xs text-muted-foreground gap-2">
                  <Loader2 className="size-4 animate-spin text-primary" />
                  <span>جاري البحث...</span>
                </li>
              ) : displayedOptions.length === 0 ? (
                <li className="py-6 text-center text-xs text-muted-foreground">{emptyMessage}</li>
              ) : (
                displayedOptions.map((option, idx) => {
                  const isSelected = option.value === value
                  const isHighlighted = idx === highlightedIndex
                  const optionId = `${comboboxId}-option-${option.value}`

                  return (
                    <li
                      key={option.value}
                      id={optionId}
                      role="option"
                      aria-selected={isSelected}
                      aria-disabled={option.disabled}
                      onClick={() => handleSelect(option)}
                      onMouseEnter={() => !option.disabled && setHighlightedIndex(idx)}
                      className={cn(
                        'flex items-center justify-between rounded-lg px-2.5 py-2 text-xs transition-colors cursor-pointer select-none',
                        option.disabled && 'cursor-not-allowed opacity-50',
                        isHighlighted && 'bg-muted text-foreground',
                        isSelected && 'bg-primary-muted text-primary font-bold'
                      )}
                    >
                      <div className="flex items-center gap-2 overflow-hidden">
                        {option.icon}
                        <div className="flex flex-col">
                          <span className="truncate">{option.label}</span>
                          {option.description && (
                            <span className="text-[11px] text-muted-foreground truncate">
                              <BidiText>{option.description}</BidiText>
                            </span>
                          )}
                        </div>
                      </div>

                      <div className="flex items-center gap-2 shrink-0 ms-2">
                        {option.badge && (
                          <Badge variant="outline" size="sm">
                            {option.badge}
                          </Badge>
                        )}
                        {isSelected && <Check className="size-3.5 text-primary" />}
                      </div>
                    </li>
                  )
                })
              )}
            </ul>
          </div>,
          document.body
        )}
    </div>
  )
}
