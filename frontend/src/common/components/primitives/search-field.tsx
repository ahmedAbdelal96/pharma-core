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
  readonly id?: string
}

/**
 * Fast Search Field with auto-focus, clear button, and global hotkey support (e.g. [F2]).
 * Avoids shortcut conflict when typing in editable inputs.
 */
export function SearchField({
  value,
  onChange,
  placeholder = 'ابحث بالاسم التجاري، المادة الفعالة، أو امسح الباركود...',
  shortcut = 'F2',
  className,
  autoFocus = false,
  id,
}: SearchFieldProps) {
  const inputRef = useRef<HTMLInputElement>(null)

  useEffect(() => {
    if (!shortcut) return

    const handleKeyDown = (e: KeyboardEvent) => {
      // If pressing a function key or shortcut
      if (e.key === shortcut) {
        // Prevent default only if not currently focused inside another input/textarea unless it's an F-key
        const isFKey = /^F\d+$/.test(shortcut)
        const isEditing =
          document.activeElement instanceof HTMLInputElement ||
          document.activeElement instanceof HTMLTextAreaElement

        if (isFKey || !isEditing) {
          e.preventDefault()
          inputRef.current?.focus()
          inputRef.current?.select()
        }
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
        id={id}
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
              className="pointer-events-auto rounded p-1 text-muted-foreground hover:text-foreground hover:bg-muted transition-colors"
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
