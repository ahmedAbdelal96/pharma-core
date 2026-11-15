# معمارية مكونات الواجهة الأمامية في PharmaCore

> يستند هذا الدليل إلى العقد المعماري المعتمد للمنصة:  
> `docs/architecture/PHARMACY_PLATFORM_ARCHITECTURE_AND_STRUCTURE.md`  
> والتقنيات الفعلية للمشروع: React 19 + TypeScript + Vite + Tailwind CSS v4 + shadcn/ui + TanStack Query v5 + React Router 7.

---

## 1. الهيكل المعتمد لمجلدات الواجهة (`frontend/src/`)

```text
frontend/src/
├── app/                              # النواة التكوينية العامة للتطبيق
│   ├── layouts/                      # الإطار العام والترويسة والتذييل (AppLayout.tsx)
│   ├── providers/                    # المزودات العامة (AppProviders, QueryProvider)
│   └── router/                       # تجميع مسارات التطبيق (routes.tsx)
├── modules/                          # الموديولات الوظيفية المستقلة
│   ├── platform/                     # موديول حالة المنصة الفنية الحالية
│   ├── auth/                         # المصادقة والمستخدمين والصلاحيات
│   ├── products/                     # كتالوج الأدوية والمواد الفعالة والأشكال
│   ├── inventory/                    # المخزون والأرصدة والتشغيلات وتواريخ الصلاحية
│   ├── sales/                        # نقطة البيع والكاشير والفواتير والمرتجعات
│   ├── purchases/                    # فواتير المشتريات والموردين واستلام البضاعة
│   └── reports/                      # التقارير التحليلية والمالية والنواقص والرواكد
├── common/                           # الأجزاء العامة المشتركة فقط
│   ├── api/                          # عميل HTTP الموحد (api-client.ts, api-error.ts)
│   ├── components/                   # مكونات عامة
│   │   └── ui/                       # مكونات shadcn/ui الأساسية (button, alert, skeleton, etc.)
│   ├── guards/                       # حراس المسارات والصلاحيات
│   ├── hooks/                        # الـ Hooks العامة المستقلة
│   ├── types/                        # الأنواع المشتركة العامة (api.types.ts)
│   └── utils/                        # الدوال المساعدة العامة (cn.ts)
├── App.tsx                           # المكون الجذري للتطبيق
├── main.tsx                          # نقطة الدخول التمهيدية لـ React
└── index.css                         # استيرادات Tailwind v4 وتعاريف الـ Theme والألوان
```

---

## 2. الهيكل الداخلي لكل موديول (`modules/<name>/`)

كل موديول يمتلك ملفاته الخاصة بالكامل ولا يرمي ملفاته في المجلدات العامة:

```text
modules/products/
├── pages/
│   ├── ProductsPage.tsx              # الصفحة الرئيسية للموديول (تجميع Hooks ومكونات)
│   └── ProductDetailsPage.tsx        # صفحة تفاصيل الدواء والتشغيلات
├── components/
│   ├── ProductsTable.tsx             # جدول عرض الأصناف
│   ├── ProductFiltersBar.tsx         # شريط الفلترة والبحث
│   └── ProductFormDrawer.tsx         # درج إضافة / تعديل الصنف
├── hooks/
│   ├── useProducts.ts                # استعلام قائمة الأدوية عبر TanStack Query
│   └── useProduct.ts                 # استعلام دواء محدد
├── services/
│   └── products.api.ts               # استدعاءات API المكتوبة بالأنواع الصارمة
├── types/
│   └── product.types.ts              # تعريفات الأنواع و DTOs الخاصة بالأدوية
├── routes.tsx                        # تعريف المسارات الخاصة بالموديول
└── index.ts                          # التصديرات العامة المصرح باستيرادها خارجياً
```

### قواعد الملكية والاستيراد الصارمة:
1. **منع الاستيراد العميق العشوائي (No Deep Cross-Module Imports):**
   - يمنع أن يستورد موديول `sales` مكوناً داخلياً من عمق `modules/inventory/components/InternalWidget.tsx`.
   - التبادل بين الموديولات يتم فقط عبر العقود المعتمدة في `index.ts` للموديول أو عبر المكونات المشتركة في `common/`.
2. **الصفحات رشيقة (Thin Pages):**
   - وظيفة الـ Page في `pages/` هي فقط التنسيق والربط بين الـ Hooks المخصصة والمكونات المرئية، ولا تحتوي على منطق حسابي معقد أو استدعاءات `fetch` مباشرة.

---

## 3. التعامل مع البيانات وحالة الخادم (TanStack Query)

1. **مفاتيح استعلامات واضحة ومنظمة (Predictable Query Keys):**
   ```typescript
   export const productKeys = {
     all: ['products'] as const,
     lists: () => [...productKeys.all, 'list'] as const,
     list: (filters: ProductFilters) => [...productKeys.lists(), filters] as const,
     details: () => [...productKeys.all, 'detail'] as const,
     detail: (id: string) => [...productKeys.details(), id] as const,
   }
   ```
2. **استخدام عميل الـ API الموحد (`apiClient`):**
   ```typescript
   // داخل services/products.api.ts
   import { apiClient } from '@/common/api/api-client'
   import type { PagedResult, ProductDto } from '../types/product.types'

   export const productsApi = {
     getList: (params: ProductFilterParams) =>
       apiClient.get<PagedResult<ProductDto>>(`/products?${new URLSearchParams(params as any)}`),
   }
   ```
3. **تحديث البيانات وإلغاء الصلاحية الفورية (Invalidation):**
   - عند إجراء أي تعديل (صرف فاتورة، استلام بضاعة، تعديل رصيد)، يتم استدعاء `queryClient.invalidateQueries` للمفاتيح المعنية فوراً لضمان تحديث الأرصدة والشاشات الأخرى.

---

## 4. مكونات التصميم المشتركة (Tailwind v4 + shadcn/ui)

1. **الاستيراد عبر المسار المستعار `@/common/components/ui/`:**
   - جميع مكونات الأساس البصري (`Button`, `Alert`, `Skeleton`, `Input`, `Dialog`, إلخ) تقع في `@/common/components/ui/`.
2. **دالة الدمج `cn`:**
   - تستخدم دالة `cn` في `@/common/utils/cn.ts` لدمج فئات Tailwind مع `clsx` و `tailwind-merge`.
3. **التصميم المتجاوب والمريح للبصر:**
   - التباين العالي: استخدام درجات السليت الصريحة (`text-slate-950`, `bg-slate-50`, `border-slate-200`) مع اللون الأخضر التيل المميز لـ PharmaCore (`bg-teal-700`, `text-teal-800`).
