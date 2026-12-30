import { formatFullDateTime } from '@/common/utils/date-formatter'
import { useState } from 'react'
import { useParams, Link } from 'react-router-dom'
import {
  ArrowRight,
  Building2,
  Warehouse,
  Calendar,
  CheckCircle2,
  Package,
  RotateCcw,
  Edit2,
  Ban,
  Send,
  AlertTriangle,
  RefreshCw,
  Clock,
  DollarSign,
} from 'lucide-react'
import { Button } from '@/common/components/ui/button'
import {
  usePurchase,
  usePurchaseReceipts,
  usePurchaseReturns,
  useSubmitPurchase,
  useApprovePurchase,
  useRecoverPurchaseReceipt,
  useSuppliers,
} from '../hooks/usePurchases'
import { useInventoryStores } from '@/modules/inventory'
import { useCurrentUser } from '@/modules/identity'
import { MoneyDisplay } from '@/common/components/pharmacy/money-display'
import { GoodsReceiptDialog } from '../components/GoodsReceiptDialog'
import { PurchaseReturnDialog } from '../components/PurchaseReturnDialog'
import { PurchaseCancelDialog } from '../components/PurchaseCancelDialog'
import type { PurchaseLine } from '../types/purchases.types'
import { cn } from '@/common/utils/cn'
import { productOperationsApi } from '@/modules/products-catalog/services/product-operations.api'
import { printProductLabels } from '@/modules/products-catalog/utils/label-print'

