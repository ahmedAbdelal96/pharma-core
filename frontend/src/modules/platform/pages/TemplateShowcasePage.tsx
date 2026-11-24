import { useState, useMemo } from 'react'
import {
  SearchField,
  FilterBar,
  Combobox,
  BarcodeScanInput,
  MoneyDisplay,
  PackQuantityDisplay,
  ExpiryBadge,
  BatchDisplay,
  DataTable,
  Pagination,
  toPageRequest,
  ConfirmDialog,
  DetailDrawer,
  Dialog,
  DialogHeader,
  DialogTitle,
  DialogContent,
  DialogFooter,
  DialogCancelButton,
  FormField,
  FormSection,
  FormActions,
  Input,
  Button,
  Badge,
  Alert,
  AlertTitle,
  AlertDescription,
  KpiCard,
  PageHeader,
  BidiText,
  type ComboboxOption,
} from '@/common/components'
import type { ColumnDef, SortState } from '@/common/types/grid.types'
import {
  Layers,
  Scan,
  AlertTriangle,
  CheckCircle2,
  Package,
  TrendingUp,
  Boxes,
  DollarSign,
  Palette,
  Sparkles,
  Info,
} from 'lucide-react'

interface PharmacyProductDemo {
  readonly id: string
  readonly name: string
  readonly activeIngredient: string
  readonly code: string
  readonly batchNumber: string
  readonly publicPrice: string
  readonly costPrice: string
  readonly unitsPerBox: number
  readonly totalUnits: number
  readonly expiryDate: string
  readonly supplier: string
}

const STATIC_DRUG_OPTIONS: readonly ComboboxOption[] = [
  { value: 'tab', label: 'أقراص (Tablets)', description: 'أقراص بلع أو مضغ أو استحلاب' },
  { value: 'cap', label: 'كبسولات (Capsules)', description: 'كبسولات جيلاتينية صلبة أو رخوة' },
  { value: 'syr', label: 'شراب (Syrup)', description: 'معلقات وسوائل فموية' },
  { value: 'amp', label: 'أمبولات (Injections)', description: 'حقن وريدية أو عضلية' },
  { value: 'crm', label: 'كريم / مرهم (Topical)', description: 'مستحضرات موضعية جلدية' },
]

const ALL_MOCK_DRUGS: readonly PharmacyProductDemo[] = [
  {
    id: '1',
    name: 'أوجمنتين 1 جم',
    activeIngredient: 'Amoxicillin + Clavulanic Acid',
    code: 'AUG-1000',
    batchNumber: 'BCH-84920',
    publicPrice: '135.00',
    costPrice: '108.00',
    unitsPerBox: 2,
    totalUnits: 14,
    expiryDate: '2027-08-31',
    supplier: 'شركة المتحدة للصيادلة',
  },
  {
    id: '2',
    name: 'بانادول إكسترا أقراص',
    activeIngredient: 'Paracetamol + Caffeine',
    code: 'PAN-EXT-24',
    batchNumber: 'BCH-19382',
    publicPrice: '45.00',
    costPrice: '36.00',
    unitsPerBox: 2,
    totalUnits: 48,
    expiryDate: '2026-12-15',
    supplier: 'ابن سينا فارما',
  },
  {
    id: '3',
    name: 'كونجستال أقراص',
    activeIngredient: 'Paracetamol + Pseudoephedrine',
    code: 'CONG-20',
    batchNumber: 'BCH-55109',
    publicPrice: '39.00',
    costPrice: '31.20',
    unitsPerBox: 2,
    totalUnits: 3,
    expiryDate: '2026-11-25',
    supplier: 'رامكو فارما',
  },
  {
    id: '4',
    name: 'سيفاترياكسون 1 جم حقن',
    activeIngredient: 'Ceftriaxone',
    code: 'CEF-1000',
    batchNumber: 'BCH-30192',
    publicPrice: '62.50',
    costPrice: '50.00',
    unitsPerBox: 1,
    totalUnits: 0,
    expiryDate: '2024-06-30',
    supplier: 'فارما أوفرسيز',
  },
  {
    id: '5',
    name: 'أوميجا 3 بلس كبسول',
    activeIngredient: 'Fish Oil + Wheat Germ Oil',
    code: 'OMG-3-PLUS',
    batchNumber: 'BCH-77821',
    publicPrice: '115.00',
    costPrice: '92.00',
    unitsPerBox: 3,
    totalUnits: 19,
    expiryDate: '2028-02-15',
    supplier: 'الشركة المصرية لتجارة الأدوية',
  },
  {
    id: '6',
    name: 'كتافلام 50 مجم',
    activeIngredient: 'Diclofenac Potassium',
    code: 'CAT-50',
    batchNumber: 'BCH-44910',
    publicPrice: '58.00',
    costPrice: '46.40',
    unitsPerBox: 2,
    totalUnits: 8,
    expiryDate: '2027-01-10',
    supplier: 'المتحدة للصيادلة',
  },
]

