import { useState } from 'react'
import { useParams, Link } from 'react-router-dom'
import { ArrowRight, Building2, Phone, MapPin, Plus, Package, Edit2 } from 'lucide-react'
import { Button } from '@/common/components/ui/button'
import { DataTable } from '@/common/components/data-table/data-table'
import { Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useSupplier, useSupplierAssociations } from '../hooks/usePurchases'
import type { SupplierAssociation } from '../types/purchases.types'
import { SupplierDialog } from '../components/SupplierDialog'
import { SupplierAssociationDialog } from '../components/SupplierAssociationDialog'
import { useCurrentUser } from '@/modules/identity'
import { useProducts } from '@/modules/products-catalog'
import { MoneyDisplay } from '@/common/components/pharmacy/money-display'
import { cn } from '@/common/utils/cn'

export function SupplierDetailPage() {
  const { id } = useParams<{ id: string }>()
  const [page, setPage] = useState(1)
  const [pageSize] = useState(25)
  const [isSupplierDialogOpen, setIsSupplierDialogOpen] = useState(false)
  const [isAssociationDialogOpen, setIsAssociationDialogOpen] = useState(false)
  const [editingAssociation, setEditingAssociation] = useState<SupplierAssociation | null>(null)

  const { data: user } = useCurrentUser()
  const canEditSupplier = user?.permissions.includes('suppliers.edit') ?? false
  const canEditAssociations = user?.permissions.includes('suppliers.associations.edit') ?? false

  const { data: supplier, isLoading: isLoadingSupplier } = useSupplier(id)
  const { data: associationsData, isLoading: isLoadingAssociations } = useSupplierAssociations(id, { page, pageSize })
  const { data: productsData } = useProducts({ page: 1, pageSize: 200, search: '' })

  const getProductName = (catalogProductId: string) => {
    return productsData?.items.find((p) => p.id === catalogProductId)?.nameAr ?? 'صنف غير معروف'
  }

  const columns: ColumnDef<SupplierAssociation>[] = [
    {
      id: 'product',
      header: 'اسم الصنف الدوائي',
      cell: ({ row }) => (
        <div className="flex items-center gap-2">
          <Package className="size-4 text-primary shrink-0" />
          <span className="text-xs font-bold text-foreground">{getProductName(row.catalogProductId)}</span>
        </div>
      ),
    },
    {
      id: 'supplierProductCode',
      header: 'كود الصنف عند المورد',
      cell: ({ row }) => (
        <span className="font-mono text-xs text-muted-foreground" dir="ltr">
          {row.supplierProductCode || '—'}
        </span>
      ),
    },
    {
      id: 'lastBuyPrice',
      header: 'آخر سعر شراء',
      cell: ({ row }) => (
        <div className="space-y-1">
          {row.lastBuyPrice !== null && row.lastBuyPrice !== undefined ? <MoneyDisplay value={row.lastBuyPrice} /> : <span className="text-muted-foreground text-xs">—</span>}
          {row.legacySourceId && <p className="max-w-48 text-[10px] text-amber-700">دليل المصدر: شراء {row.legacyBuyPriceRaw ?? '—'} · ضريبة {row.legacyTaxPriceRaw ?? '—'} · بيع {row.legacySellPriceRaw ?? '—'} · خصومات {[row.legacyDiscount1Raw, row.legacyDiscount2Raw, row.legacyDiscount3Raw].filter(Boolean).join(' / ') || '—'} (غير معتمد كسعر حالي)</p>}
        </div>
      ),
    },
    {
      id: 'status',
      header: 'حالة التوريد',
      cell: ({ row }) => (
        <span
          className={cn(
            'rounded-full border px-2 py-0.5 text-[11px] font-bold',
            row.isActive
              ? 'bg-emerald-50 text-emerald-700 border-emerald-200'
              : 'bg-muted text-muted-foreground border-border'
          )}
        >
          {row.isActive ? 'متاح ومفعل' : 'معطل'}
        </span>
      ),
    },
    {
      id: 'notes',
      header: 'ملاحظات',
      cell: ({ row }) => (
      <span className="text-xs text-muted-foreground truncate max-w-xs block">
          {row.legacyReviewReason || row.notes || '—'}
        </span>
      ),
    },
    {
      id: 'actions',
      header: 'إجراءات',
      cell: ({ row }) => (
        canEditAssociations && (
          <Button
            variant="ghost"
            size="sm"
            className="size-8 p-0"
            title="تعديل ربط الصنف"
            onClick={() => {
              setEditingAssociation(row)
              setIsAssociationDialogOpen(true)
            }}
          >
            <Edit2 className="size-4 text-muted-foreground" />
          </Button>
        )
      ),
    },
  ]

  if (isLoadingSupplier) {
    return (
      <div className="flex items-center justify-center p-12 text-sm text-muted-foreground">
        جاري تحميل بيانات شركة التوزيع...
      </div>
    )
  }

  if (!supplier) {
    return (
      <div className="rounded-xl border border-destructive/20 bg-destructive/10 p-6 text-center text-sm font-bold text-destructive">
        شركة التوزيع المطلوبة غير موجودة.
      </div>
    )
  }

  return (
    <div className="space-y-6" dir="rtl">
      {/* Back button & Title */}
      <div className="flex items-center justify-between border-b border-border pb-4">
        <div className="flex items-center gap-3">
          <Link to="/suppliers">
            <Button variant="outline" size="sm" className="size-8 p-0" title="العودة لقائمة الموردين">
              <ArrowRight className="size-4" />
            </Button>
          </Link>
          <div>
            <div className="flex items-center gap-2.5">
              <h1 className="text-xl font-black text-foreground">{supplier.nameAr}</h1>
              <span className="font-mono text-xs font-bold text-muted-foreground bg-muted px-2 py-0.5 rounded border border-border">
                {supplier.code}
              </span>
            </div>
            {supplier.nameEn && <p className="text-xs text-muted-foreground font-mono mt-0.5" dir="ltr">{supplier.nameEn}</p>}
          </div>
        </div>

        {canEditSupplier && (
          <Button
            variant="outline"
            size="sm"
            onClick={() => setIsSupplierDialogOpen(true)}
            className="flex items-center gap-1.5 font-bold"
          >
            <Edit2 className="size-4" />
            <span>تعديل بيانات المورد</span>
          </Button>
        )}
      </div>

      {/* Supplier Profile Card */}
      <div className="grid grid-cols-1 md:grid-cols-3 gap-4 bg-white dark:bg-card p-4 rounded-xl border border-border shadow-xs">
        <div className="flex items-start gap-3">
          <div className="flex size-9 shrink-0 items-center justify-center rounded-lg bg-primary/10 text-primary border border-primary/20">
            <Building2 className="size-5" />
          </div>
          <div>
            <span className="text-[11px] font-semibold text-muted-foreground">حالة المورد</span>
            <p className="text-xs font-bold text-foreground mt-0.5">
              {supplier.lifecycle === 'Active' ? 'معتمد للتوريد والتعامل' : supplier.lifecycle === 'Inactive' ? 'غير نشط' : 'محظور'}
            </p>
          </div>
        </div>

        <div className="flex items-start gap-3">
          <div className="flex size-9 shrink-0 items-center justify-center rounded-lg bg-primary/10 text-primary border border-primary/20">
            <Phone className="size-5" />
          </div>
          <div>
            <span className="text-[11px] font-semibold text-muted-foreground">رقم الهاتف</span>
            <p className="text-xs font-bold text-foreground mt-0.5" dir="ltr">
              {[supplier.mobile, supplier.telephone].filter(Boolean).join(' · ') || supplier.phone || 'غير مسجل'}
            </p>
          </div>
        </div>

        <div className="flex items-start gap-3">
          <div className="flex size-9 shrink-0 items-center justify-center rounded-lg bg-primary/10 text-primary border border-primary/20">
            <MapPin className="size-5" />
          </div>
          <div>
            <span className="text-[11px] font-semibold text-muted-foreground">المقر والعنوان</span>
            <p className="text-xs font-bold text-foreground mt-0.5 truncate max-w-xs">
              {supplier.address || 'غير مسجل'}
            </p>
          </div>
        </div>
      </div>
      <div className="flex flex-wrap gap-x-6 gap-y-1.5 rounded-xl border border-border bg-white p-4 text-sm shadow-xs dark:bg-card">
        <span>علينا للمورد دلوقتي: <strong>{(supplier.payableBalance ?? supplier.currentPayableBalance) ? `${supplier.payableBalance ?? supplier.currentPayableBalance} ج.م` : 'غير معروف لسه'}</strong></span>
        <span>أقصى مديونية: <strong>{supplier.maxPayableLimit ? `${supplier.maxPayableLimit} ج.م` : 'بدون حد'}</strong></span>
      </div>
      {supplier.legacySourceId && <p className="rounded-lg border border-amber-200 bg-amber-50 p-3 text-xs text-amber-900">مصدر المورد: #{supplier.legacySourceId} · الحالة القديمة active={supplier.legacyActiveRaw ?? '—'}, deleted={supplier.legacyDeletedRaw ?? '—'}. {supplier.legacyReviewReason ?? 'راجع الحالة قبل التفعيل.'}</p>}

      {/* Associated Products Section */}
      <div className="space-y-4">
        <div className="flex items-center justify-between">
          <div>
            <h2 className="text-base font-extrabold text-foreground flex items-center gap-2">
              <Package className="size-5 text-primary" />
              <span>الأصناف والأدوية الموردة من الشركة ({associationsData?.totalCount ?? 0})</span>
            </h2>
            <p className="text-xs text-muted-foreground mt-0.5">
              روابط الأصناف محفوظة من المصدر؛ أسعار الشراء والخصومات القديمة دليل تاريخي غير معتمد كسعر حالي.
            </p>
          </div>

          {canEditAssociations && (
            <Button
              size="sm"
              onClick={() => {
                setEditingAssociation(null)
                setIsAssociationDialogOpen(true)
              }}
              className="flex items-center gap-1.5 font-bold"
            >
              <Plus className="size-4" />
              <span>ربط صنف بالمورد</span>
            </Button>
          )}
        </div>

        <DataTable
          columns={columns}
          data={associationsData?.items ?? []}
          isLoading={isLoadingAssociations}
          emptyTitle="لا توجد أدوية مربوطة بهذه الشركة حتى الآن. اضغط 'ربط صنف بالمورد' لإضافة أول صنف."
        />

        <Pagination
          pageIndex={page - 1}
          pageSize={pageSize}
          totalCount={associationsData?.totalCount ?? 0}
          onPageChange={(next) => setPage(next + 1)}
        />
      </div>

      {/* Edit Supplier Modal */}
      <SupplierDialog
        open={isSupplierDialogOpen}
        onOpenChange={setIsSupplierDialogOpen}
        supplier={supplier}
      />

      {/* Add / Edit Association Modal */}
      <SupplierAssociationDialog
        open={isAssociationDialogOpen}
        onOpenChange={setIsAssociationDialogOpen}
        supplierId={supplier.id}
        association={editingAssociation}
      />
    </div>
  )
}