export function PurchaseDetailPage() {
  const { id } = useParams<{ id: string }>()
  const [isReceiptDialogOpen, setIsReceiptDialogOpen] = useState(false)
  const [isReturnDialogOpen, setIsReturnDialogOpen] = useState(false)
  const [isCancelDialogOpen, setIsCancelDialogOpen] = useState(false)
  const [targetLine, setTargetLine] = useState<PurchaseLine | null>(null)

  const { data: user } = useCurrentUser()
  const canEdit = user?.permissions.includes('purchases.edit') ?? false
  const canReview = user?.permissions.includes('purchases.review') ?? false
  const canApprove = user?.permissions.includes('purchases.approve') ?? false
  const canCancel = user?.permissions.includes('purchases.cancel') ?? false
  const canReceive = user?.permissions.includes('purchases.receive') ?? false
  const canReturn = user?.permissions.includes('purchases.return') ?? false
  const canRecover = user?.permissions.includes('purchases.recovery') ?? false
  const canManageLabels = user?.permissions.includes('products.barcode.manage') ?? false
  const [labelMessage, setLabelMessage] = useState<string | null>(null)
  const [labelBusy, setLabelBusy] = useState(false)

  const { data: purchase, isLoading: isLoadingPurchase } = usePurchase(id)
  const { data: receiptsData } = usePurchaseReceipts(id, 1)
  const { data: returnsData } = usePurchaseReturns(id, 1)
  const { data: suppliersData } = useSuppliers({ page: 1, pageSize: 100 })
  const { data: storesData } = useInventoryStores({ page: 1, pageSize: 50 })

  const submitMutation = useSubmitPurchase()
  const approveMutation = useApprovePurchase()
  const recoverMutation = useRecoverPurchaseReceipt()

  if (isLoadingPurchase) {
    return <div className="p-12 text-center text-sm text-muted-foreground">جاري تحميل بيانات فاتورة الشراء...</div>
  }

  if (!purchase) {
    return (
      <div className="rounded-xl border border-destructive/20 bg-destructive/10 p-6 text-center text-sm font-bold text-destructive">
        فاتورة الشراء غير موجودة أو تعذر الوصول إليها.
      </div>
    )
  }

  const supplier = suppliersData?.items.find((s) => s.id === purchase.supplierId)
  const store = storesData?.items.find((st) => st.id === purchase.storeLocationId)

  const isDraft = purchase.status === 'Draft'
  const isReview = purchase.status === 'Review'
  const isApproved = purchase.status === 'Approved'
  const isReceiving = purchase.status === 'Receiving'
  const isPosted = purchase.status === 'Posted'
  const isCancelled = purchase.status === 'Cancelled'
  const isPostingFailed = purchase.status === 'PostingFailed'
  const isHeld = purchase.status === 'Held'

  const canBeReceived = isApproved || isReceiving || (isPostingFailed && canRecover)
  const canBeReturned = (isReceiving || isPosted) && (receiptsData?.items.some((r) => r.status === 'Posted') ?? false)

  return (
    <div className="space-y-6 max-w-6xl mx-auto" dir="rtl">
      {/* Top Bar Navigation & Actions */}
      <div className="flex flex-col sm:flex-row sm:items-center sm:justify-between gap-4 border-b border-border pb-4">
        <div className="flex items-center gap-3">
          <Link to="/purchases">
            <Button variant="outline" size="sm" className="size-8 p-0" title="العودة لفواتير المشتريات">
              <ArrowRight className="size-4" />
            </Button>
          </Link>
          <div>
            <div className="flex items-center gap-2.5">
              <h1 className="text-xl font-black text-foreground">
                فاتورة شراء #{purchase.supplierInvoiceNumber || purchase.invoiceNumber}
              </h1>
              <span
                className={cn(
                  'rounded-full border px-2.5 py-0.5 text-xs font-bold',
                  isDraft && 'bg-slate-100 text-slate-700 border-slate-300',
                  isReview && 'bg-blue-50 text-blue-700 border-blue-200',
                  isApproved && 'bg-emerald-50 text-emerald-700 border-emerald-200',
                  isReceiving && 'bg-amber-50 text-amber-700 border-amber-200',
                  isPosted && 'bg-teal-50 text-teal-700 border-teal-200',
                  isCancelled && 'bg-gray-100 text-gray-500 border-gray-200 line-through',
                  isPostingFailed && 'bg-rose-50 text-rose-700 border-rose-200 animate-pulse',
                  isHeld && 'bg-amber-50 text-amber-800 border-amber-300'
                )}
              >
                {isDraft
                  ? 'مسودة'
                  : isReview
                  ? 'قيد المراجعة'
                  : isApproved
                  ? 'معتمدة - جاهزة للاستلام'
                  : isReceiving
                  ? 'استلام جزئي بالمخزن'
                  : isPosted
                  ? 'استلام مكتمل بالمخزن'
                  : isCancelled
                  ? 'ملغاة'
                  : isHeld
                  ? 'معلقة — لسه ما اتحفظتش'
                  : 'تعثر ترحيل المخزون'}
              </span>
            </div>
            <p className="text-xs text-muted-foreground mt-0.5">
              تاريخ الفاتورة: <span dir="ltr">{purchase.invoiceDate}</span> | تاريخ الإنشاء: {formatFullDateTime(purchase.createdAtUtc)}
            </p>
          </div>
        </div>

        {/* Workflow Action Buttons */}
        <div className="flex flex-wrap items-center gap-2">
          {isHeld && (
            <Link to={`/purchases/${purchase.id}/edit`}>
              <Button size="sm" className="font-bold flex items-center gap-1.5"><Edit2 className="size-4" /><span>فتح المعلقة وتكملتها</span></Button>
            </Link>
          )}
          {isPosted && canEdit && (
            <Link to={`/purchases/${purchase.id}/edit`}>
              <Button variant="outline" size="sm" className="font-bold flex items-center gap-1.5"><Edit2 className="size-4" /><span>تعديل الفاتورة المحفوظة</span></Button>
            </Link>
          )}
          {/* Draft Editing (legacy admin path) */}
          {isDraft && canEdit && (
            <Link to={`/purchases/${purchase.id}/edit`}>
              <Button variant="outline" size="sm" className="font-bold flex items-center gap-1.5">
                <Edit2 className="size-4" />
                <span>تعديل المسودة</span>
              </Button>
            </Link>
          )}

          {/* Submit for Review */}
          {isDraft && canReview && (
            <Button
              size="sm"
              disabled={submitMutation.isPending}
              onClick={() => submitMutation.mutate(purchase.id)}
              className="font-bold flex items-center gap-1.5"
            >
              <Send className="size-4" />
              <span>{submitMutation.isPending ? 'جاري الإرسال...' : 'إرسال للمراجعة'}</span>
            </Button>
          )}

          {/* Approve */}
          {isReview && canApprove && (
            <Button
              size="sm"
              disabled={approveMutation.isPending}
              onClick={() => approveMutation.mutate(purchase.id)}
              className="font-bold flex items-center gap-1.5 bg-emerald-600 hover:bg-emerald-700 text-white"
            >
              <CheckCircle2 className="size-4" />
              <span>{approveMutation.isPending ? 'جاري الاعتماد...' : 'اعتماد الفاتورة'}</span>
            </Button>
          )}

          {/* Goods Receiving */}
          {canBeReceived && canReceive && (
            <Button
              size="sm"
              onClick={() => {
                setTargetLine(null)
                setIsReceiptDialogOpen(true)
              }}
              className="font-bold flex items-center gap-1.5 bg-primary hover:bg-primary-hover text-white shadow-2xs"
            >
              <Package className="size-4" />
              <span>استلام البضاعة بالمخزن</span>
            </Button>
          )}

          {/* Returns */}
          {canBeReturned && canReturn && (
            <Button
              variant="outline"
              size="sm"
              onClick={() => {
                setTargetLine(null)
                setIsReturnDialogOpen(true)
              }}
              className="font-bold flex items-center gap-1.5 text-rose-700 border-rose-200 hover:bg-rose-50"
            >
              <RotateCcw className="size-4" />
              <span>تسجيل مرتجع مشتريات</span>
            </Button>
          )}

          {/* Cancellation */}
          {(isDraft || isReview) && canCancel && (
            <Button
              variant="ghost"
              size="sm"
              onClick={() => setIsCancelDialogOpen(true)}
              className="font-bold text-destructive hover:bg-destructive/10"
            >
              <Ban className="size-4" />
              <span>إلغاء الفاتورة</span>
            </Button>
          )}
        </div>
      </div>

      {isHeld && <div className="rounded-xl border border-amber-300 bg-amber-50 p-4 text-sm leading-6 text-amber-950">الفاتورة دي معلقة: لسه ما دخلتش المخزن ولا حساب المورد. افتحها كمّلها واحفظها، أو احذفها من قائمة الفواتير المعلقة.</div>}
      {(purchase.paymentMode || purchase.paidAmount) && <div className="rounded-xl border border-border bg-white p-4 text-sm dark:bg-card">طريقة الدفع: <strong>{purchase.paymentMode === 'Cash' ? 'كاش بالكامل' : purchase.paymentMode === 'Partial' ? 'جزء كاش والباقي آجل' : 'آجل على حساب المورد'}</strong>{purchase.paidAmount ? <> — المدفوع: <MoneyDisplay value={purchase.paidAmount} /></> : null}</div>}
      {/* Posting Error Banner if any */}
      {isPostingFailed && (
        <div className="rounded-xl border border-destructive/30 bg-destructive/10 p-4 space-y-2">
          <div className="flex items-center gap-2 text-destructive font-black text-sm">
            <AlertTriangle className="size-5 shrink-0" />
            <span>تعثر في ترحيل حركة المخزون لهذا الاستلام</span>
          </div>
          <p className="text-xs text-destructive/90 leading-relaxed">
            السبب الموثق من النظام: {purchase.lastPostingError || 'حدث تعارض مؤقت أو رفضت حركة المخزون أثناء الحفظ.'}
          </p>
          {canRecover && receiptsData?.items.some((r) => r.status === 'PostingFailed') && (
            <div className="pt-1">
              <Button
                size="sm"
                variant="outline"
                disabled={recoverMutation.isPending}
                onClick={() => {
                  const failed = receiptsData.items.find((r) => r.status === 'PostingFailed')
                  if (failed) recoverMutation.mutate({ purchaseId: purchase.id, receiptId: failed.id })
                }}
                className="font-bold flex items-center gap-1.5 text-xs text-destructive border-destructive/30 hover:bg-destructive/10"
              >
                <RefreshCw className={cn('size-3.5', recoverMutation.isPending && 'animate-spin')} />
                <span>إعادة محاولة ترحيل المحضر المتعثر</span>
              </Button>
            </div>
          )}
        </div>
      )}

      {/* Metadata Cards */}
      <div className="grid grid-cols-1 md:grid-cols-4 gap-4 bg-white dark:bg-card p-4 rounded-xl border border-border shadow-xs">
        <div className="flex items-start gap-3">
          <div className="flex size-9 shrink-0 items-center justify-center rounded-lg bg-primary/10 text-primary border border-primary/20">
            <Building2 className="size-5" />
          </div>
          <div>
            <span className="text-[11px] font-semibold text-muted-foreground">شركة التوزيع</span>
            <p className="text-xs font-bold text-foreground mt-0.5">
              {supplier?.nameAr ?? 'مورد غير معروف'}
            </p>
          </div>
        </div>

        <div className="flex items-start gap-3">
          <div className="flex size-9 shrink-0 items-center justify-center rounded-lg bg-primary/10 text-primary border border-primary/20">
            <Warehouse className="size-5" />
          </div>
          <div>
            <span className="text-[11px] font-semibold text-muted-foreground">مخزن الاستلام</span>
            <p className="text-xs font-bold text-foreground mt-0.5">
              {store?.nameAr ?? 'المخزن الرئيسي'}
            </p>
          </div>
        </div>

        <div className="flex items-start gap-3">
          <div className="flex size-9 shrink-0 items-center justify-center rounded-lg bg-primary/10 text-primary border border-primary/20">
            <Calendar className="size-5" />
          </div>
          <div>
            <span className="text-[11px] font-semibold text-muted-foreground">تاريخ الفاتورة</span>
            <p className="text-xs font-bold text-foreground mt-0.5" dir="ltr">
              {purchase.invoiceDate}
            </p>
          </div>
        </div>

        <div className="flex items-start gap-3">
          <div className="flex size-9 shrink-0 items-center justify-center rounded-lg bg-primary/10 text-primary border border-primary/20">
            <DollarSign className="size-5" />
          </div>
          <div>
            <span className="text-[11px] font-semibold text-muted-foreground">إجمالي القيمة</span>
            <div className="text-sm font-extrabold text-foreground mt-0.5">
              <MoneyDisplay value={purchase.grandTotal} />
            </div>
          </div>
        </div>
      </div>

      {labelMessage && <p role="status" className="rounded-lg border border-success/30 bg-success-muted/40 p-3 text-sm font-bold text-success">{labelMessage}</p>}
      {/* Invoice Lines Table */}
      <div className="bg-white dark:bg-card rounded-xl border border-border shadow-xs overflow-hidden">
        <div className="p-3 border-b border-border bg-muted/30 flex items-center justify-between">
          <span className="text-xs font-bold text-foreground">
            بنود وأصناف الفاتورة ({purchase.lines.length})
          </span>
          <span className="text-xs text-muted-foreground font-mono">
            محاضر الاستلام المسجلة: {purchase.receiptCount} | المرتجعات: {purchase.returnCount}
          </span>
        </div>

        <div className="overflow-x-auto">
          <table className="w-full text-start text-xs">
            <thead className="bg-muted/50 border-b border-border text-muted-foreground font-bold">
              <tr>
                <th className="p-2.5 text-center w-12">#</th>
                <th className="p-2.5 text-start">الصنف</th>
                <th className="p-2.5 text-center">الكمية المطلوبة</th>
                <th className="p-2.5 text-center">البونص</th>
                <th className="p-2.5 text-center">سعر الشراء</th>
                <th className="p-2.5 text-center">الإجمالي</th>
                <th className="p-2.5 text-center">المستلم فعلياً</th>
                <th className="p-2.5 text-center">المتبقي للاستلام</th>
                <th className="p-2.5 text-center">إجراء فردي</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-border">
              {purchase.lines.map((line) => {
                const received = line.receivedQuantityText ?? '0'
                const outstanding = line.outstandingQuantityText ?? line.quantityText
                const isFullyReceived = parseFloat(outstanding) <= 0

                return (
                  <tr key={line.id} className="hover:bg-muted/30 transition-colors">
                    <td className="p-2.5 text-center font-mono font-bold text-muted-foreground">{line.lineNumber}</td>
                    <td className="p-2.5 font-bold text-foreground">
                      <div className="flex flex-col">
                        <span>صنف كود: <span className="font-mono text-xs">{line.catalogProductId.slice(0, 8)}...</span></span>
                        {line.expiryDate && (
                          <span className="text-[10px] text-muted-foreground">
                            صلاحية: <span dir="ltr">{line.expiryDate}</span> {line.batchReference ? `(${line.batchReference})` : ''}
                          </span>
                        )}
                      </div>
                    </td>
                    <td className="p-2.5 text-center font-mono font-bold">{line.quantityText}</td>
                    <td className="p-2.5 text-center font-mono text-emerald-600 font-bold">{line.bonusQuantityText || '—'}</td>
                    <td className="p-2.5 text-center font-mono"><MoneyDisplay value={line.unitCostText ?? line.unitCost} /></td>
                    <td className="p-2.5 text-center font-bold font-mono"><MoneyDisplay value={line.lineTotal} /></td>
                    <td className="p-2.5 text-center font-mono font-bold text-emerald-700">{received}</td>
                    <td className="p-2.5 text-center font-mono font-bold text-primary">{outstanding}</td>
                    <td className="p-2.5 text-center">
                      {canManageLabels && (
                        <Button variant="outline" size="sm" disabled={labelBusy} onClick={() => { setLabelBusy(true); void productOperationsApi.enqueueLabel({ productId: line.catalogProductId, unitDefinitionId: line.unitDefinitionId, quantity: 1, expiryDate: line.expiryDate ?? null, batchReference: line.batchReference ?? null, source: 'Purchase', sourceReferenceId: purchase.id, supplierId: purchase.supplierId }).then(item => setLabelMessage(printProductLabels([item]) ? 'اتفتحت طباعة ليبل الصنف.' : 'اتجهز الليبل، بس المتصفح ما فتحش الطباعة.')).catch(() => setLabelMessage('تعذر تجهيز الليبل. راجع سعر البيع والوحدة المعتمدة.')).finally(() => setLabelBusy(false)) }} className="me-1 h-7 text-[11px] px-2 font-bold">ليبل</Button>
                      )}
                      {canBeReceived && !isFullyReceived && canReceive && (
                        <Button
                          variant="outline"
                          size="sm"
                          onClick={() => {
                            setTargetLine(line)
                            setIsReceiptDialogOpen(true)
                          }}
                          className="h-7 text-[11px] px-2 font-bold"
                        >
                          استلام الصنف
                        </Button>
                      )}
                    </td>
                  </tr>
                )
              })}
            </tbody>
          </table>
        </div>
      </div>

      {/* Receipts Log Section */}
      {receiptsData && receiptsData.items.length > 0 && (
        <div className="bg-white dark:bg-card rounded-xl border border-border shadow-xs p-4 space-y-3">
          <h3 className="text-xs font-black text-foreground flex items-center gap-1.5">
            <Clock className="size-4 text-primary" />
            <span>محاضر استلام البضاعة بالمخزن ({receiptsData.items.length})</span>
          </h3>

          <div className="space-y-2">
            {receiptsData.items.map((receipt) => (
              <div
                key={receipt.id}
                className="flex items-center justify-between p-3 rounded-lg border border-border bg-muted/20 text-xs"
              >
                <div className="flex items-center gap-3">
                  <span className="font-mono font-bold text-muted-foreground">{receipt.idempotencyKey}</span>
                  <span
                    className={cn(
                      'rounded-full px-2 py-0.5 text-[10px] font-bold border',
                      receipt.status === 'Posted'
                        ? 'bg-emerald-50 text-emerald-700 border-emerald-200'
                        : 'bg-rose-50 text-rose-700 border-rose-200'
                    )}
                  >
                    {receipt.status === 'Posted' ? 'مرحل للمخزون' : 'تعثر الترحيل'}
                  </span>
                  <span className="text-[11px] text-muted-foreground">
                    الأسطر: {receipt.lines.length} | الأثر المالي: {receipt.financialStatus === 'FinancialPostingPending' ? 'معلق' : 'مرحل'}
                  </span>
                </div>

                <span className="text-muted-foreground font-mono text-[11px]">
                  {formatFullDateTime(receipt.createdAtUtc)}
                </span>
              </div>
            ))}
          </div>
        </div>
      )}

      {/* Returns Log Section */}
      {returnsData && returnsData.items.length > 0 && (
        <div className="bg-white dark:bg-card rounded-xl border border-border shadow-xs p-4 space-y-3">
          <h3 className="text-xs font-black text-rose-700 flex items-center gap-1.5">
            <RotateCcw className="size-4" />
            <span>سجل مرتجعات المشتريات المعتمدة ({returnsData.items.length})</span>
          </h3>

          <div className="space-y-2">
            {returnsData.items.map((ret) => (
              <div
                key={ret.id}
                className="flex items-center justify-between p-3 rounded-lg border border-rose-200/50 bg-rose-50/20 text-xs"
              >
                <div className="flex items-center gap-3">
                  <span className="font-mono font-bold text-muted-foreground">{ret.idempotencyKey}</span>
                  <span className="rounded-full px-2 py-0.5 text-[10px] font-bold border bg-teal-50 text-teal-700 border-teal-200">
                    مرتجع معتمد
                  </span>
                  <span className="text-[11px] text-muted-foreground">
                    الأسطر المرتجعة: {ret.lines.length}
                  </span>
                </div>

                <span className="text-muted-foreground font-mono text-[11px]">
                  {formatFullDateTime(ret.createdAtUtc)}
                </span>
              </div>
            ))}
          </div>
        </div>
      )}

      {/* Modals */}
      <GoodsReceiptDialog
        open={isReceiptDialogOpen}
        onOpenChange={setIsReceiptDialogOpen}
        purchase={purchase}
        targetLine={targetLine}
      />

      <PurchaseReturnDialog
        open={isReturnDialogOpen}
        onOpenChange={setIsReturnDialogOpen}
        purchase={purchase}
        targetLine={targetLine}
      />

      <PurchaseCancelDialog
        open={isCancelDialogOpen}
        onOpenChange={setIsCancelDialogOpen}
        purchase={purchase}
      />
    </div>
  )
}
