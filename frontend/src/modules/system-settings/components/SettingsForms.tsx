import { useEffect, useState } from 'react'
import { ApiError } from '@/common/api/api-error'
import { Alert, AlertDescription, AlertTitle, Button, Dialog, DialogContent, DialogFooter, DialogHeader, DialogTitle, FormActions, FormField, FormSection, Input, Textarea } from '@/common/components'
import type { BarcodeLabelConfig, PharmacyProfile, ReceiptPrintConfig } from '../types/system-settings.types'
import { useUpdateBarcodeLabelConfig, useUpdatePharmacyProfile, useUpdateReceiptPrintConfig } from '../hooks/use-system-settings'
import { Building2, CheckCircle2, FileText, Info, Phone, Printer } from 'lucide-react'
import { BarcodePreview } from './BarcodePreview'
import { openPrintDocument } from '@/common/printing/print-document'
import { buildBarcodeLabelMarkup, buildReceiptMarkup } from './print-markup'

function mutationMessage(error: unknown) {
  if (error instanceof ApiError && error.status === 409) return 'البيانات اتغيرت من جهاز تاني. أعد تحميل الصفحة قبل الحفظ.'
  if (error instanceof ApiError && error.status === 403) return 'مش معاك صلاحية تعديل الإعدادات دي.'
  return error ? 'حصلت مشكلة أثناء الحفظ. راجع البيانات وحاول تاني.' : undefined
}

export function PharmacyProfileForm({ data, canEdit, onDirtyChange }: { readonly data?: PharmacyProfile; readonly canEdit: boolean; readonly onDirtyChange?: (dirty: boolean) => void }) {
  const mutation = useUpdatePharmacyProfile()
  const [form, setForm] = useState({ nameAr: '', nameEn: '', ownerName: '', managerName: '', phone: '', address: '' })
  const [saved, setSaved] = useState(false)
  const [dirty, setDirty] = useState(false)
  useEffect(() => { if (!dirty) setForm({ nameAr: data?.nameAr ?? '', nameEn: data?.nameEn ?? '', ownerName: data?.ownerName ?? '', managerName: data?.managerName ?? '', phone: data?.phone ?? '', address: data?.address ?? '' }) }, [data, dirty])
  useEffect(() => onDirtyChange?.(dirty), [dirty, onDirtyChange])
  const set = (key: keyof typeof form, value: string) => { setSaved(false); setDirty(true); setForm((current) => ({ ...current, [key]: value })) }
  return (
    <form onSubmit={(event) => { event.preventDefault(); setSaved(false); mutation.mutate({ ...form, concurrencyToken: data?.concurrencyToken }, { onSuccess: (result) => { setForm({ nameAr: result.nameAr, nameEn: result.nameEn ?? '', ownerName: result.ownerName ?? '', managerName: result.managerName ?? '', phone: result.phone ?? '', address: result.address ?? '' }); setDirty(false); setSaved(true) } }) }} className="space-y-4">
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
      {!canEdit && <Alert variant="info">أنت في وضع العرض فقط. لا تملك صلاحية تعديل بيانات الصيدلية.</Alert>}
      <FormActions submitLabel="حفظ البيانات" isSubmitting={mutation.isPending} canSubmit={canEdit} sticky />
    </form>
  )
}

