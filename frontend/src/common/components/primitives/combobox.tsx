import {
  useState,
  useRef,
  useEffect,
  type ReactNode,
  type KeyboardEvent,
  type MouseEvent as ReactMouseEvent,
} from 'react'
import { Check, ChevronDown, Search, X } from 'lucide-react'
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
  readonly options: readonly ComboboxOption[]
  readonly value?: string | null
  readonly onChange: (value: string | null) => void
  readonly placeholder?: string
  readonly searchPlaceholder?: string
  readonly emptyMessage?: string
  readonly label?: string
  readonly startIcon?: ReactNode
  readonly clearable?: boolean
  readonly disabled?: boolean
  readonly error?: boolean
  readonly className?: string
  readonly id?: string
}

/**
 * High-contrast, RTL-native searchable Combobox.
 * Provides accessible autocomplete dropdown with keyboard navigation,
 * real-time filtering, clear action, and custom option badges.
 */
export function Combobox({
  options,
  value,
  onChange,
  placeholder = 'اختر من القائمة...',
  searchPlaceholder = 'ابحث هنا...',
  emptyMessage = 'لا توجد نتائج مطابقة',
  startIcon,
  clearable = true,
  disabled = false,
  error = false,
  className,
  id,
}: ComboboxProps) {
  const [isOpen, setIsOpen] = useState(false)
  const [query, setQuery] = useState('')
  const [highlightedIndex, setHighlightedIndex] = useState<number>(-1)

  const containerRef = useRef<HTMLDivElement>(null)
  const searchInputRef = useRef<HTMLInputElement>(null)
  const listRef = useRef<HTMLUListElement>(null)

  const selectedOption = options.find((opt) => opt.value === value)

  // Filter options based on query
  const filteredOptions = options.filter(
    (opt) =>
      opt.label.toLowerCase().includes(query.toLowerCase()) ||
      (opt.description && opt.description.toLowerCase().includes(query.toLowerCase()))
  )

  // Close on click outside
  useEffect(() => {
    function handleClickOutside(event: MouseEvent) {
      if (containerRef.current && !containerRef.current.contains(event.target as Node)) {
        setIsOpen(false)
      }
    }

    if (isOpen) {
      document.addEventListener('mousedown', handleClickOutside)
    }
    return () => {
      document.removeEventListener('mousedown', handleClickOutside)
    }
  }, [isOpen])

  // Focus search input when opened
  useEffect(() => {
    if (isOpen) {
      setQuery('')
      setHighlightedIndex(
        selectedOption ? filteredOptions.findIndex((o) => o.value === selectedOption.value) : 0
      )
      setTimeout(() => searchInputRef.current?.focus(), 30)
    }
  }, [isOpen])

  // Scroll highlighted item into view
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
  }

  const handleClear = (e: ReactMouseEvent) => {
    e.stopPropagation()
    onChange(null)
  }

  // Keyboard navigation
  const handleKeyDown = (e: KeyboardEvent) => {
    if (disabled) return

    if (!isOpen) {
      if (e.key === 'Enter' || e.key === 'ArrowDown' || e.key === ' ' || e.key === 'ArrowUp') {
        e.preventDefault()
        setIsOpen(true)
      }
      return
    }

    switch (e.key) {
      case 'ArrowDown':
        e.preventDefault()
        setHighlightedIndex((prev) => (prev < filteredOptions.length - 1 ? prev + 1 : 0))
        break

      case 'ArrowUp':
        e.preventDefault()
        setHighlightedIndex((prev) => (prev > 0 ? prev - 1 : filteredOptions.length - 1))
        break

      case 'Enter':
        e.preventDefault()
        if (highlightedIndex >= 0 && highlightedIndex < filteredOptions.length) {
          handleSelect(filteredOptions[highlightedIndex])
        }
        break

      case 'Escape':
        e.preventDefault()
        setIsOpen(false)
        break

      case 'Tab':
        setIsOpen(false)
        break
    }
  }

  return (
    <div
      ref={containerRef}
      className={cn('relative w-full select-none text-start', className)}
      onKeyDown={handleKeyDown}
      dir="rtl"
    >
      {/* Trigger Button */}
      <button
        id={id}
        type="button"
        disabled={disabled}
        onClick={() => !disabled && setIsOpen(!isOpen)}
        aria-haspopup="listbox"
        aria-expanded={isOpen}
        className={cn(
          'flex h-10 w-full items-center justify-between rounded-lg border bg-white px-3 py-2 text-sm transition-colors text-start shadow-xs',
          'border-slate-300 hover:border-slate-400 focus-visible:outline-none focus-visible:border-teal-600 focus-visible:ring-2 focus-visible:ring-teal-600/20',
          error && 'border-red-400 focus-visible:border-red-600 focus-visible:ring-red-500/20',
          disabled && 'cursor-not-allowed bg-slate-50 text-slate-400 opacity-70'
        )}
      >
        <div className="flex items-center gap-2 overflow-hidden pe-2">
          {startIcon && <span className="text-slate-400 shrink-0">{startIcon}</span>}
          {selectedOption ? (
            <div className="flex items-center gap-2 truncate">
              <span className="font-semibold text-slate-900 truncate">
                <BidiText>{selectedOption.label}</BidiText>
              </span>
              {selectedOption.badge && (
                <Badge variant="secondary" size="sm" className="font-normal shrink-0">
                  {selectedOption.badge}
                </Badge>
              )}
            </div>
          ) : (
            <span className="text-slate-400 truncate">{placeholder}</span>
          )}
        </div>

        <div className="flex items-center gap-1.5 shrink-0 text-slate-400">
          {clearable && selectedOption && !disabled && (
            <span
              role="button"
              tabIndex={0}
              onClick={handleClear}
              className="rounded p-0.5 hover:bg-slate-100 hover:text-slate-600 transition-colors"
              aria-label="مسح الاختيار"
            >
              <X className="size-3.5" />
            </span>
          )}
          <ChevronDown
            className={cn('size-4 transition-transform duration-200', isOpen && 'rotate-180 text-teal-700')}
          />
        </div>
      </button>

      {/* Popover Dropdown */}
      {isOpen && (
        <div className="absolute z-50 mt-1.5 w-full rounded-xl border border-slate-200 bg-white p-1.5 shadow-xl animate-in fade-in zoom-in-95">
          {/* Embedded Search Input */}
          <div className="relative mb-1.5 flex items-center border-b border-slate-100 pb-1.5 px-1">
            <Search className="absolute start-2.5 size-4 text-slate-400" />
            <input
              ref={searchInputRef}
              type="text"
              value={query}
              onChange={(e) => {
                setQuery(e.target.value)
                setHighlightedIndex(0)
              }}
              placeholder={searchPlaceholder}
              className="h-8 w-full rounded-md bg-slate-50 pe-3 ps-8 text-xs text-slate-800 placeholder:text-slate-400 focus:bg-white focus:outline-none focus:ring-1 focus:ring-teal-600"
            />
            {query && (
              <button
                type="button"
                onClick={() => {
                  setQuery('')
                  searchInputRef.current?.focus()
                }}
                className="absolute end-2 text-slate-400 hover:text-slate-600"
              >
                <X className="size-3.5" />
              </button>
            )}
          </div>

          {/* Options List */}
          <ul
            ref={listRef}
            role="listbox"
            tabIndex={-1}
            className="max-h-60 overflow-y-auto space-y-0.5 focus:outline-none"
          >
            {filteredOptions.length === 0 ? (
              <li className="py-4 text-center text-xs text-slate-400">
                {emptyMessage}
              </li>
            ) : (
              filteredOptions.map((opt, idx) => {
                const isSelected = selectedOption?.value === opt.value
                const isHighlighted = highlightedIndex === idx

                return (
                  <li
                    key={opt.value}
                    role="option"
                    aria-selected={isSelected}
                    onClick={() => handleSelect(opt)}
                    onMouseEnter={() => setHighlightedIndex(idx)}
                    className={cn(
                      'flex items-center justify-between rounded-lg px-2.5 py-2 text-xs transition-colors cursor-pointer',
                      isHighlighted && 'bg-teal-50 text-teal-950',
                      isSelected && 'bg-teal-50/80 font-bold text-teal-900',
                      opt.disabled && 'cursor-not-allowed opacity-50 bg-transparent text-slate-400'
                    )}
                  >
                    <div className="flex items-center gap-2 overflow-hidden">
                      {opt.icon && <span className="shrink-0 text-slate-500">{opt.icon}</span>}
                      <div className="flex flex-col truncate">
                        <span className="truncate">
                          <BidiText>{opt.label}</BidiText>
                        </span>
                        {opt.description && (
                          <span className="text-[10px] text-slate-400 font-normal truncate">
                            <BidiText>{opt.description}</BidiText>
                          </span>
                        )}
                      </div>
                    </div>

                    <div className="flex items-center gap-2 shrink-0 ms-2">
                      {opt.badge && (
                        <Badge variant="outline" size="sm" className="font-normal text-[10px]">
                          {opt.badge}
                        </Badge>
                      )}
                      {isSelected && <Check className="size-4 text-teal-700 shrink-0" />}
                    </div>
                  </li>
                )
              })
            )}
          </ul>
        </div>
      )}
    </div>
  )
}
