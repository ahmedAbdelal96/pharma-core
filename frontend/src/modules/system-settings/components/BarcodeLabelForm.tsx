import { useEffect, useState } from 'react'
import { ApiError } from '@/common/api/api-error'
import {
  Alert, AlertDescription, AlertTitle, Button, Combobox, FormActions, FormField, FormSection, Input,
} from '@/common/components'
import { openPrintDocument } from '@/common/printing/print-document'
import {
  BARCODE_LABEL_FIELD_LABELS,
  DEFAULT_BARCODE_LABEL_LAYOUT,
  barcodeLabelPageSize,
  normalizeBarcodeLabelLayout,
  type BarcodeLabelFieldKey,
  type BarcodeLabelLayout,
  type LabelAlign,
  type LabelZone,
  type MedicineNameLanguage,
} from '@/common/printing/barcode-label'
import { CheckCircle2, LayoutTemplate, Printer, RotateCcw } from 'lucide-react'
import type { BarcodeLabelConfig } from '../types/system-settings.types'
import { useUpdateBarcodeLabelConfig } from '../hooks/use-system-settings'
import { BarcodePreview } from './BarcodePreview'
import { buildBarcodeLabelMarkup } from './print-markup'

const zoneOptions = [
  { value: 'Top', label: 'أعلى الليبل' },
  { value: 'Middle', label: 'منتصف الليبل' },
  { value: 'Bottom', label: 'أسفل الليبل' },
]
const alignOptions = [
  { value: 'Left', label: 'يسار' },
  { value: 'Center', label: 'وسط' },
  { value: 'Right', label: 'يمين' },
]
const languageOptions = [
  { value: 'Arabic', label: 'اسم الدواء بالعربي فقط' },
  { value: 'English', label: 'اسم الدواء بالإنجليزي فقط' },
  { value: 'Both', label: 'اسم الدواء بالعربي والإنجليزي' },
]

function message(error: unknown) {
  if (error instanceof ApiError && error.status === 409) return 'البيانات اتغيرت من جهاز تاني. أعد تحميل الصفحة قبل الحفظ.'
  if (error instanceof ApiError && error.status === 403) return 'مش معاك صلاحية تعديل إعدادات الليبل.'
  if (error instanceof ApiError && error.problem?.detail) return error.problem.detail
  return error ? 'حصلت مشكلة أثناء الحفظ. راجع المقاس والتسطيرة وحاول تاني.' : undefined
}

