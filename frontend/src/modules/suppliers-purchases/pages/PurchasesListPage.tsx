import { useState } from 'react'
import { Link } from 'react-router-dom'
import { Plus, FileText, Building2, Warehouse, Eye, Calendar, DollarSign } from 'lucide-react'
import { Button } from '@/common/components/ui/button'
import { DataTable } from '@/common/components/data-table/data-table'
import { Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { usePurchases, useSuppliers } from '../hooks/usePurchases'
import { useInventoryStores } from '@/modules/inventory/hooks/use-inventory'
import type { PurchaseDocument, PurchaseDocumentStatus } from '../types/purchases.types'
import { MoneyDisplay } from '@/common/components/pharmacy/money-display'
import { useCurrentUser } from '@/modules/identity/hooks/use-auth'
import { cn } from '@/common/utils/cn'

export function PurchasesListPage() {
  const [page, setPage] = useState(1)
  const [pageSize] = useState(25)
  const [supplierId, setSupplierId] = useState<string>('')
  const [statusFilter, setStatusFilter] = useState<PurchaseDocumentStatus | ''>('')

  const { data: user } = useCurrentUser()
  const canCreate = user?.permissions.includes('purchases.create') ?? false

  const { data: suppliersData } = useSuppliers({ page: 1, pageSize: 100 })
  const { data: storesData } = useInventoryStores({ page: 1, pageSize: 50 })
  const { data, isLoading } = usePurchases({
    page,
    pageSize,
    supplierId: supplierId || undefined,
    status: (statusFilter as PurchaseDocumentStatus) || undefined,
  })

  const getSupplierName = (id: string) => {
    return suppliersData?.items.find((s) => s.id === id)?.nameAr ?? 'مورد غير معروف'
  }

  const getStoreName = (id: string) => {
    return storesData?.items.find((s) => s.id === id)?.nameAr ?? 'المخزن الرئيسي'
  }

  const columns: ColumnDef<PurchaseDocument>[] = [
    {
      id: 'invoiceNumber',
      header: 'رقم الفاتورة',
      cell: ({ row }) => (
        <div className="flex flex-col text-start">
          <Link
            to={`/purchases/${row.id}`}
            className="font-mono text-xs font-bold text-foreground hover:text-primary transition-colors hover:underline"
            dir="ltr"
          >
            {row.invoiceNumber}
          </Link>
          <span className="flex items-center gap-1 text-[10px] text-muted-foreground mt-0.5">
            <Calendar className="size-3 text-muted-foreground" />
            <span dir="ltr">{row.invoiceDate}</span>
          </span>
        </div>
      ),
    },
    {
      id: 'supplier',
      header: 'شركة التوزيع / المورد',
      cell: ({ row }) => (
        <div className="flex items-center gap-1.5">
          <Building2 className="size-3.5 text-primary shrink-0" />
          <span className="text-xs font-bold text-foreground">{getSupplierName(row.supplierId)}</span>
        </div>
      ),
    },
    {
      id: 'store',
      header: 'مخزن الاستلام',
      cell: ({ row }) => (
        <div className="flex items-center gap-1.5 text-xs text-muted-foreground">
          <Warehouse className="size-3.5 text-muted-foreground shrink-0" />
          <span>{getStoreName(row.storeLocationId)}</span>
        </div>
      ),
    },
    {
      id: 'linesCount',
      header: 'الأصناف',
      cell: ({ row }) => (
        <span className="font-mono text-xs font-bold text-foreground bg-muted/60 px-2 py-0.5 rounded border border-border">
          {row.lines.length} صنف
        </span>
      ),
    },
    {
      id: 'total',
      header: 'إجمالي الفاتورة',
      cell: ({ row }) => (
        <div className="font-bold">
          <MoneyDisplay value={row.grandTotal} />
        </div>
      ),
    },
    {
      id: 'status',
      header: 'حالة الفاتورة',
      cell: ({ row }) => {
        const styles: Record<PurchaseDocumentStatus, string> = {
          Draft: 'bg-slate-100 text-slate-700 border-slate-300 dark:bg-slate-900 dark:text-slate-300',
          Review: 'bg-blue-50 text-blue-700 border-blue-200 dark:bg-blue-950/40 dark:text-blue-400',
          Approved: 'bg-emerald-50 text-emerald-700 border-emerald-200 dark:bg-emerald-950/40 dark:text-emerald-400',
          Receiving: 'bg-amber-50 text-amber-700 border-amber-200 dark:bg-amber-950/40 dark:text-amber-400',
          Posted: 'bg-teal-50 text-teal-700 border-teal-200 dark:bg-teal-950/40 dark:text-teal-400',
          Cancelled: 'bg-gray-100 text-gray-500 border-gray-200 line-through',
          PostingFailed: 'bg-rose-50 text-rose-700 border-rose-200 animate-pulse',
          Rejected: 'bg-red-50 text-red-700 border-red-200',
        }

        const labels: Record<PurchaseDocumentStatus, string> = {
          Draft: 'مسودة',
          Review: 'قيد المراجعة',
          Approved: 'معتمدة - جاهزة للاستلام',
          Receiving: 'استلام جزئي',
          Posted: 'استلام مكتمل بالمخزن',
          Cancelled: 'ملغاة',
          PostingFailed: 'تعثر ترحيل المخزون',
          Rejected: 'مرفوضة',
        }

        return (
          <span className={cn('rounded-full border px-2 py-0.5 text-[11px] font-bold', styles[row.status])}>
            {labels[row.status]}
          </span>
        )
      },
    },
    {
      id: 'financial',
      header: 'الأثر المالي',
      cell: ({ row }) => (
        <span className="text-[10px] text-muted-foreground font-medium flex items-center gap-1">
          <DollarSign className="size-3 text-muted-foreground" />
          <span>{row.status === 'Posted' ? 'مستلم (الجانب المالي معلق)' : 'غير مرحل مالياً'}</span>
        </span>
      ),
    },
    {
      id: 'actions',
      header: 'عرض',
      cell: ({ row }) => (
        <Link to={`/purchases/${row.id}`}>
          <Button variant="ghost" size="sm" className="size-8 p-0" title="عرض تفاصيل الفاتورة">
            <Eye className="size-4" />
          </Button>
        </Link>
      ),
    },
  ]

  return (
    <div className="space-y-5" dir="rtl">
      {/* Header */}
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between border-b border-border pb-4">
        <div>
          <h1 className="text-xl font-black text-foreground flex items-center gap-2">
            <FileText className="size-6 text-primary" />
            <span>فواتير المشتريات والتوريد</span>
          </h1>
          <p className="text-xs text-muted-foreground mt-1">
            تسجيل ومراجعة فواتير التوريد، استلام البضاعة في المخازن، وإدارة المرتجعات
          </p>
        </div>

        {canCreate && (
          <Link to="/purchases/new">
            <Button className="flex items-center gap-1.5 font-bold">
              <Plus className="size-4" />
              <span>فاتورة شراء جديدة</span>
            </Button>
          </Link>
        )}
      </div>

      {/* Filter Bar */}
      <div className="flex flex-col sm:flex-row items-center gap-3 bg-white dark:bg-card p-3 rounded-xl border border-border shadow-xs">
        <select
          value={supplierId}
          onChange={(e) => {
            setSupplierId(e.target.value)
            setPage(1)
          }}
          className="h-9 w-full sm:w-64 rounded-md border border-input bg-transparent px-3 py-1 text-xs font-semibold shadow-xs transition-colors focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring"
        >
          <option value="">جميع الموردين وشركات التوزيع</option>
          {suppliersData?.items.map((sup) => (
            <option key={sup.id} value={sup.id}>
              {sup.nameAr} ({sup.code})
            </option>
          ))}
        </select>

        <select
          value={statusFilter}
          onChange={(e) => {
            setStatusFilter(e.target.value as PurchaseDocumentStatus | '')
            setPage(1)
          }}
          className="h-9 w-full sm:w-56 rounded-md border border-input bg-transparent px-3 py-1 text-xs font-semibold shadow-xs transition-colors focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring"
        >
          <option value="">جميع حالات الفواتير</option>
          <option value="Draft">مسودة</option>
          <option value="Review">قيد المراجعة</option>
          <option value="Approved">معتمدة - جاهزة للاستلام</option>
          <option value="Receiving">استلام جزئي</option>
          <option value="Posted">استلام مكتمل بالمخزن</option>
          <option value="Cancelled">ملغاة</option>
          <option value="PostingFailed">تعثر الترحيل المخزني</option>
        </select>
      </div>

      {/* Data Table */}
      <DataTable
        columns={columns}
        data={data?.items ?? []}
        isLoading={isLoading}
        emptyTitle="لم يتم العثور على أي فواتير مشتريات مطابقة."
      />

      <Pagination
        pageIndex={page - 1}
        pageSize={pageSize}
        totalCount={data?.totalCount ?? 0}
        onPageChange={(next) => setPage(next + 1)}
      />
    </div>
  )
}
