import { useEffect, useState } from 'react'
import { ApiError } from '@/common/api/api-error'
import { Alert, AlertDescription, AlertTitle, Button, FormActions, FormField, FormSection, Input, Textarea } from '@/common/components'
import type { BarcodeLabelConfig, PharmacyProfile, ReceiptPrintConfig } from '../types/system-settings.types'
import { useUpdateBarcodeLabelConfig, useUpdatePharmacyProfile, useUpdateReceiptPrintConfig } from '../hooks/use-system-settings'
import { Building2, CheckCircle2, FileText, Info, Phone, Printer } from 'lucide-react'
import { BarcodePreview } from './BarcodePreview'

function mutationMessage(error: unknown) {
  if (error instanceof ApiError && error.status === 409) return 'البيانات اتغيرت من جهاز تاني. أعد تحميل الصفحة قبل الحفظ.'
  if (error instanceof ApiError && error.status === 403) return 'مش معاك صلاحية تعديل الإعدادات دي.'
  return error ? 'حصلت مشكلة أثناء الحفظ. راجع البيانات وحاول تاني.' : undefined
}

export function PharmacyProfileForm({ data, canEdit }: { readonly data?: PharmacyProfile; readonly canEdit: boolean }) {
  const mutation = useUpdatePharmacyProfile()
  const [form, setForm] = useState({ nameAr: '', nameEn: '', ownerName: '', managerName: '', phone: '', address: '' })
  const [saved, setSaved] = useState(false)
  useEffect(() => setForm({ nameAr: data?.nameAr ?? '', nameEn: data?.nameEn ?? '', ownerName: data?.ownerName ?? '', managerName: data?.managerName ?? '', phone: data?.phone ?? '', address: data?.address ?? '' }), [data])
  const set = (key: keyof typeof form, value: string) => { setSaved(false); setForm((current) => ({ ...current, [key]: value })) }
  return (
    <form onSubmit={(event) => { event.preventDefault(); setSaved(false); mutation.mutate({ ...form, concurrencyToken: data?.concurrencyToken }, { onSuccess: () => setSaved(true) }) }} className="space-y-4">
      <FormSection title="بيانات الصيدلية" description="البيانات الأساسية اللي بتظهر في تشغيل المنظومة والطباعة." icon={<Building2 className="size-4" />}>
        <div className="grid gap-4 md:grid-cols-2">
          <FormField label="اسم الصيدلية بالعربي" required><Input value={form.nameAr} maxLength={200} onChange={(event) => set('nameAr', event.target.value)} disabled={!canEdit || mutation.isPending} /></FormField>
          <FormField label="اسم الصيدلية بالإنجليزي" hint="اختياري"><Input value={form.nameEn} maxLength={200} dir="ltr" onChange={(event) => set('nameEn', event.target.value)} disabled={!canEdit || mutation.isPending} /></FormField>
          <FormField label="اسم المالك"><Input value={form.ownerName} maxLength={200} onChange={(event) => set('ownerName', event.target.value)} disabled={!canEdit || mutation.isPending} /></FormField>
          <FormField label="اسم المدير / الصيدلي المسؤول"><Input value={form.managerName} maxLength={200} onChange={(event) => set('managerName', event.target.value)} disabled={!canEdit || mutation.isPending} /></FormField>
          <FormField label="رقم التليفون"><Input value={form.phone} maxLength={50} type="tel" dir="ltr" onChange={(event) => set('phone', event.target.value)} disabled={!canEdit || mutation.isPending} /></FormField>
          <FormField label="العنوان"><Textarea value={form.address} maxLength={500} onChange={(event) => set('address', event.target.value)} disabled={!canEdit || mutation.isPending} /></FormField>
        </div>
      </FormSection>
      {mutation.error && <Alert variant="destructive"><AlertTitle>تعذر حفظ بيانات الصيدلية</AlertTitle><AlertDescription>{mutationMessage(mutation.error)}</AlertDescription></Alert>}
      {saved && <Alert variant="success"><CheckCircle2 className="me-2 inline size-4" />تم حفظ بيانات الصيدلية.</Alert>}
      <FormActions submitLabel="حفظ البيانات" isSubmitting={mutation.isPending} sticky />
    </form>
  )
}

