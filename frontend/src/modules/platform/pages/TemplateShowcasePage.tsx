import { useState } from 'react'
import {
  SearchField,
  Combobox,
  BarcodeScanInput,
  MoneyDisplay,
  PackQuantityDisplay,
  ExpiryBadge,
  BatchDisplay,
  DataTable,
  ConfirmDialog,
  DetailDrawer,
  ErrorState,
  Button,
  PageHeader,
  type ComboboxOption,
} from '@/common/components'
import type { ColumnDef, SortState } from '@/common/types/grid.types'
import { Layers, Scan, CheckCircle, AlertTriangle } from 'lucide-react'

interface ExampleItem {
  readonly id: string
  readonly name: string
  readonly code: string
  readonly price: string
  readonly units: number
  readonly expiry: string
}

const DEMO_OPTIONS: readonly ComboboxOption[] = [
  { value: 'tab', label: 'أقراص (Tablets)', description: 'أقراص بلع، فوارة، أو استحلاب' },
  { value: 'cap', label: 'كبسولات (Capsules)', description: 'كبسولات صلبة أو رخوة' },
  { value: 'syr', label: 'شراب (Syrup)', description: 'سوائل فموية' },
  { value: 'amp', label: 'أمبولات (Injections)', description: 'حقن وريدية أو عضلية' },
]

const DEMO_ITEMS: readonly ExampleItem[] = [
  { id: '1', name: 'عنصر توضيحي 1', code: 'PRD-001', price: '120.00', units: 30, expiry: '2027-06-30' },
  { id: '2', name: 'عنصر توضيحي 2', code: 'PRD-002', price: '45.50', units: 5, expiry: '2026-12-15' },
  { id: '3', name: 'عنصر توضيحي 3', code: 'PRD-003', price: '85.00', units: 0, expiry: '2025-01-01' },
]

