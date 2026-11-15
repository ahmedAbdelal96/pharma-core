import { useEffect, useRef, type ChangeEvent } from 'react'
import { Search, X } from 'lucide-react'
import { Input } from '@/common/components/ui/input'
import { cn } from '@/common/utils/cn'

export interface SearchFieldProps {
  readonly value: string
  readonly onChange: (value: string) => void
  readonly placeholder?: string
  readonly shortcut?: string
  readonly className?: string
  readonly autoFocus?: boolean
}

/**
 * Fast Search Field with auto-focus, clear button, and global hotkey support (e.g. [F2]).
 */
export function SearchField({
  value,
  onChange,
  placeholder = 'ابحث بالاسم التجاري، المادة الفعالة، أو امسح الباركود...',
  shortcut = 'F2',
  className,
  autoFocus = false,
}: SearchFieldProps) {
  const inputRef = useRef<HTMLInputElement>(null)

  useEffect(() => {
    if (!shortcut) return

    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === shortcut) {
        e.preventDefault()
        inputRef.current?.focus()
        inputRef.current?.select()
      }
    }

    window.addEventListener('keydown', handleKeyDown)
    return () => window.removeEventListener('keydown', handleKeyDown)
  }, [shortcut])

  const handleClear = () => {
    onChange('')
    inputRef.current?.focus()
  }

  return (
    <div className={cn('relative w-full max-w-md', className)}>
      <Input
        ref={inputRef}
        type="search"
        value={value}
        onChange={(e: ChangeEvent<HTMLInputElement>) => onChange(e.target.value)}
        placeholder={placeholder}
        shortcut={value ? undefined : shortcut}
        autoFocus={autoFocus}
        startIcon={<Search className="size-4" />}
        endIcon={
          value ? (
            <button
              type="button"
              onClick={handleClear}
              className="pointer-events-auto rounded p-1 text-slate-400 hover:text-slate-600 hover:bg-slate-100 transition-colors"
              aria-label="مسح البحث"
            >
              <X className="size-3.5" />
            </button>
          ) : undefined
        }
      />
    </div>
  )
}
