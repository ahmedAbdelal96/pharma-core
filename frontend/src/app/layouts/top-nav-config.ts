import type { LucideIcon } from 'lucide-react'
import {
  Activity,
  AlertTriangle,
  ArrowLeftRight,
  Boxes,
  CalendarClock,
  ClipboardCheck,
  ClipboardList,
  FileSpreadsheet,
  KeyRound,
  LayoutDashboard,
  ListChecks,
  PackageSearch,
  Scale,
  Settings,
  Shield,
  SlidersHorizontal,
  Truck,
  UserRound,
  Users,
  Warehouse,
  ShoppingCart,
  Building2,
  FileText,
  FileScan,
  ScanBarcode,
  WalletCards,
  ChartNoAxesCombined,
} from 'lucide-react'

export interface MegaMenuItem {
  readonly id: string
  readonly title: string
  readonly path: string
  readonly description?: string
  readonly icon: LucideIcon
  readonly permission?: string
  readonly hotkey?: string
}

export interface MegaMenuColumn {
  readonly id: string
  readonly title: string
  readonly items: readonly MegaMenuItem[]
}

export interface TopNavModule {
  readonly id: string
  readonly title: string
  readonly icon: LucideIcon
  readonly directPath?: string
  readonly permission?: string
  readonly permissionSetsAnyOf?: readonly (readonly string[])[]
  readonly columns?: readonly MegaMenuColumn[]
}

