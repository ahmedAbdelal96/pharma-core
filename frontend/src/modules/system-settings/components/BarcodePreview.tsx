import { BidiText, Card, CardContent, CardHeader, CardTitle } from '@/common/components'
import { Barcode, Info } from 'lucide-react'

interface BarcodePreviewProps {
  readonly pharmacyName?: string
  readonly pharmacyPhone?: string
}

export function BarcodePreview({ pharmacyName, pharmacyPhone }: BarcodePreviewProps) {
  const value = '6223001234567'
  const bars = Array.from(value).flatMap((digit, index) => {
    const width = Number(digit) % 3 === 0 ? 4 : 2
    return [{ width, dark: true }, { width: 2, dark: false }, { width: index % 2 === 0 ? 3 : 1, dark: true }]
  })
  let x = 12
  return (
    <Card className="border-slate-200 bg-white shadow-xs">
      <CardHeader className="bg-slate-50/75">
        <CardTitle className="flex items-center gap-2"><Barcode className="size-4 text-emerald-600" /> معاينة ليبل تجريبي</CardTitle>
      </CardHeader>
      <CardContent className="space-y-3">
        <div className="mx-auto w-full max-w-xs rounded-lg border border-dashed border-slate-300 bg-white p-4 text-center shadow-inner">
          {pharmacyName && <p className="truncate text-sm font-bold text-slate-900">{pharmacyName}</p>}
          {pharmacyPhone && <p className="mt-0.5 text-xs text-slate-600"><BidiText>{pharmacyPhone}</BidiText></p>}
          <p className="mt-3 text-xs font-semibold text-slate-800">باراسيتامول 500 مجم — عينة</p>
          <svg aria-label="باركود تجريبي" className="mx-auto mt-2 h-20 w-full" viewBox="0 0 180 80" role="img">
            {bars.map((bar, index) => {
              const currentX = x
              x += bar.width
              return bar.dark ? <rect key={index} x={currentX} y="4" width={bar.width} height="48" fill="currentColor" className="text-slate-950" /> : null
            })}
            <text x="90" y="70" textAnchor="middle" className="fill-slate-700 text-[9px]" direction="ltr">{value}</text>
          </svg>
          <p className="mt-1 text-[11px] text-slate-600">الصلاحية: 10/2027 · السعر: 15.00 ج.م</p>
        </div>
        <div className="flex items-start gap-2 rounded-lg border border-blue-200 bg-blue-50 p-3 text-xs text-blue-900">
          <Info className="mt-0.5 size-4 shrink-0 text-blue-600" />
          <p>دي معاينة لشكل الليبل فقط. نوع الباركود والمقاس الفعلي يحتاجان اختبارًا على الطابعة والورق المعتمدين.</p>
        </div>
      </CardContent>
    </Card>
  )
}