export function ReceiptPrintForm({ data, canEdit }: { readonly data?: ReceiptPrintConfig; readonly canEdit: boolean }) {
  const mutation = useUpdateReceiptPrintConfig()
  const [form, setForm] = useState({ receiptPharmacyName: '', receiptPharmacyPhone: '', headerText: '', footerText: '', copiesPerTransaction: 1 })
  const [preview, setPreview] = useState(false)
  const [printRequested, setPrintRequested] = useState(false)
  useEffect(() => setForm({ receiptPharmacyName: data?.receiptPharmacyName ?? '', receiptPharmacyPhone: data?.receiptPharmacyPhone ?? '', headerText: data?.headerText ?? '', footerText: data?.footerText ?? '', copiesPerTransaction: data?.copiesPerTransaction ?? 1 }), [data])
  const set = (key: keyof typeof form, value: string | number) => setForm((current) => ({ ...current, [key]: value }))
  const doPrint = () => { setPrintRequested(true); window.print() }
  return (
    <>
      <form onSubmit={(event) => { event.preventDefault(); mutation.mutate({ ...form, concurrencyToken: data?.concurrencyToken }) }} className="space-y-4">
        <FormSection title="محتوى الفاتورة" description="النصوص اللي بتظهر في معاينة الفاتورة التجريبية." icon={<FileText className="size-4" />}>
          <div className="grid gap-4 md:grid-cols-2">
            <FormField label="اسم الصيدلية على الفاتورة"><Input value={form.receiptPharmacyName} maxLength={200} onChange={(event) => set('receiptPharmacyName', event.target.value)} disabled={!canEdit || mutation.isPending} /></FormField>
            <FormField label="تليفون الصيدلية على الفاتورة"><Input value={form.receiptPharmacyPhone} maxLength={50} dir="ltr" onChange={(event) => set('receiptPharmacyPhone', event.target.value)} disabled={!canEdit || mutation.isPending} /></FormField>
            <FormField label="رأس الفاتورة"><Textarea value={form.headerText} maxLength={200} onChange={(event) => set('headerText', event.target.value)} disabled={!canEdit || mutation.isPending} /></FormField>
            <FormField label="ذيل الفاتورة"><Textarea value={form.footerText} maxLength={200} onChange={(event) => set('footerText', event.target.value)} disabled={!canEdit || mutation.isPending} /></FormField>
          </div>
        </FormSection>
        <FormSection title="خيارات الطباعة" description="إعدادات آمنة للمتصفح؛ اختيار الطابعة يتم من مربع الطباعة." icon={<Printer className="size-4" />}>
          <FormField label="عدد نسخ الفاتورة" hint="من 1 إلى 5 نسخ"><Input type="number" min={1} max={5} value={form.copiesPerTransaction} onChange={(event) => set('copiesPerTransaction', Number(event.target.value))} disabled={!canEdit || mutation.isPending} /></FormField>
          <div className="flex flex-wrap gap-2"><Button type="button" variant="outline" onClick={() => setPreview(true)}><FileText className="size-4" />معاينة الفاتورة</Button><Button type="button" variant="secondary" onClick={doPrint}><Printer className="size-4" />طلب طباعة تجريبية</Button></div>
          <div className="flex items-start gap-2 rounded-lg border border-slate-200 bg-slate-50 p-3 text-xs text-slate-700"><Info className="mt-0.5 size-4 shrink-0 text-blue-600" /><span>المتصفح يفتح مربع الطباعة فقط. نجاح فتح المربع لا يثبت إن الطابعة طبعت فعليًا.</span></div>
        </FormSection>
        {mutation.error && <Alert variant="destructive"><AlertTitle>تعذر حفظ إعدادات الطباعة</AlertTitle><AlertDescription>{mutationMessage(mutation.error)}</AlertDescription></Alert>}
        {printRequested && <Alert variant="info">تم طلب مربع الطباعة من المتصفح.</Alert>}
        <FormActions submitLabel="حفظ إعدادات الطباعة" isSubmitting={mutation.isPending} sticky />
      </form>
      {preview && <ReceiptPreview form={form} onClose={() => setPreview(false)} onPrint={doPrint} />}
    </>
  )
}