const TOP_NAV_MODULE_DEFINITIONS: readonly TopNavModule[] = [
  { id: 'reports', title: 'التقارير', icon: ChartNoAxesCombined, directPath: '/reports', permissionSetsAnyOf: [['reports.owner-alerts.view'], ['reports.operational.view', 'sales.receipt.reprint'], ['reports.operational.view', 'inventory.stock.view', 'inventory.stores.view'], ['reports.migration.view', 'sales.receipt.reprint', 'employees.list.view']] },
  {
    id: 'sales',
    title: 'البيع والتحصيل',
    icon: ScanBarcode,
    columns: [
      { id: 'sales-pos', title: 'البيع اليومي', items: [
        { id: 'sales-screen', title: 'شاشة البيع', path: '/sales', description: 'بيع سريع بالباركود مع مراجعة السعر والمخزون قبل الترحيل', icon: ScanBarcode, permission: 'sales.pos.access', hotkey: 'F9' },
        { id: 'sales-invoices', title: 'فواتير البيع', path: '/sales/invoices', description: 'عرض الفواتير المرحلة ومحاولات طباعة الإيصال', icon: FileText, permission: 'sales.receipt.reprint' },
        { id: 'sales-returns', title: 'مرتجعات البيع', path: '/sales/returns', description: 'مراجعة أهلية المرتجع قبل رد المخزون أو المبلغ', icon: ArrowLeftRight, permission: 'sales.return' },
      ] },
      { id: 'sales-directory', title: 'دليل العملاء', items: [{ id: 'sales-customers', title: 'العملاء', path: '/customers', description: 'هوية العميل وحدود الآجل المعتمدة', icon: Users, permission: 'customers.view' }] },
      { id: 'sales-financial', title: 'الحسابات المالية', items: [{ id: 'financial-accounts', title: 'الأدراج والحسابات', path: '/financial-accounts', description: 'أدراج النقدية ومحافظ إنستا باي والدفع الإلكتروني', icon: WalletCards, permission: 'cash.balances.view' }, { id: 'financial-operations', title: 'الخزنة والتحصيل', path: '/financial-operations', description: 'تحصيل العملاء وسداد الموردين وحركات النقدية والأرصدة الافتتاحية', icon: WalletCards, permission: 'cash.balances.view' }, { id: 'financial-shifts', title: 'ورديات الكاشير', path: '/financial-shifts', description: 'فتح الدرج والعد عند التقفيل ومراجعة الفروق', icon: WalletCards, permission: 'cash.balances.view' }, { id: 'financial-documents', title: 'المصروفات والإيرادات', path: '/financial-documents', description: 'مستندات مصنفة وتذكيرات دورية بدون خصم تلقائي', icon: WalletCards, permission: 'cash.summary.view' }, { id: 'financial-history', title: 'حركات مالية قديمة', path: '/financial-history', description: 'بحث ومطابقة الحركات المالية القديمة دون التأثير على الأرصدة', icon: WalletCards, permission: 'cash.balances.view' }] },
    ],
  },
  {
    id: 'purchases',
    title: 'المشتريات',
    icon: ShoppingCart,
    columns: [
      {
        id: 'purchases-docs',
        title: 'المشتريات',
        items: [
          {
            id: 'purchases-list',
            title: 'فواتير المشتريات',
            path: '/purchases',
            description: 'استعراض فواتير التوريد وحالات الاستلام والاعتماد',
            icon: FileText,
            permission: 'purchases.view',
          },
          {
            id: 'purchase-orders',
            title: 'طلبية النواقص المجمعة',
            path: '/purchase-orders',
            description: 'تجميع النواقص حسب المورد والاستلام الجزئي أو الكامل',
            icon: ClipboardList,
            permission: 'purchases.view',
          },
          {
            id: 'purchases-new',
            title: 'فاتورة شراء جديدة',
            path: '/purchases/new',
            description: 'إدخال أصناف فاتورة جديدة، وحدات الشراء، والبونص',
            icon: ShoppingCart,
            permission: 'purchases.create',
          },
        ],
      },
      {
        id: 'purchases-suppliers',
        title: 'الموردون',
        items: [
          {
            id: 'suppliers-list',
            title: 'الموردون وشركات التوزيع',
            path: '/suppliers',
            description: 'إدارة شركات التوزيع، بيانات التواصل، وقوائم الأصناف',
            icon: Building2,
            permission: 'suppliers.view',
          },
        ],
      },
    ],
  },
  {
    id: 'inventory',
    title: 'المخزون',
    icon: Boxes,
    columns: [
      {
        id: 'inventory-ops',
        title: 'حركات يومية',
        items: [
          {
            id: 'inventory-shortages',
            title: 'النواقص',
            path: '/inventory/shortages',
            description: 'مراجعة الأصناف تحت الحد وتجهيز مسودة شراء بدون ترحيل مخزون',
            icon: AlertTriangle,
            permission: 'inventory.shortage.view',
          },
          {
            id: 'inventory-stock',
            title: 'الأرصدة والمخزون',
            path: '/inventory/stock',
            description: 'استعراض كميات الأدوية المتاحة وتفاصيل العبوات',
            icon: Boxes,
            permission: 'inventory.stock.view',
          },
          {
            id: 'inventory-movements',
            title: 'حركات المخزن',
            path: '/inventory/movements',
            description: 'تتبع الحركات الواردة والصادرة والأثر المخزني',
            icon: ArrowLeftRight,
            permission: 'inventory.history.view',
          },
          {
            id: 'inventory-adjustments',
            title: 'تسوية رصيد صنف',
            path: '/inventory/adjustments',
            description: 'تسجيل عجز أو زيادة أو كسر في الأدوية',
            icon: SlidersHorizontal,
            permission: 'inventory.stock.adjust',
          },
          {
            id: 'inventory-transfers',
            title: 'التحويل بين المخازن',
            path: '/inventory/transfers',
            description: 'نقل كميات بين الأفرع والمخازن مع إمكانية العكس',
            icon: Truck,
            permission: 'inventory.transfer.create',
          },
        ],
      },
      {
        id: 'inventory-audit',
        title: 'الجرد والرقابة',
        items: [
          {
            id: 'inventory-counts',
            title: 'جلسات الجرد',
            path: '/inventory/counts',
            description: 'إنشاء ومراجعة جلسات الجرد واعتماد الفروقات',
            icon: ClipboardCheck,
            permission: 'inventory.count.view',
          },
          {
            id: 'inventory-reconciliation',
            title: 'مطابقة الأرصدة',
            path: '/inventory/reconciliation',
            description: 'متابعة بوابات القرارات ومطابقة الرصيد القديم والحديث',
            icon: Scale,
            permission: 'inventory.reconcile',
          },
          {
            id: 'inventory-expiry',
            title: 'الصلاحية والتشغيلات',
            path: '/inventory/expiry',
            description: 'متابعة تواريخ انتهاء الأدوية وأرقام التشغيلات',
            icon: CalendarClock,
            permission: 'inventory.stock.view',
          },
        ],
      },
      {
        id: 'inventory-setup',
        title: 'المخازن والأرصدة',
        items: [
          {
            id: 'inventory-stores',
            title: 'المخازن والفروع',
            path: '/inventory/stores',
            description: 'إدارة المخزن الرئيسي ورفوف البيع السريع وتفعيلها',
            icon: Warehouse,
            permission: 'inventory.stores.view',
          },
          {
            id: 'inventory-opening',
            title: 'رصيد افتتاحي',
            path: '/inventory/opening-balances',
            description: 'إدخال وتدقيق واعتماد أرصدة البداية للمستودع',
            icon: FileSpreadsheet,
            permission: 'inventory.reconcile',
          },
        ],
      },
    ],
  },
  {
    id: 'catalog',
    title: 'الأصناف',
    icon: PackageSearch,
    directPath: '/products',
    permission: 'products.catalog.view',
  },
  {
    id: 'employees',
    title: 'الموظفون',
    icon: UserRound,
    directPath: '/employees',
    permission: 'employees.list.view',
  },
  {
    id: 'identity-access',
    title: 'الهوية والأمان',
    icon: Shield,
    columns: [
      {
        id: 'identity-users-roles',
        title: 'الحسابات والصلاحيات',
        items: [
          {
            id: 'identity-users',
            title: 'المستخدمون',
            path: '/identity/users',
            description: 'إدارة حسابات العاملين وحالات التجميد وكلمات السر',
            icon: Users,
            permission: 'identity.users.view',
          },
          {
            id: 'identity-roles',
            title: 'الأدوار والصلاحيات',
            path: '/identity/roles',
            description: 'توزيع الصلاحيات واستثناءات الحسابات المباشرة',
            icon: Shield,
            permission: 'identity.roles.view',
          },
        ],
      },
      {
        id: 'identity-audit-sessions',
        title: 'التدقيق والجلسات',
        items: [
          {
            id: 'identity-audit',
            title: 'سجل التدقيق والأثر الأمني',
            path: '/identity/audit',
            description: 'تتبع كافة التعديلات وعمليات النظام غير القابلة للحذف',
            icon: ClipboardList,
            permission: 'identity.audit.view',
          },
          {
            id: 'identity-sessions',
            title: 'جلسات الدخول النشطة',
            path: '/identity/sessions',
            description: 'مراقبة الجلسات الحالية وإلغاء الجلسات المشبوهة',
            icon: ListChecks,
          },
          {
            id: 'identity-me',
            title: 'حسابي وبياناتي',
            path: '/identity/me',
            description: 'تعديل كلمة السر وبيانات الدخول الخاصة بي',
            icon: KeyRound,
          },
        ],
      },
    ],
  },
  {
    id: 'platform-tools',
    title: 'النظام',
    icon: Activity,
    columns: [
      {
        id: 'platform-system',
        title: 'إعدادات النظام',
        items: [
          {
            id: 'system-settings',
            title: 'إعدادات الصيدلية والطباعة',
            path: '/settings/profile',
            description: 'بيانات الصيدلية، نماذج الفواتير والباركود',
            icon: Settings,
            permission: 'settings.profile.view',
          },
          {
            id: 'field-acceptance',
            title: 'القبول الميداني',
            path: '/platform/acceptance',
            description: 'جاهزية الجهاز والنسخ الاحتياطي والطابعات والماسح والتشغيل المتوازي',
            icon: ClipboardCheck,
            permission: 'platform.acceptance.view',
          },
          {
            id: 'owner-alerts',
            title: 'تنبيهات المالك',
            path: '/reports/alerts',
            description: 'صلاحية ونواقص وفواتير معلقة وفروق ورديات ونسخ احتياطي',
            icon: AlertTriangle,
            permission: 'reports.owner-alerts.view',
          },
          {
            id: 'duplicate-cleanup',
            title: 'تنضيف المكررات',
            path: '/duplicates',
            description: 'مراجعة الأصناف والعملاء والموردين المتشابهين من غير دمج تلقائي',
            icon: ListChecks,
            permission: 'duplicates.review',
          },
          {
            id: 'platform-logs',
            title: 'سجلات تشغيل المنصة',
            path: '/platform/logs',
            description: 'استعراض الأخطاء والرسائل التقنية اليومية',
            icon: Activity,
            permission: 'identity.audit.view',
          },
          // Dev-only component showcase (demo data); never in production nav.
          ...(import.meta.env.DEV
            ? [{
                id: 'platform-template',
                title: 'دليل المكونات والواجهات',
                path: '/template',
                description: 'معاينة عناصر التصميم القياسية للنظام',
                icon: LayoutDashboard,
                permission: 'settings.admin.manage',
              }]
            : []),
          {
            id: 'legacy-import',
            title: 'فحص النسخة القديمة',
            path: '/legacy-import',
            description: 'مراجعة نسخة قاعدة النظام القديم ومراحل تجهيز البيانات المدعومة',
            icon: FileScan,
            permission: 'legacy.staging.view',
          },
        ],
      },
    ],
  },
]

const TOP_NAV_MODULE_ORDER = [
  'catalog',
  'inventory',
  'sales',
  'purchases',
  'reports',
  'employees',
  'identity-access',
  'platform-tools',
] as const

const topNavOrder = new Map<string, number>(TOP_NAV_MODULE_ORDER.map((id, index): [string, number] => [id, index]))

export const TOP_NAV_MODULES: readonly TopNavModule[] = [...TOP_NAV_MODULE_DEFINITIONS].sort(
  (left, right) => (topNavOrder.get(left.id) ?? Number.MAX_SAFE_INTEGER) - (topNavOrder.get(right.id) ?? Number.MAX_SAFE_INTEGER),
)
