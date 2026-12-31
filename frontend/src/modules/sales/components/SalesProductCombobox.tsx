import { useCallback, useEffect, useLayoutEffect, useRef, useState, type CSSProperties, type KeyboardEvent } from 'react'
import { createPortal } from 'react-dom'
import { Loader2, ScanBarcode, Tag, X } from 'lucide-react'
import { Badge, BidiText, MoneyDisplay } from '@/common/components'
import { cn } from '@/common/utils/cn'
import { salesApi } from '../services/sales.api'
import type { PosProductSearchResponse } from '../types/sales.types'
import { resolveEnterIntent } from '../utils/combobox-intent'

interface SalesProductComboboxProps {
  readonly storeLocationId: string
  readonly onSelectProduct: (item: PosProductSearchResponse) => void | boolean
  readonly onBarcodeSubmit: (value: string) => void | Promise<boolean>
  readonly busy?: boolean
  readonly error?: string | null
  readonly autoFocus?: boolean
  readonly disabled?: boolean
}

export function SalesProductCombobox({
  storeLocationId,
  onSelectProduct,
  onBarcodeSubmit,
  busy = false,
  error,
  autoFocus = true,
  disabled = false,
}: SalesProductComboboxProps) {
  const [query, setQuery] = useState('')
  const [isOpen, setIsOpen] = useState(false)
  const [isLoading, setIsLoading] = useState(false)
  const [items, setItems] = useState<readonly PosProductSearchResponse[]>([])
  const [highlightedIndex, setHighlightedIndex] = useState(-1)
  const [floatingStyle, setFloatingStyle] = useState<CSSProperties | null>(null)
  const [dropdownMaxHeight, setDropdownMaxHeight] = useState(320)

  const containerRef = useRef<HTMLDivElement>(null)
  const inputWrapperRef = useRef<HTMLDivElement>(null)
  const inputRef = useRef<HTMLInputElement>(null)
  const dropdownRef = useRef<HTMLDivElement>(null)
  const listRef = useRef<HTMLUListElement>(null)
  const searchRequestIdRef = useRef(0)
  const keyboardSelectionIntentRef = useRef(false)

  // Auto-focus on mount
  useEffect(() => {
    if (autoFocus) {
      inputRef.current?.focus()
    }
  }, [autoFocus])

  // F2 keyboard listener to return focus directly to the combobox input
  useEffect(() => {
    const handleGlobalKeyDown = (e: globalThis.KeyboardEvent) => {
      if (e.key === 'F2') {
        if (disabled || document.querySelector('[role="dialog"]')) return
        e.preventDefault()
        inputRef.current?.focus()
        inputRef.current?.select()
        setIsOpen(true)
      }
    }
    window.addEventListener('keydown', handleGlobalKeyDown)
    return () => window.removeEventListener('keydown', handleGlobalKeyDown)
  }, [disabled])

  // Close on click outside (check both input container and portaled dropdown)
  useEffect(() => {
    const handleClickOutside = (event: MouseEvent) => {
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
      return () => document.removeEventListener('mousedown', handleClickOutside)
    }
  }, [isOpen])

  // Debounced search when query changes
  useEffect(() => {
    const trimmed = query.trim()
    if (!trimmed || !storeLocationId) {
      setItems([])
      setIsLoading(false)
      setHighlightedIndex(-1)
      return
    }

    const requestId = ++searchRequestIdRef.current
    setIsLoading(true)

    const timer = setTimeout(async () => {
      try {
        const result = await salesApi.products({
          storeLocationId,
          search: trimmed,
          page: 1,
          pageSize: 15,
        })
        if (requestId === searchRequestIdRef.current) {
          setItems(result.items ?? [])
          setHighlightedIndex(result.items?.length > 0 ? 0 : -1)
          setIsLoading(false)
        }
      } catch {
        if (requestId === searchRequestIdRef.current) {
          setItems([])
          setIsLoading(false)
        }
      }
    }, 180)

    return () => clearTimeout(timer)
  }, [query, storeLocationId])

  // Scroll highlighted item into view
  useEffect(() => {
    if (isOpen && highlightedIndex >= 0 && listRef.current) {
      const activeItem = listRef.current.children[highlightedIndex] as HTMLElement | undefined
      activeItem?.scrollIntoView({ block: 'nearest' })
    }
  }, [highlightedIndex, isOpen])

  const selectItem = (item: PosProductSearchResponse) => {
    const accepted = onSelectProduct(item)
    if (accepted === false) return
    setQuery('')
    setItems([])
    setIsOpen(false)
    setHighlightedIndex(-1)
    window.setTimeout(() => {
      inputRef.current?.focus()
      inputRef.current?.select()
    }, 0)
  }

  const handleKeyDown = async (e: KeyboardEvent<HTMLInputElement>) => {
    if (e.key === 'ArrowDown') {
      e.preventDefault()
      keyboardSelectionIntentRef.current = true
      if (!isOpen && items.length > 0) {
        setIsOpen(true)
        return
      }
      if (items.length > 0) {
        setHighlightedIndex((prev) => (prev < items.length - 1 ? prev + 1 : 0))
      }
    } else if (e.key === 'ArrowUp') {
      e.preventDefault()
      keyboardSelectionIntentRef.current = true
      if (items.length > 0) {
        setHighlightedIndex((prev) => (prev > 0 ? prev - 1 : items.length - 1))
      }
    } else if (e.key === 'Enter') {
      e.preventDefault()
      const trimmed = query.trim()
      if (!trimmed) return

      const intent = resolveEnterIntent(
        trimmed,
        items.map((item) => ({ primaryIdentifier: item.product.primaryIdentifier })),
        highlightedIndex,
        keyboardSelectionIntentRef.current,
      )
      keyboardSelectionIntentRef.current = false
      if (intent.kind === 'select') {
        selectItem(items[intent.index])
        return
      }
      if (intent.kind === 'noop') return

      // Scanner input and unmatched identifiers go to the authoritative
      // server resolver; the input is retained when that resolver fails.
      setIsOpen(false)
      const success = await onBarcodeSubmit(intent.value)
      if (success !== false) {
        setQuery('')
        setItems([])
        setHighlightedIndex(-1)
      }
      window.setTimeout(() => {
        inputRef.current?.focus()
        inputRef.current?.select()
      }, 0)
    } else if (e.key === 'Escape') {
      if (isOpen) {
        e.preventDefault()
        setIsOpen(false)
      } else if (query) {
        setQuery('')
      }
    }
  }

  const showDropdown = isOpen && (isLoading || items.length > 0 || (query.trim().length > 0 && !isLoading))

  const updatePosition = useCallback(() => {
    const wrapper = inputWrapperRef.current
    if (!wrapper) return
    const rect = wrapper.getBoundingClientRect()
    const viewportWidth = window.innerWidth
    const viewportHeight = window.innerHeight
    const margin = 8
    const gap = 6
    const width = Math.min(rect.width, viewportWidth - margin * 2)
    const spaceBelow = viewportHeight - rect.bottom - margin - gap
    const spaceAbove = rect.top - margin - gap
    const openUpward = spaceBelow < 220 && spaceAbove > spaceBelow
    const nextMaxHeight = Math.max(160, Math.min(340, openUpward ? spaceAbove : spaceBelow))
    const left = Math.max(margin, Math.min(rect.left, viewportWidth - width - margin))

    setDropdownMaxHeight(nextMaxHeight)
    setFloatingStyle({
      position: 'fixed',
      left,
      width,
      zIndex: 120,
      ...(openUpward
        ? { bottom: viewportHeight - rect.top + gap }
        : { top: rect.bottom + gap }),
    })
  }, [])

  useLayoutEffect(() => {
    if (!showDropdown) {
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
  }, [showDropdown, updatePosition])

  return (
    <div ref={containerRef} className="relative w-full space-y-1.5" dir="rtl">
      <div ref={inputWrapperRef} className="relative flex items-center">
        <input
          ref={inputRef}
          type="text"
          data-barcode-scan-clear="true"
          value={query}
          onChange={(e) => {
            keyboardSelectionIntentRef.current = false
            setQuery(e.target.value)
            setIsOpen(true)
          }}
          onFocus={() => {
            if (query.trim() || items.length > 0) {
              setIsOpen(true)
            }
          }}
          onKeyDown={handleKeyDown}
          placeholder="ابحث باسم الصنف (عربي أو إنجليزي)، الباركود، أو امسح بالماسح مباشرة (F2 للتركيز)..."
          aria-label="بحث سريع بالباركود — كمبوكس الأصناف"
          disabled={busy || disabled}
          className={cn(
            'w-full h-11 ps-9 pe-9 rounded-xl border bg-white dark:bg-slate-900 text-sm font-semibold shadow-xs outline-none transition-all',
            'border-slate-200 dark:border-slate-700 text-slate-900 dark:text-slate-100',
            'focus:ring-2 focus:ring-primary/20 focus:border-primary',
            'placeholder:text-muted-foreground placeholder:font-normal',
            error && 'border-destructive focus:ring-destructive/20 focus:border-destructive'
          )}
        />

        {/* Start Icon: Barcode / Search Icon */}
        <div className="absolute start-3 pointer-events-none text-primary">
          <ScanBarcode className="size-4.5" />
        </div>

        {/* End Actions: Spinner or Clear Button */}
        <div className="absolute end-3 flex items-center gap-1">
          {isLoading || busy ? (
            <Loader2 className="size-4 animate-spin text-primary" />
          ) : query ? (
            <button
              type="button"
              onClick={() => {
                setQuery('')
                setItems([])
                setIsOpen(false)
                inputRef.current?.focus()
              }}
              className="p-1 rounded-md text-slate-400 hover:text-slate-600 dark:hover:text-slate-200 hover:bg-slate-100 dark:hover:bg-slate-800 transition-colors"
              aria-label="مسح البحث"
            >
              <X className="size-4" />
            </button>
          ) : null}
        </div>
      </div>

      {/* Helper text row */}
      <div className="flex min-h-5 items-center justify-between gap-3 text-xs">
        <span className="text-muted-foreground">
          اكتب للبحث بالقائمة، أو اختر بالأسهم و Enter، أو امسح الباركود من أي مكان في الشاشة وهيتضاف على طول
        </span>
        {busy && (
          <span className="inline-flex items-center gap-1 font-semibold text-primary">
            <Loader2 className="size-3.5 animate-spin" />
            جاري قراءة الصنف من الخادم...
          </span>
        )}
      </div>

      {/* Floating Combobox Results Dropdown (Portaled so it is never clipped) */}
      {showDropdown &&
        typeof document !== 'undefined' &&
        createPortal(
          <div
            ref={dropdownRef}
            dir="rtl"
            style={{
              ...(floatingStyle ?? { position: 'fixed', top: -9999, left: -9999, zIndex: 120 }),
              maxHeight: dropdownMaxHeight,
            }}
            className="rounded-2xl border border-slate-200/90 dark:border-slate-800 bg-white dark:bg-slate-900 shadow-2xl p-2 overflow-y-auto animate-in fade-in zoom-in-95"
          >
          {isLoading && items.length === 0 ? (
            <div className="flex items-center justify-center py-6 text-xs text-muted-foreground gap-2">
              <Loader2 className="size-4 animate-spin text-primary" />
              <span>جاري البحث في دليل المخزن...</span>
            </div>
          ) : items.length === 0 ? (
            <div className="py-6 text-center text-xs text-muted-foreground space-y-1">
              <p className="font-bold text-slate-700 dark:text-slate-300">
                لا توجد أصناف مطابقة للبحث "{query}"
              </p>
              <p className="text-[11px]">
                اضغط Enter لتجربة فحص الباركود مباشرة في الخادم، أو راجع دليل الأصناف.
              </p>
            </div>
          ) : (
            <ul ref={listRef} role="listbox" className="space-y-1 p-0.5">
              {items.map((item, index) => {
                const isHighlighted = index === highlightedIndex
                const isAvailable = item.stock.item.stockStatus.toUpperCase() === 'AVAILABLE'
                const primaryPrice = item.prices[0]

                return (
                  <li
                    key={item.product.id}
                    role="option"
                    aria-selected={isHighlighted}
                    onClick={() => selectItem(item)}
                    onMouseEnter={() => setHighlightedIndex(index)}
                    className={cn(
                      'flex items-center justify-between rounded-xl p-2.5 transition-colors cursor-pointer text-xs select-none gap-3 border',
                      isHighlighted
                        ? 'bg-primary/10 border-primary/20 text-slate-900 dark:text-slate-100'
                        : 'border-transparent hover:bg-slate-50 dark:hover:bg-slate-800/60'
                    )}
                  >
                    {/* Product Name, Code, and Stock Details */}
                    <div className="space-y-1 min-w-0 flex-1">
                      <div className="flex items-center gap-2">
                        <span className="font-extrabold text-sm text-slate-900 dark:text-slate-100 truncate">
                          {item.product.nameAr}
                        </span>
                        {item.product.nameEn && (
                          <span className="text-xs text-slate-400 font-mono truncate" dir="ltr">
                            {item.product.nameEn}
                          </span>
                        )}
                      </div>
                      <div className="flex flex-wrap items-center gap-2 text-[11px] text-muted-foreground">
                        {item.product.primaryIdentifier ? (
                          <span className="inline-flex items-center gap-1 rounded bg-slate-100 dark:bg-slate-800 px-1.5 py-0.5 font-mono font-semibold text-slate-700 dark:text-slate-300">
                            <Tag className="size-3 text-primary shrink-0" />
                            <BidiText>{item.product.primaryIdentifier}</BidiText>
                          </span>
                        ) : (
                          <span className="text-slate-400">بدون كود أو باركود</span>
                        )}
                        <span>·</span>
                        <span className="font-semibold text-slate-700 dark:text-slate-300">
                          الرصيد: {item.stock.item.quantityDisplay || item.stock.item.quantity || '0'}
                        </span>
                      </div>
                    </div>

                    {/* Prices and Status Badge */}
                    <div className="flex items-center gap-2 shrink-0">
                      {primaryPrice ? (
                        <div className="inline-flex items-center gap-1 rounded-lg border border-slate-200 dark:border-slate-700 bg-slate-50 dark:bg-slate-800/80 px-2 py-1 text-xs">
                          <span className="font-semibold text-slate-600 dark:text-slate-400">
                            {primaryPrice.unitNameAr}:
                          </span>
                          <span className="font-bold text-primary font-mono">
                            <MoneyDisplay
                              value={primaryPrice.priceText}
                              currency={primaryPrice.currency}
                              size="sm"
                            />
                          </span>
                        </div>
                      ) : (
                        <span className="text-[11px] font-bold text-destructive">بدون سعر معتمد</span>
                      )}

                      <Badge
                        variant={isAvailable ? 'success' : 'warning'}
                        className="text-[10px] px-1.5 py-0.5 font-bold"
                      >
                        {isAvailable ? 'جاهز للبيع' : 'غير متاح'}
                      </Badge>
                    </div>
                  </li>
                )
              })}
            </ul>
          )}
          </div>,
          document.body
        )}

      {/* Error Message */}
      {error && (
        <p className="text-xs font-semibold text-destructive animate-in fade-in" role="alert">
          {error}
        </p>
      )}
    </div>
  )
}