export function ReceiptPrintForm({ data, canEdit, onDirtyChange }: { readonly data?: ReceiptPrintConfig; readonly canEdit: boolean; readonly onDirtyChange?: (dirty: boolean) => void }) {
  const mutation = useUpdateReceiptPrintConfig()
  const [form, setForm] = useState({ receiptPharmacyName: '', receiptPharmacyPhone: '', headerText: '', footerText: '', copiesPerTransaction: 1, printSalesInvoices: false })
  const [preview, setPreview] = useState(false)
  const [printRequested, setPrintRequested] = useState(false)
  const [saved, setSaved] = useState(false)
  const [dirty, setDirty] = useState(false)
  useEffect(() => { if (!dirty) setForm({ receiptPharmacyName: data?.receiptPharmacyName ?? '', receiptPharmacyPhone: data?.receiptPharmacyPhone ?? '', headerText: data?.headerText ?? '', footerText: data?.footerText ?? '', copiesPerTransaction: data?.copiesPerTransaction ?? 1, printSalesInvoices: data?.printSalesInvoices ?? false }) }, [data, dirty])
  useEffect(() => onDirtyChange?.(dirty), [dirty, onDirtyChange])
  const set = (key: keyof typeof form, value: string | number | boolean) => { setSaved(false); setDirty(true); setForm((current) => ({ ...current, [key]: value })) }
  const doPrint = () => { setPrintRequested(true); const printWindow = openPrintDocument({ title: 'فاتورة تجريبية', content: buildReceiptMarkup(form), pageSize: 'auto' }); if (!printWindow) setPrintRequested(false) }
  return (
    <>
      <form onSubmit={(event) => { event.preventDefault(); setSaved(false); mutation.mutate({ ...form, concurrencyToken: data?.concurrencyToken }, { onSuccess: (result) => { setForm({ receiptPharmacyName: result.receiptPharmacyName ?? '', receiptPharmacyPhone: result.receiptPharmacyPhone ?? '', headerText: result.headerText ?? '', footerText: result.footerText ?? '', copiesPerTransaction: result.copiesPerTransaction, printSalesInvoices: result.printSalesInvoices ?? form.printSalesInvoices }); setDirty(false); setSaved(true) } }) }} className="space-y-4">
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
          <label className="flex cursor-pointer items-start gap-3 rounded-xl border border-emerald-200 bg-emerald-50/70 p-3.5">
            <input type="checkbox" className="mt-0.5 size-5 accent-emerald-600" checked={form.printSalesInvoices} onChange={(event) => set('printSalesInvoices', event.target.checked)} disabled={!canEdit || mutation.isPending} />
            <span>
              <span className="block text-sm font-extrabold text-slate-900">طباعة فواتير البيع</span>
              <span className="mt-0.5 block text-xs leading-5 text-slate-600">لو مفعّلة، كل فاتورة بيع تتحفظ هتتطبع تلقائيًا بعد الحفظ. لو الطابعة مش متصلة، البيع هيكمل عادي ومش هيقف. ولو مقفولة، الموظف يقدر يدوس «حفظ وطباعة» لفاتورة معينة.</span>
            </span>
          </label>
          <div className="flex flex-wrap gap-2"><Button type="button" variant="outline" onClick={() => setPreview(true)}><FileText className="size-4" />معاينة الفاتورة</Button><Button type="button" variant="secondary" onClick={doPrint}><Printer className="size-4" />طلب طباعة تجريبية</Button></div>
          <div className="flex items-start gap-2 rounded-lg border border-slate-200 bg-slate-50 p-3 text-xs text-slate-700"><Info className="mt-0.5 size-4 shrink-0 text-blue-600" /><span>المتصفح يفتح مربع الطباعة فقط. نجاح فتح المربع لا يثبت إن الطابعة طبعت فعليًا.</span></div>
        </FormSection>
        {mutation.error && <Alert variant="destructive"><AlertTitle>تعذر حفظ إعدادات الطباعة</AlertTitle><AlertDescription>{mutationMessage(mutation.error)}</AlertDescription></Alert>}
        {printRequested && <Alert variant="info">تم طلب مربع الطباعة من المتصفح.</Alert>}
        {saved && <Alert variant="success"><CheckCircle2 className="me-2 inline size-4" />تم حفظ إعدادات الطباعة.</Alert>}
        {!canEdit && <Alert variant="info">أنت في وضع العرض فقط. يمكنك المعاينة وطلب مربع الطباعة، لكن الحفظ غير متاح.</Alert>}
        <FormActions submitLabel="حفظ إعدادات الطباعة" isSubmitting={mutation.isPending} canSubmit={canEdit} sticky />
      </form>
      {preview && <ReceiptPreview form={form} onClose={() => setPreview(false)} onPrint={doPrint} />}
    </>
  )
}

function ReceiptPreview({ form, onClose, onPrint }: { readonly form: { receiptPharmacyName: string; receiptPharmacyPhone: string; headerText: string; footerText: string; copiesPerTransaction: number; printSalesInvoices: boolean }; readonly onClose: () => void; readonly onPrint: () => void }) {
  return <Dialog open onOpenChange={(open) => { if (!open) onClose() }} size="md"><DialogContent><DialogHeader><DialogTitle>معاينة فاتورة تجريبية</DialogTitle></DialogHeader><article className="print-receipt print-rtl mx-auto my-5 max-w-xs border border-dashed p-5 text-center text-sm"><h1 className="print-receipt__title">{form.receiptPharmacyName || 'اسم الصيدلية'}</h1><p className="print-receipt__phone print-ltr">{form.receiptPharmacyPhone || 'رقم التليفون'}</p><hr className="print-receipt__rule" /><p className="print-receipt__sample whitespace-pre-line">{form.headerText || 'أهلاً وسهلاً بكم'}<br />عينة فاتورة — ليست عملية بيع حقيقية<br />{form.footerText || 'شكراً لزيارتكم'}</p><p className="print-receipt__meta">عدد النسخ: <span className="print-ltr">{form.copiesPerTransaction}</span> · طباعة فواتير البيع: {form.printSalesInvoices ? 'مفعّلة' : 'غير مفعّلة'}</p></article><DialogFooter><Button type="button" variant="outline" onClick={onClose}>إلغاء</Button><Button type="button" onClick={onPrint}><Printer className="size-4" />طلب الطباعة</Button></DialogFooter></DialogContent></Dialog>
}

