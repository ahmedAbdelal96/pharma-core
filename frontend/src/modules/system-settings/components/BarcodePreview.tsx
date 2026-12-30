import { useMemo } from 'react'
import { BidiText, Card, CardContent, CardHeader, CardTitle } from '@/common/components'
import { Barcode, Info } from 'lucide-react'
import { normalizeBarcodeLabelLayout, type BarcodeLabelLayout } from '@/common/printing/barcode-label'
import { buildBarcodeLabelMarkup, DEMO_BARCODE_SYMBOLOGY, DEMO_BARCODE_VALUE } from './print-markup'

interface BarcodePreviewProps {
  readonly pharmacyName?: string
  readonly pharmacyPhone?: string
  readonly layout?: BarcodeLabelLayout
  readonly onPrint?: () => void
}

export function BarcodePreview({ pharmacyName, pharmacyPhone, layout, onPrint }: BarcodePreviewProps) {
  const normalized = normalizeBarcodeLabelLayout(layout)
  const markup = useMemo(
    () => buildBarcodeLabelMarkup(pharmacyName, pharmacyPhone, DEMO_BARCODE_VALUE, layout),
    [pharmacyName, pharmacyPhone, layout],
  )
  return (
    <Card className="border-slate-200 bg-white shadow-xs">
      <CardHeader className="bg-slate-50/75">
        <CardTitle className="flex items-center gap-2"><Barcode className="size-4 text-emerald-600" /> معاينة الليبل</CardTitle>
      </CardHeader>
      <CardContent className="space-y-3">
        <div className="overflow-x-auto rounded-lg border border-dashed border-slate-300 bg-slate-50 p-4">
          <div
            className="mx-auto w-fit bg-white shadow-sm"
            style={{ width: `${normalized.widthMm}mm`, minHeight: `${normalized.heightMm}mm` }}
            // Same escaped markup that test print and queue labels use.
            dangerouslySetInnerHTML={{ __html: markup }}
          />
        </div>
        <p className="text-center text-[11px] text-slate-600">
          المقاس الحالي: <BidiText>{normalized.widthMm}×{normalized.heightMm} مم</BidiText>
          {' · '}نوع الباركود التجريبي: <BidiText>{DEMO_BARCODE_SYMBOLOGY}</BidiText>
          {' · '}القيمة: <BidiText>{DEMO_BARCODE_VALUE}</BidiText>
        </p>
        <div className="flex items-start gap-2 rounded-lg border border-blue-200 bg-blue-50 p-3 text-xs text-blue-900">
          <Info className="mt-0.5 size-4 shrink-0 text-blue-600" />
          <p>العينة بنفس تسطيرة الحفظ والطباعة. كود المورد وكود الصنف أرقام مرجعية، والباركود هو الخطوط اللي القارئ بيقراها. المقاس الفعلي للرول يتأكد بطباعة عينة على XP-235B.</p>
        </div>
        {onPrint && <button type="button" onClick={onPrint} className="sr-only">طلب طباعة الليبل</button>}
      </CardContent>
    </Card>
  )
}