export function TemplateShowcasePage() {
  // 1. Controls state
  const [searchValue, setSearchValue] = useState('')
  const [selectedFormOption, setSelectedFormOption] = useState<string | null>('tab')
  const [asyncComboboxValue, setAsyncComboboxValue] = useState<string | null>(null)
  const [scannedBarcode, setScannedBarcode] = useState<string | null>(null)

  // 2. Table & Simulation state
  const [isLoadingGrid, setIsLoadingGrid] = useState(false)
  const [showEmptyGrid, setShowEmptyGrid] = useState(false)
  const [isFilteredGrid, setIsFilteredGrid] = useState(false)
  const [showErrorGrid, setShowErrorGrid] = useState(false)
  const [sort, setSort] = useState<SortState>({ columnId: 'name', direction: 'asc' })
  const [pageIndex, setPageIndex] = useState(0)
  const [pageSize, setPageSize] = useState(4)

  // 3. Overlays state
  const [isConfirmDangerOpen, setIsConfirmDangerOpen] = useState(false)
  const [isConfirmPrimaryOpen, setIsConfirmPrimaryOpen] = useState(false)
  const [isDetailDrawerOpen, setIsDetailDrawerOpen] = useState(false)
  const [isModalDialogOpen, setIsModalDialogOpen] = useState(false)
  const [selectedProduct, setSelectedProduct] = useState<PharmacyProductDemo | null>(null)

  // 4. Form simulation state
  const [formDrugName, setFormDrugName] = useState('أوجمنتين 1 جم')
  const [formHasError, setFormHasError] = useState(false)

  // Async search simulation for Combobox
  const handleAsyncSearch = async (query: string): Promise<readonly ComboboxOption[]> => {
    await new Promise((r) => setTimeout(r, 250))
    if (!query.trim()) {
      return ALL_MOCK_DRUGS.slice(0, 3).map((d) => ({
        value: d.id,
        label: d.name,
        description: d.activeIngredient,
        badge: `${d.publicPrice} ج.م`,
      }))
    }
    const filtered = ALL_MOCK_DRUGS.filter(
      (d) =>
        d.name.includes(query) ||
        d.activeIngredient.toLowerCase().includes(query.toLowerCase()) ||
        d.code.toLowerCase().includes(query.toLowerCase())
    )
    return filtered.map((d) => ({
      value: d.id,
      label: d.name,
      description: d.activeIngredient,
      badge: `${d.publicPrice} ج.م`,
    }))
  }

  // Filtered & sorted table data
  const tableData = useMemo(() => {
    if (showEmptyGrid) return []
    let list = [...ALL_MOCK_DRUGS]

    if (isFilteredGrid) {
      // Simulate filtering for low stock / shortage
      list = list.filter((d) => d.totalUnits <= 5)
    }

    if (sort) {
      list.sort((a, b) => {
        const valA = a[sort.columnId as keyof PharmacyProductDemo] ?? ''
        const valB = b[sort.columnId as keyof PharmacyProductDemo] ?? ''
        if (sort.direction === 'asc') {
          return String(valA).localeCompare(String(valB), 'ar')
        }
        return String(valB).localeCompare(String(valA), 'ar')
      })
    }

    const start = pageIndex * pageSize
    return list.slice(start, start + pageSize)
  }, [showEmptyGrid, isFilteredGrid, sort, pageIndex, pageSize])

  const totalFilteredCount = useMemo(() => {
    if (showEmptyGrid) return 0
    if (isFilteredGrid) return ALL_MOCK_DRUGS.filter((d) => d.totalUnits <= 5).length
    return ALL_MOCK_DRUGS.length
  }, [showEmptyGrid, isFilteredGrid])

  const backendPageRequest = toPageRequest(pageIndex, pageSize)

  const columns: ColumnDef<PharmacyProductDemo>[] = [
    {
      id: 'name',
      header: 'اسم الصنف والمادة الفعالة',
      sortable: true,
      cell: ({ row }) => (
        <div className="flex flex-col">
          <span className="font-bold text-foreground text-sm">{row.name}</span>
          <span className="text-xs text-muted-foreground font-mono">
            <BidiText>{row.activeIngredient}</BidiText>
          </span>
        </div>
      ),
    },
    {
      id: 'code',
      header: 'الكود والتشغيلة',
      cell: ({ row }) => (
        <div className="flex flex-col gap-0.5">
          <span className="font-mono text-xs text-foreground/80">
            <BidiText>{row.code}</BidiText>
          </span>
          <span className="text-[11px] font-mono text-muted-foreground">
            <BidiText>{row.batchNumber}</BidiText>
          </span>
        </div>
      ),
    },
    {
      id: 'stock',
      header: 'رصيد المخزن (علبة / شريط)',
      cell: ({ row }) => (
        <PackQuantityDisplay
          totalUnits={row.totalUnits}
          unitsPerBox={row.unitsPerBox}
          minThreshold={5}
        />
      ),
    },
    {
      id: 'expiryDate',
      header: 'الصلاحية',
      sortable: true,
      cell: ({ row }) => <ExpiryBadge expiryDate={row.expiryDate} />,
    },
    {
      id: 'publicPrice',
      header: 'سعر الجمهور',
      align: 'end',
      sortable: true,
      cell: ({ row }) => <MoneyDisplay value={row.publicPrice} size="sm" />,
    },
  ]

  return (
    <div className="space-y-10" dir="rtl">
      <PageHeader
        title="معاينة الأساس الموحد للمنصة ومكونات التصميم"
        subtitle="معرض تفاعلي شامل لاختبار وتأكيد سلوك جميع المكونات الصيدلانية المشتركة، وإتاحة الوصول (Accessibility)، ونظام الألوان الموحد."
        breadcrumbs={[
          { label: 'الرئيسية', href: '/platform' },
          { label: 'معاينة المكونات الأساسية' },
        ]}
        primaryAction={{
          label: 'نافذة إضافة تجريبية',
          onClick: () => setIsModalDialogOpen(true),
        }}
      />

      {/* 1. Design System Semantic Tokens Palette */}
      <section className="space-y-4">
        <div className="flex items-center gap-2 border-b border-border pb-2">
          <Palette className="size-5 text-primary" />
          <h2 className="text-base font-bold text-foreground">نظام الألوان الدلالي المركزي (Semantic Tokens)</h2>
        </div>

        <div className="grid grid-cols-2 sm:grid-cols-3 md:grid-cols-4 lg:grid-cols-7 gap-3">
          <div className="rounded-xl border border-primary/30 bg-primary-muted/40 p-3 text-center space-y-1 shadow-2xs">
            <div className="size-6 rounded-md bg-primary mx-auto" />
            <span className="text-xs font-bold text-primary block">Teal (الأساسي)</span>
            <span className="text-[10px] text-muted-foreground block">الهوية الصيدلانية</span>
          </div>

          <div className="rounded-xl border border-info/30 bg-info-muted/40 p-3 text-center space-y-1 shadow-2xs">
            <div className="size-6 rounded-md bg-info mx-auto" />
            <span className="text-xs font-bold text-info block">Blue (العمليات)</span>
            <span className="text-[10px] text-muted-foreground block">مؤشرات تشغيلية</span>
          </div>

          <div className="rounded-xl border border-success/30 bg-success-muted/40 p-3 text-center space-y-1 shadow-2xs">
            <div className="size-6 rounded-md bg-success mx-auto" />
            <span className="text-xs font-bold text-success block">Green (النجاح)</span>
            <span className="text-[10px] text-muted-foreground block">مبيعات وأرباح</span>
          </div>

          <div className="rounded-xl border border-warning/30 bg-warning-muted/40 p-3 text-center space-y-1 shadow-2xs">
            <div className="size-6 rounded-md bg-warning mx-auto" />
            <span className="text-xs font-bold text-warning-foreground block">Amber (التنبيه)</span>
            <span className="text-[10px] text-muted-foreground block">قرب انتهاء ونواقص</span>
          </div>

          <div className="rounded-xl border border-destructive/30 bg-destructive-muted/40 p-3 text-center space-y-1 shadow-2xs">
            <div className="size-6 rounded-md bg-destructive mx-auto" />
            <span className="text-xs font-bold text-destructive block">Red (المخاطر)</span>
            <span className="text-[10px] text-muted-foreground block">منتهي الصلاحية</span>
          </div>

          <div className="rounded-xl border border-purple/30 bg-purple-muted/40 p-3 text-center space-y-1 shadow-2xs">
            <div className="size-6 rounded-md bg-purple mx-auto" />
            <span className="text-xs font-bold text-purple block">Purple (التحليلات)</span>
            <span className="text-[10px] text-muted-foreground block">توزيعات وإحصاء</span>
          </div>

          <div className="rounded-xl border border-border bg-muted/60 p-3 text-center space-y-1 shadow-2xs">
            <div className="size-6 rounded-md bg-foreground mx-auto" />
            <span className="text-xs font-bold text-foreground block">Neutral (المحايد)</span>
            <span className="text-[10px] text-muted-foreground block">نصوص وجداول</span>
          </div>
        </div>
      </section>

      {/* 2. Analytical KPI Cards with Controlled Accents & Sentiments */}
      <section className="space-y-4">
        <div className="flex items-center gap-2 border-b border-border pb-2">
          <TrendingUp className="size-5 text-primary" />
          <h2 className="text-base font-bold text-foreground">بطاقات المؤشرات (KpiCard) بتنوع دلالي مدروس</h2>
        </div>

        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
          <KpiCard
            title="إجمالي مبيعات الوردية"
            value="14,850.50 ج.م"
            accent="green"
            icon={<DollarSign className="size-5" />}
            trend={{ value: "+12.4%", direction: "up", sentiment: "positive", label: "مقارنة بالأمس" }}
          />

          <KpiCard
            title="نواقص حد الطلب"
            value="18 صنف"
            accent="amber"
            icon={<Package className="size-5" />}
            trend={{ value: "+5 أصناف", direction: "up", sentiment: "negative", label: "تنبيه شراء عاجل" }}
          />

          <KpiCard
            title="أصناف قاربت الصلاحية"
            value="6 أصناف"
            accent="purple"
            icon={<Boxes className="size-5" />}
            trend={{ value: "-2", direction: "down", sentiment: "positive", label: "تم تدوير المخزون" }}
          />

          <KpiCard
            title="أدوية منتهية الصلاحية"
            value="0 صنف"
            accent="destructive"
            icon={<AlertTriangle className="size-5" />}
            subtitle="لا توجد أدوية تالفة في المخزن"
          />
        </div>
      </section>

      {/* 3. Form & Search Controls */}
      <section className="space-y-4">
        <div className="flex items-center gap-2 border-b border-border pb-2">
          <Layers className="size-5 text-primary" />
          <h2 className="text-base font-bold text-foreground">عناصر الإدخال والبحث والقوائم المنسدلة</h2>
        </div>

        <div className="grid grid-cols-1 md:grid-cols-3 gap-4">
          {/* SearchField */}
          <div className="rounded-xl border border-border bg-card p-4 space-y-3 shadow-2xs">
            <h3 className="text-xs font-bold text-foreground">حقل البحث مع اختصار [F2]</h3>
            <SearchField
              value={searchValue}
              onChange={setSearchValue}
              placeholder="ابحث بالاسم أو الباركود..."
            />
            <p className="text-[11px] text-muted-foreground">القيمة المدخلة: {searchValue || '—'}</p>
          </div>

          {/* Static Combobox */}
          <div className="rounded-xl border border-border bg-card p-4 space-y-3 shadow-2xs">
            <h3 className="text-xs font-bold text-foreground">قائمة ثابتة (Local Combobox)</h3>
            <Combobox
              options={STATIC_DRUG_OPTIONS}
              value={selectedFormOption}
              onChange={setSelectedFormOption}
              placeholder="اختر الشكل الدوائي..."
            />
            <p className="text-[11px] text-muted-foreground">المحدد: {selectedFormOption || '—'}</p>
          </div>

          {/* Async Combobox */}
          <div className="rounded-xl border border-border bg-card p-4 space-y-3 shadow-2xs">
            <h3 className="text-xs font-bold text-foreground">بحث خادم غير متزامن (Async Search)</h3>
            <Combobox
              asyncSearch={handleAsyncSearch}
              value={asyncComboboxValue}
              onChange={setAsyncComboboxValue}
              placeholder="ابحث في قاعدة بيانات الأدوية..."
              searchPlaceholder="اكتب للبحث غير المتزامن..."
            />
            <p className="text-[11px] text-muted-foreground">المحدد: {asyncComboboxValue || '—'}</p>
          </div>
        </div>

        {/* Barcode Scanner Input */}
        <div className="rounded-xl border border-border bg-card p-4 space-y-3 shadow-2xs">
          <h3 className="text-xs font-bold text-foreground">محاكي ماسح الباركود الصيدلاني (Keyboard Wedge)</h3>
          <BarcodeScanInput
            onScan={(code) => setScannedBarcode(code)}
            placeholder="امسح باركود بالماسح الضوئي أو اكتب واضغط Enter..."
          />
          {scannedBarcode && (
            <p className="text-xs font-mono text-success flex items-center gap-1.5 font-bold animate-in fade-in">
              <CheckCircle2 className="size-4" />
              <span>تم التقاط الكود: </span>
              <BidiText>{scannedBarcode}</BidiText>
            </p>
          )}
        </div>
      </section>

      {/* 4. Pharmacy Precision Displays */}
      <section className="space-y-4">
        <div className="flex items-center gap-2 border-b border-border pb-2">
          <Scan className="size-5 text-primary" />
          <h2 className="text-base font-bold text-foreground">مكونات العرض والتنسيق الصيدلاني الدقيق</h2>
        </div>

        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-4">
          {/* ExpiryBadge */}
          <div className="rounded-xl border border-border bg-card p-4 space-y-2.5 shadow-2xs">
            <h3 className="text-xs font-bold text-foreground">شارات الصلاحية الصيدلانية</h3>
            <div className="flex flex-col gap-1.5 items-start">
              <ExpiryBadge expiryDate="2028-05-31" />
              <ExpiryBadge expiryDate="2027-02-15" />
              <ExpiryBadge expiryDate="2026-12-10" />
              <ExpiryBadge expiryDate="2024-01-01" />
              <ExpiryBadge expiryDate="2026-02-31" />
            </div>
          </div>

          {/* PackQuantityDisplay */}
          <div className="rounded-xl border border-border bg-card p-4 space-y-2.5 shadow-2xs">
            <h3 className="text-xs font-bold text-foreground">تفكيك العلب والأشرطة (معامل التجزئة)</h3>
            <div className="space-y-2">
              <div><PackQuantityDisplay totalUnits={25} unitsPerBox={3} /></div>
              <div><PackQuantityDisplay totalUnits={3} unitsPerBox={3} minThreshold={5} /></div>
              <div><PackQuantityDisplay totalUnits={0} unitsPerBox={2} /></div>
            </div>
          </div>

          {/* MoneyDisplay */}
          <div className="rounded-xl border border-border bg-card p-4 space-y-2.5 shadow-2xs">
            <h3 className="text-xs font-bold text-foreground">عرض المبالغ (حساب نصي دون تعويم)</h3>
            <div className="space-y-1.5">
              <div><MoneyDisplay value="1250.75" size="lg" /></div>
              <div><MoneyDisplay value="135.00" originalValue="150.00" discountPercent={10} size="md" /></div>
              <div><MoneyDisplay value={0} size="sm" /></div>
              <div><MoneyDisplay value={null} size="sm" /></div>
            </div>
          </div>

          {/* BatchDisplay */}
          <div className="rounded-xl border border-border bg-card p-4 space-y-2.5 shadow-2xs">
            <h3 className="text-xs font-bold text-foreground">التشغيلة والصلاحية المزدوجة</h3>
            <BatchDisplay batchNumber="BCH-2026-9041" expiryDate="2027-09-30" />
          </div>
        </div>
      </section>

      {/* 5. Production DataTable with Live Simulation Controls */}
      <section className="space-y-4">
        <div className="flex flex-wrap items-center justify-between gap-3 border-b border-border pb-2">
          <div className="flex items-center gap-2">
            <Layers className="size-5 text-primary" />
            <h2 className="text-base font-bold text-foreground">جدول البيانات الصيدلاني (DataTable)</h2>
          </div>

          <div className="flex items-center gap-2 flex-wrap">
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => {
                setIsLoadingGrid(!isLoadingGrid)
              }}
            >
              {isLoadingGrid ? 'إيقاف التحميل' : 'محاكاة التحميل'}
            </Button>

            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => {
                setShowEmptyGrid(!showEmptyGrid)
                setShowErrorGrid(false)
              }}
            >
              {showEmptyGrid ? 'استعادة البيانات' : 'حالة الفراغ التام'}
            </Button>

            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => {
                setIsFilteredGrid(!isFilteredGrid)
                setShowEmptyGrid(false)
                setShowErrorGrid(false)
              }}
            >
              {isFilteredGrid ? 'إلغاء الفلتر التجريبي' : 'حالة فراغ الفلتر'}
            </Button>

            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => {
                setShowErrorGrid(!showErrorGrid)
                setShowEmptyGrid(false)
              }}
            >
              {showErrorGrid ? 'إخفاء الخطأ' : 'محاكاة خطأ الخادم'}
            </Button>
          </div>
        </div>

        {/* FilterBar demonstration */}
        <FilterBar
          searchInput={
            <SearchField
              value={searchValue}
              onChange={setSearchValue}
              placeholder="فلترة الأصناف المعروضة..."
              className="max-w-xs"
            />
          }
          activeFilterCount={isFilteredGrid ? 1 : 0}
          onResetFilters={() => setIsFilteredGrid(false)}
        />

        {/* DataTable */}
        <DataTable
          columns={columns}
          data={tableData}
          isLoading={isLoadingGrid}
          error={showErrorGrid ? 'تعذر جلب أصناف الصيدلية من قاعدة البيانات' : null}
          onRetry={() => setShowErrorGrid(false)}
          sort={sort}
          onSortChange={setSort}
          isFiltered={isFilteredGrid}
          emptyTitle="لا توجد أصناف في هذا القسم"
          emptyDescription="لم يتم العثور على أي أدوية مسجلة حالياً."
          onResetFilters={() => setIsFilteredGrid(false)}
          onRowClick={(row) => {
            setSelectedProduct(row)
            setIsDetailDrawerOpen(true)
          }}
          getRowId={(row) => row.id}
        />

        {/* Server-side Pagination Mapping Bar */}
        <Pagination
          pageIndex={pageIndex}
          pageSize={pageSize}
          totalCount={totalFilteredCount}
          onPageChange={setPageIndex}
          onPageSizeChange={(newSize) => {
            setPageSize(newSize)
            setPageIndex(0)
          }}
          pageSizeOptions={[2, 4, 10]}
        />
        <div className="flex items-center gap-2 text-[11px] text-muted-foreground font-mono">
          <Info className="size-3 text-info" />
          <span>مطابقة الخادم (C# PageRequest): </span>
          <span>Page = {backendPageRequest.page}</span>
          <span>، PageSize = {backendPageRequest.pageSize}</span>
        </div>
      </section>

      {/* 6. Form Field and Section Foundation */}
      <section className="space-y-4">
        <div className="flex items-center gap-2 border-b border-border pb-2">
          <Sparkles className="size-5 text-primary" />
          <h2 className="text-base font-bold text-foreground">بناء النماذج الصيدلانية (Forms & Accessibility)</h2>
        </div>

        <FormSection
          title="بيانات الصنف الأساسية"
          description="تسجيل وتعديل بيانات الدواء مع التحقق التلقائي والربط الإمكاناتي."
          icon={<Package className="size-4" />}
        >
          <div className="grid grid-cols-1 md:grid-cols-2 gap-4">
            <FormField
              label="اسم الصنف التجاري"
              required={true}
              hint="الاسم كما يظهر على العلبة الخارجية"
              error={formHasError ? 'يرجى إدخال اسم الصنف بشكل صحيح' : undefined}
            >
              <Input
                value={formDrugName}
                onChange={(e) => setFormDrugName(e.target.value)}
                placeholder="أدخل اسم الصنف..."
                error={formHasError}
              />
            </FormField>

            <FormField
              label="الشكل الدوائي"
              required={true}
              hint="تصنيف الجرعة والاستخدام"
            >
              <Combobox
                options={STATIC_DRUG_OPTIONS}
                value={selectedFormOption}
                onChange={setSelectedFormOption}
              />
            </FormField>
          </div>

          <div className="flex items-center gap-2 pt-2">
            <Button
              type="button"
              variant="outline"
              size="sm"
              onClick={() => setFormHasError(!formHasError)}
            >
              {formHasError ? 'إلغاء خطأ التحقق' : 'تجربة خطأ التحقق (Validation Error)'}
            </Button>
          </div>

          <FormActions
            submitLabel="حفظ بيانات الصنف"
            cancelLabel="تراجع"
            submitHotkey="F9"
            onCancel={() => {}}
            onSubmit={() => setIsConfirmPrimaryOpen(true)}
          />
        </FormSection>
      </section>

      {/* 7. Overlays & Dialogs */}
      <section className="space-y-4">
        <div className="flex items-center gap-2 border-b border-border pb-2">
          <AlertTriangle className="size-5 text-primary" />
          <h2 className="text-base font-bold text-foreground">النوافذ التفاعلية والأدراج (Overlays)</h2>
        </div>

        <div className="flex flex-wrap gap-3">
          <Button variant="destructive" onClick={() => setIsConfirmDangerOpen(true)}>
            تأكيد حذف (Confirm Danger)
          </Button>

          <Button variant="default" onClick={() => setIsConfirmPrimaryOpen(true)}>
            تأكيد اعتماد (Confirm Primary)
          </Button>

          <Button variant="outline" onClick={() => setIsModalDialogOpen(true)}>
            نافذة حوار منبثقة (Dialog)
          </Button>
        </div>

        {/* Danger Confirm Dialog */}
        <ConfirmDialog
          open={isConfirmDangerOpen}
          onOpenChange={setIsConfirmDangerOpen}
          variant="danger"
          title="تأكيد حذف صنف من المخزن"
          message="هل أنت متأكد من حذف هذا الدواء نهائياً؟ لن يمكن التراجع عن هذا الإجراء."
          onConfirm={() => setIsConfirmDangerOpen(false)}
          confirmLabel="نعم، احذف الصنف"
        />

        {/* Primary Confirm Dialog */}
        <ConfirmDialog
          open={isConfirmPrimaryOpen}
          onOpenChange={setIsConfirmPrimaryOpen}
          variant="primary"
          title="تأكيد حفظ بيانات الصنف"
          message="سيتم تحديث أسعار الجمهور وتكلفة الشراء في جميع فروع الصيدلية."
          onConfirm={() => setIsConfirmPrimaryOpen(false)}
          confirmLabel="نعم، احفظ [F9]"
        />

        {/* Standard Modal Dialog */}
        <Dialog open={isModalDialogOpen} onOpenChange={setIsModalDialogOpen} titleId="demo-modal-title">
          <DialogHeader onClose={() => setIsModalDialogOpen(false)}>
            <DialogTitle id="demo-modal-title">نافذة حوار مخصصة</DialogTitle>
          </DialogHeader>
          <DialogContent>
            <p className="text-sm text-foreground/80 leading-relaxed">
              هذه نافذة حوار منبثقة محصورة التركيز (Focus-trapped) تدعم الإغلاق بمفتاح Escape أو النقر خارج الإطار،
              مع قفل تمرير الصفحة وإعادة التركيز للعنصر الذي قام بفتحها.
            </p>
          </DialogContent>
          <DialogFooter>
            <DialogCancelButton onClick={() => setIsModalDialogOpen(false)}>
              إغلاق
            </DialogCancelButton>
            <Button variant="default" onClick={() => setIsModalDialogOpen(false)}>
              موافق
            </Button>
          </DialogFooter>
        </Dialog>

        {/* 360-Degree Detail Drawer */}
        <DetailDrawer
          open={isDetailDrawerOpen}
          onOpenChange={setIsDetailDrawerOpen}
          title={selectedProduct?.name ?? 'بطاقة الصنف'}
          subtitle={selectedProduct ? `كود الصنف: ${selectedProduct.code}` : undefined}
          status={
            selectedProduct ? (
              <Badge variant="teal" size="sm">
                نشط
              </Badge>
            ) : undefined
          }
          actions={
            <div className="flex items-center gap-2">
              <Button variant="outline" size="sm" onClick={() => setIsDetailDrawerOpen(false)}>
                إغلاق الدرج
              </Button>
              <Button variant="default" size="sm" onClick={() => setIsDetailDrawerOpen(false)}>
                تعديل الصنف
              </Button>
            </div>
          }
        >
          {selectedProduct && (
            <div className="space-y-6 text-sm">
              <Alert variant="info">
                <AlertTitle>معاينة تفاصيل الصنف دون مغادرة الصفحة</AlertTitle>
                <AlertDescription>
                  يسمح الدرج الجانبي بفحص بطاقة الصنف وتشغيلاته وحركة مبيعاته مع الحفاظ على حالة الجدول والتمرير.
                </AlertDescription>
              </Alert>

              <div className="grid grid-cols-2 gap-4 rounded-xl border border-border p-4 bg-muted/20">
                <div>
                  <span className="text-xs text-muted-foreground block">سعر الجمهور:</span>
                  <MoneyDisplay value={selectedProduct.publicPrice} size="lg" />
                </div>
                <div>
                  <span className="text-xs text-muted-foreground block">سعر الشراء:</span>
                  <MoneyDisplay value={selectedProduct.costPrice} size="lg" />
                </div>
              </div>

              <div className="space-y-2">
                <h4 className="text-xs font-bold text-foreground">بيانات التشغيلة والصلاحية:</h4>
                <BatchDisplay
                  batchNumber={selectedProduct.batchNumber}
                  expiryDate={selectedProduct.expiryDate}
                />
              </div>

              <div className="space-y-2">
                <h4 className="text-xs font-bold text-foreground">شركة التوزيع / المورد:</h4>
                <p className="text-foreground/90 font-medium">{selectedProduct.supplier}</p>
              </div>
            </div>
          )}
        </DetailDrawer>
      </section>
    </div>
  )
}
