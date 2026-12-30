export interface PrintDocumentOptions {
  readonly title: string
  readonly content: string
  readonly direction?: 'rtl' | 'ltr'
  readonly pageSize?: string
  readonly pageMargin?: string
}

const baseStyles = `
  :root { color-scheme: light; }
  * { box-sizing: border-box; }
  html, body { margin: 0; padding: 0; background: #fff; }
  body { color: #0f172a; font-family: Arial, Tahoma, sans-serif; }
  .print-document { width: 100%; margin: 0 auto; }
  .print-rtl { direction: rtl; text-align: right; }
  .print-ltr { direction: ltr; unicode-bidi: isolate; }
  .print-receipt { max-width: 80mm; margin: 0 auto; text-align: center; font-size: 12px; }
  .print-receipt__title { margin: 0 0 4px; font-size: 18px; font-weight: 700; }
  .print-receipt__phone { margin: 0; direction: ltr; unicode-bidi: isolate; }
  .print-receipt__rule { margin: 12px 0; border: 0; border-top: 1px dashed #64748b; }
  .print-receipt__sample { margin: 0; white-space: pre-line; line-height: 1.7; }
  .print-receipt__meta { margin: 12px 0 0; color: #475569; font-size: 10px; }
  .print-label { max-width: 58mm; margin: 0 auto; text-align: center; font-size: 10px; }
  .print-label__title { margin: 0 0 2px; font-size: 13px; font-weight: 700; }
  .print-label__phone { margin: 0; direction: ltr; unicode-bidi: isolate; }
  .print-label__product { margin: 8px 0 4px; font-weight: 700; }
  .print-label__barcode { display: block; width: 100%; height: auto; }
  .print-label__meta { margin: 4px 0 0; color: #334155; }
  @page { margin: 8mm; size: auto; }
  @media print { body { print-color-adjust: exact; -webkit-print-color-adjust: exact; } }
`

export function openPrintDocument({ title, content, direction = 'rtl', pageSize = 'auto', pageMargin }: PrintDocumentOptions): Window | null {
  const iframe = document.createElement('iframe')
  iframe.title = title
  iframe.dataset.printDocument = 'true'
  iframe.style.position = 'fixed'
  iframe.style.inset = '0'
  iframe.style.width = '100vw'
  iframe.style.height = '100vh'
  iframe.style.border = '0'
  iframe.style.opacity = '0'
  iframe.style.zIndex = '-1'
  iframe.style.pointerEvents = 'none'
  document.body.appendChild(iframe)

  const printDocument = iframe.contentDocument
  const printWindow = iframe.contentWindow
  if (!printDocument || !printWindow) {
    iframe.remove()
    return null
  }

  const safeTitle = escapeHtml(title)
  printDocument.open()
  printDocument.write(`<!doctype html><html lang="ar" dir="${direction}"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>${safeTitle}</title><style>${baseStyles}@page { size: ${pageSize};${pageMargin ? ` margin: ${pageMargin};` : ''} }</style></head><body><main class="print-document">${content}</main></body></html>`)
  printDocument.close()
  const print = () => {
    printWindow.focus()
    printWindow.print()
    window.setTimeout(() => iframe.remove(), 1000)
  }
  if (printDocument.readyState === 'complete') window.requestAnimationFrame(print)
  else iframe.addEventListener('load', print, { once: true })
  return printWindow
}

export function escapeHtml(value: string): string {
  return value.replace(/[&<>"']/g, (character) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[character]!)
}

export function escapeHtmlWithBreaks(value: string): string {
  return escapeHtml(value).replace(/\r?\n/g, '<br>')
}
