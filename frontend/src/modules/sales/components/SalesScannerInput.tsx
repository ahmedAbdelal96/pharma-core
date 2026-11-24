import { useEffect, useRef, useState } from 'react'
import { Loader2, ScanBarcode, X } from 'lucide-react'
import { Button, Input } from '@/common/components'

interface SalesScannerInputProps {
  readonly onSubmit: (value: string) => void | Promise<boolean>
  readonly busy?: boolean
  readonly error?: string | null
  readonly autoFocus?: boolean
}

export function SalesScannerInput({ onSubmit, busy = false, error, autoFocus = true }: SalesScannerInputProps) {
  const [value, setValue] = useState('')
  const inputRef = useRef<HTMLInputElement>(null)

  useEffect(() => { if (autoFocus) inputRef.current?.focus() }, [autoFocus])

  const submit = async () => {
    const normalized = value.trim()
    if (!normalized || busy) return
    const result = await onSubmit(normalized)
    if (result !== false) setValue('')
    inputRef.current?.focus()
  }

  return (
    <div className="space-y-1.5">
      <div className="flex items-center gap-2">
        <Input ref={inputRef} value={value} onChange={(event) => setValue(event.target.value)} onKeyDown={(event) => { if (event.key === 'Enter') { event.preventDefault(); void submit() } }} placeholder="امسح الباركود أو اكتب كود الصنف ثم Enter" aria-label="بحث سريع بالباركود" disabled={busy} startIcon={<ScanBarcode className="size-4" />} />
        {value && <Button type="button" variant="ghost" size="sm" className="size-9 shrink-0 p-0" onClick={() => { setValue(''); inputRef.current?.focus() }} aria-label="مسح البحث"><X className="size-4" /></Button>}
      </div>
      <div className="flex min-h-5 items-center justify-between gap-3 text-xs">
        <span className="text-muted-foreground">Enter لإضافة الصنف — F2 للرجوع للماسح</span>
        {busy && <span className="inline-flex items-center gap-1 text-primary"><Loader2 className="size-3.5 animate-spin" />جاري البحث...</span>}
      </div>
      {error && <p className="text-xs font-semibold text-destructive" role="alert">{error}</p>}
    </div>
  )
}
