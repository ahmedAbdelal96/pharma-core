import { useEffect, useState } from 'react'
import { BidiText, Card, CardContent, CardHeader, CardTitle } from '@/common/components'
import { Barcode, Info } from 'lucide-react'
import { buildBarcodeLabelMarkup, DEMO_BARCODE_SYMBOLOGY, DEMO_BARCODE_VALUE } from './print-markup'

interface BarcodePreviewProps {
  readonly pharmacyName?: string
  readonly pharmacyPhone?: string
  readonly onPrint?: () => void
}

export function BarcodePreview({ pharmacyName, pharmacyPhone, onPrint }: BarcodePreviewProps) {
  const [markup, setMarkup] = useState('')
  const [error, setError] = useState<string>()

  useEffect(() => {
    try {
      setMarkup(buildBarcodeLabelMarkup(pharmacyName, pharmacyPhone))
      setError(undefined)
    } catch (renderError) {
      setMarkup('')
      setError(renderError instanceof Error ? renderError.message : 'تعذرت معاينة الباركود التجريبية.')
    }
  }, [pharmacyName, pharmacyPhone])

  return (
    <Card className="border-slate-200 bg-white shadow-xs">
      <CardHeader className="bg-slate-50/75">
        <CardTitle className="flex items-center gap-2"><Barcode className="size-4 text-emerald-600" /> معاينة ليبل تجريبي</CardTitle>
      </CardHeader>
      <CardContent className="space-y-3">
        {error ? <p role="alert" className="rounded-lg border border-rose-200 bg-rose-50 p-3 text-xs text-rose-800">{error}</p> : <div className="mx-auto w-full max-w-xs rounded-lg border border-dashed border-slate-300 bg-white p-4 text-center shadow-inner" dangerouslySetInnerHTML={{ __html: markup }} />}
        <p className="text-center text-[11px] text-slate-600">نوع العرض التجريبي: <BidiText>{DEMO_BARCODE_SYMBOLOGY}</BidiText> · القيمة: <BidiText>{DEMO_BARCODE_VALUE}</BidiText></p>
        {pharmacyPhone && <p className="text-center text-xs text-slate-600"><BidiText>{pharmacyPhone}</BidiText></p>}
        <div className="flex items-start gap-2 rounded-lg border border-blue-200 bg-blue-50 p-3 text-xs text-blue-900">
          <Info className="mt-0.5 size-4 shrink-0 text-blue-600" />
          <p>دي معاينة CODE128 حقيقية بقيمة تجريبية، وليست فكًّا لقيمة <BidiText>bar_type</BidiText> القديمة. المقاس والطباعة الفعلية يحتاجان اختبارًا على الطابعة والورق المعتمدين.</p>
        </div>
        {onPrint && <button type="button" onClick={onPrint} className="sr-only">طلب طباعة الليبل</button>}
      </CardContent>
    </Card>
  )
}
