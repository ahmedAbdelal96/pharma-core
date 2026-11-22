import { useState } from 'react'
import { BarcodeScanInput, BidiText, Card, CardContent, CardHeader, CardTitle } from '@/common/components'
import { ScanBarcode, Info } from 'lucide-react'

export function ScannerTestPanel() {
  const [value, setValue] = useState<string>()
  return <Card className="border-slate-200 bg-white shadow-xs"><CardHeader><CardTitle className="flex items-center gap-2"><ScanBarcode className="size-4 text-emerald-600" /> اختبار قارئ الباركود</CardTitle><p className="text-xs text-slate-500">وجّه المؤشر للحقل، امسح الكود، أو اكتبه يدويًا ثم اضغط Enter.</p></CardHeader><CardContent className="space-y-4"><BarcodeScanInput id="scanner-test" onScan={setValue} /><div className="flex items-start gap-2 rounded-lg border border-blue-200 bg-blue-50 p-3 text-xs text-blue-900"><Info className="mt-0.5 size-4 shrink-0" /><span>الاختبار يعرض القيمة اللي وصلت مع Enter فقط؛ مش بيحدد نوع القارئ ولا يثبت صلاحية الباركود.</span></div>{value ? <div className="rounded-xl border border-emerald-200 bg-emerald-50 p-4"><p className="text-xs font-semibold text-emerald-800">آخر قيمة مستلمة</p><p className="mt-2 break-all font-mono text-lg text-slate-950" dir="ltr"><BidiText>{value}</BidiText></p><p className="mt-1 text-xs text-emerald-800">عدد الحروف: {value.length}</p></div> : <p className="rounded-lg border border-dashed border-slate-300 p-4 text-center text-xs text-slate-500">مفيش قراءة مستلمة لسه.</p>}</CardContent></Card>
}
