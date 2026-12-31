import { useEffect, useRef, useState } from 'react'
import { ChevronDown, Download, FileSpreadsheet, FileText, Printer } from 'lucide-react'
import { Button } from '@/common/components'
import { useCurrentUser } from '@/modules/identity'

export function ReportOutputMenu({ onCsv, onExcel, onPdf, onPrint, disabled = false, sensitive = false }: { onCsv?: () => void; onExcel?: () => void; onPdf?: () => void; onPrint?: () => void; disabled?: boolean; sensitive?: boolean }) {
  const permissions = useCurrentUser().data?.permissions ?? []
  const canOutput = permissions.includes('reports.export.standard') && (!sensitive || permissions.includes('reports.export.sensitive'))
  const [open, setOpen] = useState(false)
  const ref = useRef<HTMLDivElement>(null)
  useEffect(() => {
    if (!open) return
    const close = (event: MouseEvent) => { if (!ref.current?.contains(event.target as Node)) setOpen(false) }
    const escape = (event: KeyboardEvent) => { if (event.key === 'Escape') setOpen(false) }
    document.addEventListener('mousedown', close); document.addEventListener('keydown', escape)
    return () => { document.removeEventListener('mousedown', close); document.removeEventListener('keydown', escape) }
  }, [open])
  const action = (run?: () => void) => () => { setOpen(false); run?.() }
  if (!canOutput) return null
  return <div ref={ref} className="relative print:hidden">
    <Button type="button" variant="outline" size="sm" aria-expanded={open} aria-haspopup="menu" onClick={() => setOpen(value => !value)} disabled={disabled}><Download className="me-2 size-4"/>طباعة وتصدير<ChevronDown className="ms-2 size-3.5"/></Button>
    {open && <div role="menu" aria-label="مخرجات التقرير" className="absolute end-0 top-full z-40 mt-1 grid min-w-48 gap-1 rounded-md border border-border bg-card p-1.5 shadow-md">
      {onCsv && <Button role="menuitem" type="button" variant="ghost" size="sm" className="justify-start" onClick={action(onCsv)}><Download className="me-2 size-4"/>تصدير CSV</Button>}
      {onExcel && <Button role="menuitem" type="button" variant="ghost" size="sm" className="justify-start" onClick={action(onExcel)}><FileSpreadsheet className="me-2 size-4"/>تصدير Excel</Button>}
      {onPdf && <Button role="menuitem" type="button" variant="ghost" size="sm" className="justify-start" onClick={action(onPdf)}><FileText className="me-2 size-4"/>تصدير PDF</Button>}
      {onPrint && <Button role="menuitem" type="button" variant="ghost" size="sm" className="justify-start" onClick={action(onPrint)}><Printer className="me-2 size-4"/>طباعة التقرير كاملًا</Button>}
    </div>}
  </div>
}
