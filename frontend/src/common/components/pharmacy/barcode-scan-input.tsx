import { useEffect, useRef, useState, type KeyboardEvent } from 'react'
import { ScanBarcode, Sparkles } from 'lucide-react'
import { Input } from '@/common/components/ui/input'
import { cn } from '@/common/utils/cn'

export interface BarcodeScanInputProps {
  readonly onScan: (barcode: string) => void
  readonly placeholder?: string
  readonly autoFocus?: boolean
  readonly hotkey?: string
  readonly className?: string
  readonly id?: string
}

/**
 * High-speed Barcode Scanner input for Pharmacy POS and Goods Receipt.
 * Features auto-focus, rapid keyboard wedge capture, and visual feedback upon scanning.
 * Uses centralized semantic design tokens.
 */
export function BarcodeScanInput({
  onScan,
  placeholder = 'امسح الباركود أو أدخل الكود يدوياً...',
  autoFocus = true,
  hotkey = 'F2',
  className,
  id,
}: BarcodeScanInputProps) {
  const [value, setValue] = useState('')
  const [scannedFeedback, setScannedFeedback] = useState(false)
  const inputRef = useRef<HTMLInputElement>(null)

  useEffect(() => {
    if (autoFocus) {
      inputRef.current?.focus()
    }

    const handleKeyDown = (e: globalThis.KeyboardEvent) => {
      if (e.key === hotkey) {
        const isFKey = /^F\d+$/.test(hotkey)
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
  }, [autoFocus, hotkey])

  const handleKeyDown = (e: KeyboardEvent<HTMLInputElement>) => {
    if (e.key === 'Enter' && value.trim()) {
      e.preventDefault()
      const scannedCode = value.trim()
      onScan(scannedCode)
      setValue('')

      // Trigger visual feedback flash
      setScannedFeedback(true)
      setTimeout(() => setScannedFeedback(false), 500)
    }
  }

  return (
    <div className={cn('relative w-full transition-all', className)}>
      <Input
        id={id}
        data-barcode-scan-clear="true"
        ref={inputRef}
        type="text"
        value={value}
        onChange={(e) => setValue(e.target.value)}
        onKeyDown={handleKeyDown}
        placeholder={placeholder}
        shortcut={hotkey}
        startIcon={
          scannedFeedback ? (
            <Sparkles className="size-4 text-success animate-pulse" />
          ) : (
            <ScanBarcode className="size-4 text-primary" />
          )
        }
        className={cn(
          'transition-all font-mono',
          scannedFeedback && 'border-success ring-2 ring-success/30 bg-success-muted/30'
        )}
      />
    </div>
  )
}