export function BarcodeLabelForm({ data, canEdit, onDirtyChange }: { readonly data?: BarcodeLabelConfig; readonly canEdit: boolean; readonly onDirtyChange?: (dirty: boolean) => void }) {
  const mutation = useUpdateBarcodeLabelConfig()
  const [form, setForm] = useState({ labelPharmacyName: '', labelPharmacyPhone: '' })
  const [printRequested, setPrintRequested] = useState(false)
  const [saved, setSaved] = useState(false)
  const [dirty, setDirty] = useState(false)
  useEffect(() => { if (!dirty) setForm({ labelPharmacyName: data?.labelPharmacyName ?? '', labelPharmacyPhone: data?.labelPharmacyPhone ?? '' }) }, [data, dirty])
  useEffect(() => onDirtyChange?.(dirty), [dirty, onDirtyChange])
  const set = (key: keyof typeof form, value: string) => { setSaved(false); setDirty(true); setForm((current) => ({ ...current, [key]: value })) }
  const doPrint = () => { setPrintRequested(true); const printWindow = openPrintDocument({ title: 'ليبل باركود تجريبي', content: buildBarcodeLabelMarkup(form.labelPharmacyName, form.labelPharmacyPhone), pageSize: 'auto' }); if (!printWindow) setPrintRequested(false) }
  return <form onSubmit={(event) => { event.preventDefault(); setSaved(false); mutation.mutate({ ...form, concurrencyToken: data?.concurrencyToken }, { onSuccess: (result) => { setForm({ labelPharmacyName: result.labelPharmacyName ?? '', labelPharmacyPhone: result.labelPharmacyPhone ?? '' }); setDirty(false); setSaved(true) } }) }} className="grid gap-4 xl:grid-cols-[minmax(0,0.9fr)_minmax(0,1.1fr)]"><div className="space-y-4"><FormSection title="بيانات الليبل" description="بيانات الصيدلية المسموح بعرضها على الليبل." icon={<BarcodePreviewIcon />}><FormField label="اسم الصيدلية على الليبل"><Input value={form.labelPharmacyName} maxLength={200} onChange={(event) => set('labelPharmacyName', event.target.value)} disabled={!canEdit || mutation.isPending} /></FormField><FormField label="تليفون الصيدلية على الليبل"><Input value={form.labelPharmacyPhone} maxLength={50} dir="ltr" onChange={(event) => set('labelPharmacyPhone', event.target.value)} disabled={!canEdit || mutation.isPending} /></FormField><div className="flex flex-wrap gap-2"><Button type="button" variant="secondary" onClick={doPrint}><Printer className="size-4" />طلب طباعة الليبل</Button></div></FormSection>{mutation.error && <Alert variant="destructive"><AlertTitle>تعذر حفظ إعدادات الليبل</AlertTitle><AlertDescription>{mutationMessage(mutation.error)}</AlertDescription></Alert>}{saved && <Alert variant="success"><CheckCircle2 className="me-2 inline size-4" />تم حفظ إعدادات الليبل.</Alert>}{printRequested && <Alert variant="info">تم طلب مربع طباعة الليبل من المتصفح.</Alert>}{!canEdit && <Alert variant="info">أنت في وضع العرض فقط. يمكنك المعاينة وطلب مربع الطباعة، لكن الحفظ غير متاح.</Alert>}<FormActions submitLabel="حفظ إعدادات الليبل" isSubmitting={mutation.isPending} canSubmit={canEdit} sticky /></div><BarcodePreview pharmacyName={form.labelPharmacyName} pharmacyPhone={form.labelPharmacyPhone} /></form>
}

function BarcodePreviewIcon() { return <Phone className="size-4" /> }
