import { useState } from 'react'
import { Link, useSearchParams } from 'react-router-dom'
import { Plus, FileText, Building2, Warehouse, Eye, Calendar, DollarSign, Search, PauseCircle, Trash2, FolderOpen } from 'lucide-react'
import { Button } from '@/common/components/ui/button'
import { DataTable } from '@/common/components/data-table/data-table'
import { Pagination } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useDeleteHeldPurchase, useLegacyPurchases, usePurchases, useSuppliers } from '../hooks/usePurchases'
import { useInventoryStores } from '@/modules/inventory'
import type { PurchaseDocument, PurchaseDocumentStatus } from '../types/purchases.types'
import { MoneyDisplay } from '@/common/components/pharmacy/money-display'
import { useCurrentUser } from '@/modules/identity'
import { cn } from '@/common/utils/cn'

export function PurchasesListPage() {
  const [page, setPage] = useState(1)
  const [pageSize] = useState(25)
  const [supplierId, setSupplierId] = useState<string>('')
  const [searchParams] = useSearchParams()
  const [statusFilter, setStatusFilter] = useState<PurchaseDocumentStatus | ''>((searchParams.get('status') as PurchaseDocumentStatus | null) ?? '')
  const [view, setView] = useState<'current' | 'held' | 'legacy'>(searchParams.get('view') === 'held' ? 'held' : 'current')
  const deleteHeld = useDeleteHeldPurchase()
  const [fromDate, setFromDate] = useState(searchParams.get('from') ?? '')
  const [toDate, setToDate] = useState(searchParams.get('to') ?? '')
  const [legacyKind, setLegacyKind] = useState('')
  const [legacySearch, setLegacySearch] = useState('')

  const { data: user } = useCurrentUser()
  const canCreate = user?.permissions.includes('purchases.create') ?? false

  const { data: suppliersData } = useSuppliers({ page: 1, pageSize: 100 })
  const { data: suppliersPageTwo } = useSuppliers({ page: 2, pageSize: 100 })
  const { data: storesData } = useInventoryStores({ page: 1, pageSize: 50 })
  const { data, isLoading } = usePurchases({
    page,
    pageSize,
    supplierId: supplierId || undefined,
    status: view === 'held' ? 'Held' : (statusFilter as PurchaseDocumentStatus) || undefined,
    from: view === 'held' ? undefined : fromDate || undefined,
    to: view === 'held' ? undefined : toDate || undefined,
  })
  const { data: legacyData, isLoading: legacyLoading } = useLegacyPurchases({
    page, pageSize, supplierId: supplierId || undefined, from: fromDate || undefined, to: toDate || undefined,
    kind: (legacyKind || undefined) as 'Purchase' | 'PurchaseReturn' | undefined, search: legacySearch || undefined,
  })

  const getSupplierName = (id: string) => {
    return [...(suppliersData?.items ?? []), ...(suppliersPageTwo?.items ?? [])].find((s) => s.id === id)?.nameAr ?? 'مورد غير معروف'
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
            {row.supplierInvoiceNumber || row.invoiceNumber}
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
          Held: 'bg-amber-50 text-amber-800 border-amber-300',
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
          Held: 'معلقة — لسه ما اتحفظتش',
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
      header: 'إجراءات',
      cell: ({ row }) => row.status === 'Held' ? (
        <span className="flex items-center gap-1">
          <Link to={`/purchases/${row.id}/edit`}><Button variant="outline" size="sm" className="gap-1 font-bold" title="فتح الفاتورة المعلقة وكملها"><FolderOpen className="size-4" />فتح</Button></Link>
          <Button variant="ghost" size="sm" className="size-8 p-0 text-rose-700 hover:bg-rose-50" title="حذف الفاتورة المعلقة" disabled={deleteHeld.isPending} onClick={() => { if (window.confirm('تحذف الفاتورة المعلقة دي نهائيًا؟')) deleteHeld.mutate(row.id) }}><Trash2 className="size-4" /></Button>
        </span>
      ) : (
        <Link to={`/purchases/${row.id}`}>
          <Button variant="ghost" size="sm" className="size-8 p-0" title="عرض تفاصيل الفاتورة">
            <Eye className="size-4" />
          </Button>
        </Link>
      ),
    },
  ]

  const legacyColumns: ColumnDef<NonNullable<typeof legacyData>['items'][number]>[] = [
    { id: 'number', header: 'رقم المستند', cell: ({ row }) => <div className="space-y-1"><span className="font-mono font-bold" dir="ltr">{row.documentNumber || row.sourceRecordId}</span><p className="text-[10px] text-muted-foreground">{row.sourceTable} · {row.sourceRecordId}</p></div> },
    { id: 'date', header: 'التاريخ', cell: ({ row }) => <span dir="ltr">{row.documentDate ?? 'غير مسجل'}</span> },
    { id: 'supplier', header: 'المورد', cell: ({ row }) => row.supplierId ? getSupplierName(row.supplierId) : 'مورد غير مربوط' },
    { id: 'kind', header: 'نوع المستند', cell: ({ row }) => <span>{row.documentKind === 'PurchaseReturn' ? 'مرتجع مشتريات تاريخي' : 'فاتورة شراء تاريخية'}</span> },
    { id: 'lineCount', header: 'السطور', cell: ({ row }) => <span>{row.lines.length}</span> },
    { id: 'status', header: 'الحالة', cell: () => <span className="rounded-full border px-2 py-0.5 text-[11px]">تاريخي · بدون ترحيل</span> },
    { id: 'details', header: 'تفاصيل المصدر', cell: ({ row }) => <details className="max-w-[30rem]"><summary className="cursor-pointer text-xs font-semibold text-primary">عرض بيانات المستند والسطور الأصلية</summary><div className="mt-2 max-h-72 space-y-2 overflow-auto rounded border bg-muted/20 p-2" dir="ltr"><pre className="whitespace-pre-wrap break-all text-[10px]">{row.rawHeaderJson}</pre>{row.mappingReviewJson !== '[]' && <p className="text-amber-700">مراجعة: {row.mappingReviewJson}</p>}{row.lines.map((line) => <details key={line.sourceRecordId} className="border-t pt-1"><summary className="cursor-pointer text-[10px]">{line.sourceRecordId} · الوحدة {line.unitStatus}</summary><pre className="whitespace-pre-wrap break-all text-[10px]">{line.rawLineJson}</pre>{line.mappingReviewJson !== '[]' && <p className="text-amber-700">{line.mappingReviewJson}</p>}</details>)}</div></details> },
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

      <div className="flex gap-2" role="tablist" aria-label="نوع فواتير الشراء">
        <Button variant={view === 'current' ? 'default' : 'outline'} role="tab" aria-selected={view === 'current'} onClick={() => { setView('current'); setPage(1) }}>فواتير الشراء</Button>
        <Button variant={view === 'held' ? 'default' : 'outline'} role="tab" aria-selected={view === 'held'} onClick={() => { setView('held'); setPage(1) }} className="gap-1.5"><PauseCircle className="size-4" />الفواتير المعلقة</Button>
        <Button variant={view === 'legacy' ? 'default' : 'outline'} role="tab" aria-selected={view === 'legacy'} onClick={() => { setView('legacy'); setPage(1) }}>الأرشيف التاريخي المستورد</Button>
      </div>

{view === 'held' && <div className="rounded-lg border border-amber-300 bg-amber-50 p-3 text-xs leading-6 text-amber-950 dark:bg-amber-950/20 dark:text-amber-100">
        الفواتير المعلقة لسه ما دخلتش المخزن ولا حساب المورد. افتح أي فاتورة كمّلها واحفظها، أو احذفها لو مش محتاجها.
      </div>}
      {view === 'legacy' && <div className="rounded-lg border border-amber-300 bg-amber-50 p-3 text-xs leading-6 text-amber-950 dark:bg-amber-950/20 dark:text-amber-100">
        مستندات تاريخية محفوظة كدليل مصدر فقط. الكميات ووحدات الشراء محفوظة كما وردت؛ لا تُنشئ هذه السجلات حركة مخزون أو رصيد مورد.
      </div>}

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
          {[...(suppliersData?.items ?? []), ...(suppliersPageTwo?.items ?? [])].map((sup) => (
            <option key={sup.id} value={sup.id}>
              {sup.nameAr} ({sup.code})
            </option>
          ))}
        </select>

        {view === 'legacy' ? <>
          <label className="relative"><Search className="absolute start-2 top-2.5 size-4 text-muted-foreground" /><input aria-label="بحث في المستندات التاريخية" placeholder="رقم المستند أو معرّف المصدر" value={legacySearch} onChange={(e) => { setLegacySearch(e.target.value); setPage(1) }} className="h-9 w-full rounded-md border border-input bg-transparent ps-8 pe-3 text-xs sm:w-56" /></label>
          <select value={legacyKind} onChange={(e) => { setLegacyKind(e.target.value); setPage(1) }} className="h-9 rounded-md border border-input bg-transparent px-3 text-xs">
            <option value="">كل المستندات التاريخية</option><option value="Purchase">فواتير الشراء</option><option value="PurchaseReturn">مرتجعات الشراء</option>
          </select>
          <label className="text-xs">من <input type="date" value={fromDate} onChange={(e) => { setFromDate(e.target.value); setPage(1) }} className="h-9 rounded-md border border-input bg-transparent px-2" /></label>
          <label className="text-xs">إلى <input type="date" value={toDate} onChange={(e) => { setToDate(e.target.value); setPage(1) }} className="h-9 rounded-md border border-input bg-transparent px-2" /></label>
        </> : <select
          value={statusFilter}
          onChange={(e) => { setStatusFilter(e.target.value as PurchaseDocumentStatus | ''); setPage(1) }}
          className="h-9 w-full sm:w-56 rounded-md border border-input bg-transparent px-3 py-1 text-xs font-semibold shadow-xs transition-colors focus-visible:outline-none focus-visible:ring-1 focus-visible:ring-ring"
        >
          <option value="">جميع حالات الفواتير</option><option value="Draft">مسودة</option><option value="Review">قيد المراجعة</option><option value="Approved">معتمدة - جاهزة للاستلام</option><option value="Receiving">استلام جزئي</option><option value="Posted">استلام مكتمل بالمخزن</option><option value="Cancelled">ملغاة</option><option value="PostingFailed">تعثر الترحيل المخزني</option><option value="Held">معلقة</option>
        </select>}
        {view !== 'legacy' && <>
          <label className="text-xs">فاتورة من <input type="date" value={fromDate} onChange={(e) => { setFromDate(e.target.value); setPage(1) }} className="h-9 rounded-md border border-input bg-transparent px-2" /></label>
          <label className="text-xs">إلى <input type="date" value={toDate} onChange={(e) => { setToDate(e.target.value); setPage(1) }} className="h-9 rounded-md border border-input bg-transparent px-2" /></label>
        </>}
      </div>

      {/* Data Table */}
      {view === 'legacy' ? <DataTable columns={legacyColumns} data={legacyData?.items ?? []} isLoading={legacyLoading} emptyTitle="لا توجد مستندات تاريخية مطابقة." /> : <DataTable columns={columns} data={data?.items ?? []} isLoading={isLoading} emptyTitle={view === 'held' ? 'مفيش فواتير معلقة دلوقتي.' : 'لم يتم العثور على أي فواتير مشتريات مطابقة.'} />}

      <Pagination
        pageIndex={page - 1}
        pageSize={pageSize}
        totalCount={view === 'legacy' ? legacyData?.totalCount ?? 0 : data?.totalCount ?? 0}
        onPageChange={(next) => setPage(next + 1)}
      />
    </div>
  )
}
