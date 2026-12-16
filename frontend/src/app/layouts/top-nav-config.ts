import type { LucideIcon } from 'lucide-react'
import {
  Activity,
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
  readonly columns?: readonly MegaMenuColumn[]
}

export const TOP_NAV_MODULES: readonly TopNavModule[] = [
  { id: 'reports', title: 'التقارير', icon: ChartNoAxesCombined, directPath: '/reports', permission: 'reports.operational.view' },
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
      { id: 'sales-financial', title: 'الأدراج والحسابات المالية', items: [{ id: 'financial-accounts', title: 'حسابات التحصيل والأدراج', path: '/financial-accounts', description: 'أدراج النقدية ومحافظ إنستا باي والدفع الإلكتروني', icon: WalletCards, permission: 'cash.balances.view' }, { id: 'financial-operations', title: 'تشغيل الخزنة والتحصيل', path: '/financial-operations', description: 'تحصيل العملاء وسداد الموردين وحركات النقدية والأرصدة الافتتاحية', icon: WalletCards, permission: 'cash.balances.view' }, { id: 'financial-history', title: 'الدليل المالي التاريخي', path: '/financial-history', description: 'بحث ومطابقة الحركات المالية القديمة دون التأثير على الأرصدة', icon: WalletCards, permission: 'cash.balances.view' }] },
    ],
  },
  {
    id: 'purchases',
    title: 'المشتريات والتوريد',
    icon: ShoppingCart,
    columns: [
      {
        id: 'purchases-docs',
        title: 'فواتير التوريد والمشتريات',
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
            id: 'purchases-new',
            title: 'تسجيل فاتورة شراء جديدة',
            path: '/purchases/new',
            description: 'إدخال أصناف فاتورة جديدة، وحدات الشراء، والبونص',
            icon: ShoppingCart,
            permission: 'purchases.create',
          },
        ],
      },
      {
        id: 'purchases-suppliers',
        title: 'شركات التوزيع والموردين',
        items: [
          {
            id: 'suppliers-list',
            title: 'دليل الموردين وشركات التوزيع',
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
        title: 'العمليات والحركات اليومية',
        items: [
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
            title: 'سجل حركات المخزن',
            path: '/inventory/movements',
            description: 'تتبع الحركات الواردة والصادرة والأثر المخزني',
            icon: ArrowLeftRight,
            permission: 'inventory.history.view',
          },
          {
            id: 'inventory-adjustments',
            title: 'تسوية رصيد الصنف',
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
        title: 'الجرد والرقابة المخزنية',
        items: [
          {
            id: 'inventory-counts',
            title: 'جلسات جرد الصيدلية',
            path: '/inventory/counts',
            description: 'إنشاء ومراجعة جلسات الجرد واعتماد الفروقات',
            icon: ClipboardCheck,
            permission: 'inventory.count.view',
          },
          {
            id: 'inventory-reconciliation',
            title: 'مطابقة الأرصدة والقرارات',
            path: '/inventory/reconciliation',
            description: 'متابعة بوابات القرارات ومطابقة الرصيد القديم والحديث',
            icon: Scale,
            permission: 'inventory.reconcile',
          },
          {
            id: 'inventory-expiry',
            title: 'الصلاحيات والتشغيلات',
            path: '/inventory/expiry',
            description: 'متابعة تواريخ انتهاء الأدوية وأرقام التشغيلات',
            icon: CalendarClock,
            permission: 'inventory.stock.view',
          },
        ],
      },
      {
        id: 'inventory-setup',
        title: 'التهيئة والأرصدة الافتتاحية',
        items: [
          {
            id: 'inventory-stores',
            title: 'دليل المخازن والفروع',
            path: '/inventory/stores',
            description: 'إدارة المخزن الرئيسي ورفوف البيع السريع وتفعيلها',
            icon: Warehouse,
            permission: 'inventory.stores.view',
          },
          {
            id: 'inventory-opening',
            title: 'تسجيل رصيد بداية يدوي',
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
    title: 'الأصناف والكتالوج',
    icon: PackageSearch,
    directPath: '/products',
  },
  {
    id: 'employees',
    title: 'الموظفون',
    icon: UserRound,
    directPath: '/employees',
  },
  {
    id: 'identity-access',
    title: 'الهوية والأمان',
    icon: Shield,
    columns: [
      {
        id: 'identity-users-roles',
        title: 'الحسابات والتراخيص',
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
        title: 'المراقبة والجلسات',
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
    title: 'النظام والمنصة',
    icon: Activity,
    columns: [
      {
        id: 'platform-system',
        title: 'إعدادات وتشغيل النظام',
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
            id: 'platform-status',
            title: 'حالة الخادم وقاعدة البيانات',
            path: '/platform',
            description: 'معاينة صحة الاتصال بقاعدة بيانات PostgreSQL',
            icon: Activity,
          },
          {
            id: 'platform-logs',
            title: 'سجلات تشغيل المنصة',
            path: '/platform/logs',
            description: 'استعراض الأخطاء والرسائل التقنية اليومية',
            icon: Activity,
            permission: 'identity.audit.view',
          },
          {
            id: 'platform-template',
            title: 'دليل المكونات والواجهات',
            path: '/template',
            description: 'معاينة عناصر التصميم القياسية للنظام',
            icon: LayoutDashboard,
          },
        ],
      },
    ],
  },
]
