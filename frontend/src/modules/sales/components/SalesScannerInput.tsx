import { useEffect, useRef, useState } from 'react'
import { Loader2, ScanBarcode, X } from 'lucide-react'
import { Button, Input } from '@/common/components'

interface SalesScannerInputProps {
  readonly onSubmit: (value: string) => void | Promise<boolean>
  readonly busy?: boolean
  readonly error?: string | null
  readonly autoFocus?: boolean
  readonly disabled?: boolean
}

export function SalesScannerInput({
  onSubmit,
  busy = false,
  error,
  autoFocus = true,
  disabled = false,
}: SalesScannerInputProps) {
  const [value, setValue] = useState('')
  const inputRef = useRef<HTMLInputElement>(null)

  useEffect(() => {
    if (autoFocus) {
      inputRef.current?.focus()
    }
  }, [autoFocus])

  // F2 keyboard listener to return focus directly to the scanner input
  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key === 'F2') {
        if (disabled || document.querySelector('[role="dialog"]')) return
        e.preventDefault()
        inputRef.current?.focus()
        inputRef.current?.select()
      }
    }
    window.addEventListener('keydown', handleKeyDown)
    return () => window.removeEventListener('keydown', handleKeyDown)
  }, [disabled])

  const submit = async () => {
    const normalized = value.trim()
    if (!normalized || busy) return
    const result = await onSubmit(normalized)
    if (result !== false) {
      setValue('')
    }
    inputRef.current?.focus()
    inputRef.current?.select()
  }

  return (
    <div className="space-y-1.5" dir="rtl">
      <div className="flex items-center gap-2">
        <Input
          ref={inputRef}
          value={value}
          onChange={(event) => setValue(event.target.value)}
          onKeyDown={(event) => {
            if (event.key === 'Enter') {
              event.preventDefault()
              void submit()
            }
          }}
          placeholder="امسح الباركود أو اكتب كود الصنف ثم اضغط Enter (أو F2 للتركيز)"
          aria-label="بحث سريع بالباركود"
          disabled={busy || disabled}
          startIcon={<ScanBarcode className="size-4 text-primary" />}
        />
        {value && (
          <Button
            type="button"
            variant="ghost"
            size="sm"
            className="size-9 shrink-0 p-0"
            onClick={() => {
              setValue('')
              inputRef.current?.focus()
            }}
            aria-label="مسح البحث"
          >
            <X className="size-4" />
          </Button>
        )}
      </div>
      <div className="flex min-h-5 items-center justify-between gap-3 text-xs">
        <span className="text-muted-foreground">Enter لإضافة الصنف — F2 للرجوع للماسح</span>
        {busy && (
          <span className="inline-flex items-center gap-1 font-semibold text-primary">
            <Loader2 className="size-3.5 animate-spin" />
            جاري قراءة الصنف...
          </span>
        )}
      </div>
      {error && (
        <p className="text-xs font-semibold text-destructive" role="alert">
          {error}
        </p>
      )}
    </div>
  )
}