export function TemplateShowcasePage() {
  const [searchValue, setSearchValue] = useState('')
  const [selectedCombobox, setSelectedCombobox] = useState<string | null>('tab')
  const [scannedBarcode, setScannedBarcode] = useState<string | null>(null)
  const [isConfirmOpen, setIsConfirmOpen] = useState(false)
  const [isDrawerOpen, setIsDrawerOpen] = useState(false)
  const [showEmptyGrid, setShowEmptyGrid] = useState(false)
  const [showErrorGrid, setShowErrorGrid] = useState(false)
  const [sort, setSort] = useState<SortState>({ columnId: 'name', direction: 'asc' })

  const columns: ColumnDef<ExampleItem>[] = [
    {
      id: 'name',
      header: 'اسم الصنف',
      sortable: true,
      cell: ({ row }) => <span className="font-semibold text-slate-900">{row.name}</span>,
    },
    {
      id: 'code',
      header: 'الكود',
      cell: ({ row }) => <span className="font-mono text-xs text-slate-500">{row.code}</span>,
    },
    {
      id: 'stock',
      header: 'الكمية (علب / شرائط)',
      cell: ({ row }) => <PackQuantityDisplay totalUnits={row.units} unitsPerBox={2} />,
    },
    {
      id: 'expiry',
      header: 'تاريخ الصلاحية',
      cell: ({ row }) => <ExpiryBadge expiryDate={row.expiry} />,
    },
    {
      id: 'price',
      header: 'السعر',
      align: 'end',
      sortable: true,
      cell: ({ row }) => <MoneyDisplay value={row.price} size="sm" />,
    },
  ]

  return (
    <div className="space-y-8" dir="rtl">
      <PageHeader
        title="معاينة المكونات الأساسية"
        subtitle="معرض تفاعلي لمكونات التصميم الصيدلاني القابلة لإعادة الاستخدام في بناء الشاشات والموديولات."
        breadcrumbs={[
          { label: 'الرئيسية', href: '/platform' },
          { label: 'معاينة المكونات' },
        ]}
      />

      {/* 1. Form & Search Controls */}
      <section className="space-y-4">
        <div className="flex items-center gap-2 border-b border-slate-200 pb-2">
          <Layers className="size-5 text-teal-700" />
          <h2 className="text-base font-bold text-slate-900">مكونات الإدخال والبحث</h2>
        </div>

        <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-4">
          {/* SearchField */}
          <div className="rounded-xl border border-slate-200 bg-white p-4 space-y-2">
            <h3 className="text-xs font-bold text-slate-700">حقل البحث مع اختصار [F2]</h3>
            <SearchField
              value={searchValue}
              onChange={setSearchValue}
              placeholder="ابحث بالاسم أو الباركود..."
            />
            <p className="text-[11px] text-slate-400">القيمة المدخلة: {searchValue || '—'}</p>
          </div>

          {/* Combobox */}
          <div className="rounded-xl border border-slate-200 bg-white p-4 space-y-2">
            <h3 className="text-xs font-bold text-slate-700">القائمة القابلة للبحث (Combobox)</h3>
            <Combobox
              options={DEMO_OPTIONS}
              value={selectedCombobox}
              onChange={setSelectedCombobox}
              placeholder="اختر من القائمة..."
              searchPlaceholder="ابحث في الخيارات..."
            />
            <p className="text-[11px] text-slate-400">المحدد: {selectedCombobox || '—'}</p>
          </div>

          {/* Barcode Scanner Input */}
          <div className="rounded-xl border border-slate-200 bg-white p-4 space-y-2">
            <h3 className="text-xs font-bold text-slate-700">محاكي مسح الباركود الصيدلاني</h3>
            <BarcodeScanInput
              onScan={(code) => setScannedBarcode(code)}
              placeholder="امسح باركود بالماسح أو اضغط Enter..."
            />
            {scannedBarcode && (
              <p className="text-[11px] font-mono text-emerald-700 flex items-center gap-1">
                <CheckCircle className="size-3" />
                تمت القراءة: {scannedBarcode}
              </p>
            )}
          </div>
        </div>
      </section>

      {/* 2. Pharmacy Domain Displays */}
      <section className="space-y-4">
        <div className="flex items-center gap-2 border-b border-slate-200 pb-2">
          <Scan className="size-5 text-teal-700" />
          <h2 className="text-base font-bold text-slate-900">مكونات العرض والتنسيق الصيدلاني</h2>
        </div>

        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
          {/* ExpiryBadge */}
          <div className="rounded-xl border border-slate-200 bg-white p-4 space-y-2">
            <h3 className="text-xs font-bold text-slate-700">شارات الصلاحية (FEFO)</h3>
            <div className="flex flex-col gap-1.5 items-start">
              <ExpiryBadge expiryDate="2027-08-01" />
              <ExpiryBadge expiryDate="2026-11-20" />
              <ExpiryBadge expiryDate="2024-01-01" />
            </div>
          </div>

          {/* PackQuantityDisplay */}
          <div className="rounded-xl border border-slate-200 bg-white p-4 space-y-2">
            <h3 className="text-xs font-bold text-slate-700">تفكيك الوحدات (علبة / شريط)</h3>
            <div className="space-y-1.5">
              <PackQuantityDisplay totalUnits={25} unitsPerBox={2} />
              <PackQuantityDisplay totalUnits={7} unitsPerBox={3} minThreshold={10} />
            </div>
          </div>

          {/* MoneyDisplay */}
          <div className="rounded-xl border border-slate-200 bg-white p-4 space-y-2">
            <h3 className="text-xs font-bold text-slate-700">عرض المبالغ المالية (ج.م)</h3>
            <div className="space-y-1">
              <MoneyDisplay value="150.00" size="lg" />
              <div><MoneyDisplay value="42.75" size="md" /></div>
              <div><MoneyDisplay value="8.50" size="sm" /></div>
            </div>
          </div>

          {/* BatchDisplay */}
          <div className="rounded-xl border border-slate-200 bg-white p-4 space-y-2">
            <h3 className="text-xs font-bold text-slate-700">عرض رقم التشغيلة والصلاحية</h3>
            <BatchDisplay batchNumber="BCH-2024A" expiryDate="2027-05-31" />
          </div>
        </div>
      </section>

      {/* 3. DataTable & States */}
      <section className="space-y-4">
        <div className="flex items-center justify-between border-b border-slate-200 pb-2">
          <div className="flex items-center gap-2">
            <Layers className="size-5 text-teal-700" />
            <h2 className="text-base font-bold text-slate-900">جدول البيانات وحالاته (DataTable)</h2>
          </div>
          <div className="flex items-center gap-2">
            <Button
              variant="outline"
              size="sm"
              onClick={() => {
                setShowEmptyGrid(!showEmptyGrid)
                setShowErrorGrid(false)
              }}
            >
              {showEmptyGrid ? 'عرض البيانات' : 'تجربة حالة الفراغ'}
            </Button>
            <Button
              variant="outline"
              size="sm"
              onClick={() => {
                setShowErrorGrid(!showErrorGrid)
                setShowEmptyGrid(false)
              }}
            >
              {showErrorGrid ? 'إخفاء الخطأ' : 'تجربة حالة الخطأ'}
            </Button>
          </div>
        </div>

        {showErrorGrid ? (
          <ErrorState
            title="تعذر تحميل البيانات"
            message="حدث خطأ أثناء الاتصال بالخادم. يرجى إعادة المحاولة."
            onRetry={() => setShowErrorGrid(false)}
          />
        ) : (
          <DataTable
            columns={columns}
            data={showEmptyGrid ? [] : DEMO_ITEMS}
            sort={sort}
            onSortChange={setSort}
            emptyTitle="لا توجد بيانات متاحة"
            emptyDescription="لم يتم العثور على أي عناصر مطابقة."
          />
        )}
      </section>

      {/* 4. Overlays & Dialogs */}
      <section className="space-y-4">
        <div className="flex items-center gap-2 border-b border-slate-200 pb-2">
          <AlertTriangle className="size-5 text-teal-700" />
          <h2 className="text-base font-bold text-slate-900">النوافذ التفاعلية والأدراج</h2>
        </div>

        <div className="flex flex-wrap gap-3">
          <Button variant="outline" onClick={() => setIsConfirmOpen(true)}>
            فتح نافذة التأكيد (ConfirmDialog)
          </Button>

          <Button variant="outline" onClick={() => setIsDrawerOpen(true)}>
            فتح درج التفاصيل (DetailDrawer)
          </Button>
        </div>

        <ConfirmDialog
          open={isConfirmOpen}
          onOpenChange={setIsConfirmOpen}
          title="تأكيد تنفيذ الإجراء"
          message="هذا نموذج تفاعلي لمكون تأكيد الحفظ أو الحذف في النظام."
          onConfirm={() => setIsConfirmOpen(false)}
          confirmLabel="تأكيد"
        />

        <DetailDrawer
          open={isDrawerOpen}
          onOpenChange={setIsDrawerOpen}
          title="درج تفاصيل العنصر"
          subtitle="معاينة المكونات الجانبية المنبثقة للتفاصيل السريعة"
          actions={
            <Button variant="outline" onClick={() => setIsDrawerOpen(false)}>
              إغلاق
            </Button>
          }
        >
          <div className="space-y-4 text-xs text-slate-600">
            <p>محتوى الدرج الجانبي يمكن استخدامه لعرض بطاقة الصنف أو تفاصيل الفاتورة دون مغادرة الصفحة.</p>
            <div className="rounded-lg border border-slate-200 p-3 bg-slate-50">
              <span className="font-bold text-slate-800">حالة الصلاحية: </span>
              <ExpiryBadge expiryDate="2027-08-01" />
            </div>
          </div>
        </DetailDrawer>
      </section>
    </div>
  )
}