function ReceiptPreview({ form, onClose, onPrint }: { readonly form: { receiptPharmacyName: string; receiptPharmacyPhone: string; headerText: string; footerText: string; copiesPerTransaction: number }; readonly onClose: () => void; readonly onPrint: () => void }) {
  return <div className="fixed inset-0 z-50 flex items-center justify-center bg-slate-950/60 p-4" role="dialog" aria-modal="true"><div className="w-full max-w-md rounded-2xl bg-white p-6 shadow-2xl" dir="rtl"><div className="flex items-center justify-between border-b pb-3"><h2 className="font-bold">معاينة فاتورة تجريبية</h2><Button type="button" variant="ghost" size="sm" onClick={onClose}>إغلاق</Button></div><div className="mx-auto my-5 max-w-xs border border-dashed border-slate-300 p-5 text-center text-sm"><p className="font-bold">{form.receiptPharmacyName || 'اسم الصيدلية'}</p><p className="text-xs text-slate-600">{form.receiptPharmacyPhone || 'رقم التليفون'}</p><p className="my-4 border-y border-dashed py-3 text-xs">{form.headerText || 'أهلاً وسهلاً بكم'}<br />عينة فاتورة — ليست عملية بيع حقيقية<br />{form.footerText || 'شكراً لزيارتكم'}</p><p className="text-[11px] text-slate-500">عدد النسخ عند الحفظ: {form.copiesPerTransaction}</p></div><div className="flex justify-end gap-2"><Button type="button" variant="outline" onClick={onClose}>إلغاء</Button><Button type="button" onClick={onPrint}><Printer className="size-4" />طلب الطباعة</Button></div></div></div>
}

export function BarcodeLabelForm({ data, canEdit }: { readonly data?: BarcodeLabelConfig; readonly canEdit: boolean }) {
  const mutation = useUpdateBarcodeLabelConfig()
  const [form, setForm] = useState({ labelPharmacyName: '', labelPharmacyPhone: '' })
  const [printRequested, setPrintRequested] = useState(false)
  useEffect(() => setForm({ labelPharmacyName: data?.labelPharmacyName ?? '', labelPharmacyPhone: data?.labelPharmacyPhone ?? '' }), [data])
  const set = (key: keyof typeof form, value: string) => setForm((current) => ({ ...current, [key]: value }))
  return <form onSubmit={(event) => { event.preventDefault(); mutation.mutate({ ...form, concurrencyToken: data?.concurrencyToken }) }} className="grid gap-4 xl:grid-cols-[minmax(0,0.9fr)_minmax(0,1.1fr)]"><div className="space-y-4"><FormSection title="بيانات الليبل" description="بيانات الصيدلية المسموح بعرضها على الليبل." icon={<BarcodePreviewIcon />}><FormField label="اسم الصيدلية على الليبل"><Input value={form.labelPharmacyName} maxLength={200} onChange={(event) => set('labelPharmacyName', event.target.value)} disabled={!canEdit || mutation.isPending} /></FormField><FormField label="تليفون الصيدلية على الليبل"><Input value={form.labelPharmacyPhone} maxLength={50} dir="ltr" onChange={(event) => set('labelPharmacyPhone', event.target.value)} disabled={!canEdit || mutation.isPending} /></FormField><div className="flex flex-wrap gap-2"><Button type="button" variant="secondary" onClick={() => { setPrintRequested(true); window.print() }}><Printer className="size-4" />طلب طباعة الليبل</Button></div></FormSection>{mutation.error && <Alert variant="destructive"><AlertTitle>تعذر حفظ إعدادات الليبل</AlertTitle><AlertDescription>{mutationMessage(mutation.error)}</AlertDescription></Alert>}{printRequested && <Alert variant="info">تم طلب مربع طباعة الليبل من المتصفح.</Alert>}<FormActions submitLabel="حفظ إعدادات الليبل" isSubmitting={mutation.isPending} sticky /></div><BarcodePreview pharmacyName={form.labelPharmacyName} pharmacyPhone={form.labelPharmacyPhone} /></form>
}

function BarcodePreviewIcon() { return <Phone className="size-4" /> }