export function BarcodeLabelForm({ data, canEdit, onDirtyChange }: {
  readonly data?: BarcodeLabelConfig
  readonly canEdit: boolean
  readonly onDirtyChange?: (dirty: boolean) => void
}) {
  const mutation = useUpdateBarcodeLabelConfig()
  const [name, setName] = useState('')
  const [phone, setPhone] = useState('')
  const [layout, setLayout] = useState<BarcodeLabelLayout>(DEFAULT_BARCODE_LABEL_LAYOUT)
  const [dirty, setDirty] = useState(false)
  const [saved, setSaved] = useState(false)
  const [printRequested, setPrintRequested] = useState(false)

  useEffect(() => {
    if (dirty) return
    setName(data?.labelPharmacyName ?? '')
    setPhone(data?.labelPharmacyPhone ?? '')
    setLayout(normalizeBarcodeLabelLayout(data?.layout))
  }, [data, dirty])
  useEffect(() => onDirtyChange?.(dirty), [dirty, onDirtyChange])

  const touch = () => { setSaved(false); setDirty(true) }
  const setLayoutValue = (patch: Partial<BarcodeLabelLayout>) => {
    touch()
    setLayout((current) => normalizeBarcodeLabelLayout({ ...current, ...patch }))
  }
  const setField = (key: BarcodeLabelFieldKey, patch: Partial<BarcodeLabelLayout['fields'][number]>) => {
    touch()
    setLayout((current) => ({
      ...current,
      fields: current.fields.map((field) => (field.key === key ? { ...field, ...patch } : field)),
    }))
  }
  const moveField = (key: BarcodeLabelFieldKey, direction: -1 | 1) => {
    touch()
    setLayout((current) => {
      const field = current.fields.find((item) => item.key === key)
      if (!field) return current
      const zoneFields = current.fields.filter((item) => item.zone === field.zone).sort((a, b) => a.order - b.order)
      const index = zoneFields.findIndex((item) => item.key === key)
      const other = zoneFields[index + direction]
      if (!other) return current
      return {
        ...current,
        fields: current.fields.map((item) => {
          if (item.key === key) return { ...item, order: other.order }
          if (item.key === other.key) return { ...item, order: field.order }
          return item
        }),
      }
    })
  }
  const resetDefault = () => {
    touch()
    setLayout(normalizeBarcodeLabelLayout(DEFAULT_BARCODE_LABEL_LAYOUT))
  }
  const doPrint = () => {
    const printWindow = openPrintDocument({
      title: 'ليبل باركود تجريبي',
      content: buildBarcodeLabelMarkup(name, phone, undefined, layout),
      pageSize: barcodeLabelPageSize(layout),
      pageMargin: '0',
    })
    setPrintRequested(Boolean(printWindow))
  }
  const disabled = !canEdit || mutation.isPending
  const numberInput = (
    label: string,
    value: number,
    min: number,
    max: number,
    hint: string,
    onChange: (value: number) => void,
  ) => (
    <FormField label={label} hint={hint}>
      <Input
        type="number" inputMode="numeric" min={min} max={max} value={value} disabled={disabled}
        onChange={(event) => onChange(Number(event.target.value))}
      />
    </FormField>
  )

  return (
    <form
      onSubmit={(event) => {
        event.preventDefault()
        setSaved(false)
        mutation.mutate(
          { labelPharmacyName: name, labelPharmacyPhone: phone, layout, concurrencyToken: data?.concurrencyToken },
          {
            onSuccess: (result) => {
              setName(result.labelPharmacyName ?? '')
              setPhone(result.labelPharmacyPhone ?? '')
              setLayout(normalizeBarcodeLabelLayout(result.layout ?? layout))
              setDirty(false)
              setSaved(true)
            },
          },
        )
      }}
      className="grid items-start gap-4 xl:grid-cols-[minmax(0,1.25fr)_minmax(320px,0.75fr)]"
    >
      <div className="space-y-4">
        <FormSection title="بيانات الباركود الأساسية" description="اسم الصيدلية والتليفون ومقاس رول الليبل اللي شغال بيه فعليًا." icon={<LayoutTemplate className="size-4" />}>
          <div className="grid gap-4 md:grid-cols-2">
            <FormField label="اسم الصيدلية على الليبل">
              <Input value={name} maxLength={200} disabled={disabled} onChange={(event) => { touch(); setName(event.target.value) }} />
            </FormField>
            <FormField label="تليفون الصيدلية على الليبل">
              <Input value={phone} maxLength={50} dir="ltr" disabled={disabled} onChange={(event) => { touch(); setPhone(event.target.value) }} />
            </FormField>
            {numberInput('عرض الليبل (مم)', layout.widthMm, 20, 60, 'من 20 إلى 60 مم — حد XP-235B', (value) => setLayoutValue({ widthMm: value }))}
            {numberInput('طول الليبل (مم)', layout.heightMm, 15, 100, 'مقاس الرول الفعلي عندك', (value) => setLayoutValue({ heightMm: value }))}
            {numberInput('حجم الخط ٪', layout.fontScalePercent, 70, 160, '100٪ هو الحجم الأساسي', (value) => setLayoutValue({ fontScalePercent: value }))}
            {numberInput('ارتفاع الباركود (مم)', layout.barcodeHeightMm, 5, 40, 'لازم يكون أصغر من طول الليبل', (value) => setLayoutValue({ barcodeHeightMm: value }))}
          </div>
          <FormField label="لغة اسم الدواء على الليبل" hint="لو الاسم المختار مش متسجل للصنف، هيتطبع الاسم المتسجل التاني بدل ما الليبل يطلع من غير اسم.">
            <Combobox
              options={languageOptions}
              value={layout.medicineNameLanguage}
              clearable={false}
              disabled={disabled}
              onChange={(value) => { if (value) setLayoutValue({ medicineNameLanguage: value as MedicineNameLanguage }) }}
            />
          </FormField>
        </FormSection>

        <FormSection title="التسطيرة — أظهر إيه فين" description="شغّل أو اقفل كل عنصر، واختار مكانه وترتيبه. المعاينة بتتحدث وانت بتعدل قبل الحفظ." icon={<LayoutTemplate className="size-4" />}>
          <div className="space-y-2">
            {[...layout.fields]
              .sort((a, b) => ({ Top: 0, Middle: 1, Bottom: 2 }[a.zone] - { Top: 0, Middle: 1, Bottom: 2 }[b.zone]) || a.order - b.order)
              .map((field) => {
                const isName = field.key === 'productNameAr' || field.key === 'productNameEn'
                return (
                  <div key={field.key} className="grid items-center gap-2 rounded-xl border border-slate-200 bg-white p-3 sm:grid-cols-[minmax(150px,1fr)_repeat(2,minmax(130px,0.7fr))_auto]">
                    <label className="flex cursor-pointer items-center gap-2 text-sm font-bold text-slate-900">
                      <input
                        type="checkbox"
                        className="size-5 accent-emerald-600"
                        checked={isName ? true : field.visible}
                        disabled={disabled || isName}
                        aria-label={`إظهار ${BARCODE_LABEL_FIELD_LABELS[field.key]}`}
                        onChange={(event) => setField(field.key, { visible: event.target.checked })}
                      />
                      {BARCODE_LABEL_FIELD_LABELS[field.key]}
                      {isName && <span className="text-[11px] font-semibold text-slate-500">(حسب لغة الاسم)</span>}
                    </label>
                    <Combobox
                      options={zoneOptions} value={field.zone} clearable={false} disabled={disabled}
                      label={`مكان ${BARCODE_LABEL_FIELD_LABELS[field.key]}`}
                      onChange={(value) => { if (value) setField(field.key, { zone: value as LabelZone }) }}
                    />
                    <Combobox
                      options={alignOptions} value={field.align} clearable={false} disabled={disabled}
                      label={`محاذاة ${BARCODE_LABEL_FIELD_LABELS[field.key]}`}
                      onChange={(value) => { if (value) setField(field.key, { align: value as LabelAlign }) }}
                    />
                    <div className="flex items-center gap-1">
                      <Button type="button" variant="outline" size="sm" disabled={disabled} aria-label={`تقديم ${BARCODE_LABEL_FIELD_LABELS[field.key]}`} onClick={() => moveField(field.key, -1)}>↑</Button>
                      <Button type="button" variant="outline" size="sm" disabled={disabled} aria-label={`تأخير ${BARCODE_LABEL_FIELD_LABELS[field.key]}`} onClick={() => moveField(field.key, 1)}>↓</Button>
                    </div>
                  </div>
                )
              })}
          </div>
          <div className="flex flex-wrap gap-2">
            <Button type="button" variant="secondary" onClick={doPrint}><Printer className="size-4" />طباعة عينة</Button>
            <Button type="button" variant="outline" disabled={disabled} onClick={resetDefault}><RotateCcw className="size-4" />رجوع لتسطيرة الليبل الحالي</Button>
          </div>
        </FormSection>

        {mutation.error && <Alert variant="destructive"><AlertTitle>تعذر حفظ إعدادات الليبل</AlertTitle><AlertDescription>{message(mutation.error)}</AlertDescription></Alert>}
        {saved && <Alert variant="success"><CheckCircle2 className="me-2 inline size-4" />تم حفظ بيانات الليبل والتسطيرة.</Alert>}
        {printRequested && <Alert variant="info">تم طلب مربع طباعة العينة من المتصفح؛ اختار XP-235B ومقاس الليبل نفسه.</Alert>}
        {!canEdit && <Alert variant="info">أنت في وضع العرض فقط. تقدر تشوف المعاينة وتطبع عينة، لكن الحفظ غير متاح.</Alert>}
        <FormActions submitLabel="حفظ إعدادات الليبل" isSubmitting={mutation.isPending} canSubmit={canEdit} sticky />
      </div>
      <BarcodePreview pharmacyName={name} pharmacyPhone={phone} layout={layout} />
    </form>
  )
}
