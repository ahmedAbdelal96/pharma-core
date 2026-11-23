import { useMemo, useState } from 'react'
import {
  ArrowLeft,
  CheckCircle,
  ClipboardCheck,
  PackageCheck,
  Plus,
  ShieldCheck,
} from 'lucide-react'
import { useNavigate, useParams } from 'react-router-dom'
import {
  Badge,
  BidiText,
  Button,
  Card,
  CardContent,
  CardHeader,
  CardTitle,
  Combobox,
  DataTable,
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  FormField,
  Input,
  PageHeader,
  Pagination,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import {
  useAddCountLine,
  useApproveCountSession,
  useCountSession,
  useStockIdentities,
} from '../hooks/use-inventory'
import type { StockCountLine } from '../types/inventory.types'
import { parseInventoryError } from '../utils/inventory-error'

export function InventoryCountDetailPage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const { data: currentUser } = useCurrentUser()
  const permissions = useMemo(() => new Set(currentUser?.permissions ?? []), [currentUser?.permissions])
  const canPerform = permissions.has('inventory.count.perform')
  const canReconcile = permissions.has('inventory.reconcile')

  const [page, setPage] = useState(1)

  // Add line form state
  const [selectedStockIdentityId, setSelectedStockIdentityId] = useState('')
  const [countedQuantityText, setCountedQuantityText] = useState('')
  const [addLineError, setAddLineError] = useState<string | null>(null)

  // Approve session dialog state
  const [isApproveOpen, setIsApproveOpen] = useState(false)
  const [approveReason, setApproveReason] = useState('')
  const [approveError, setApproveError] = useState<string | null>(null)
  const [approveSuccess, setApproveSuccess] = useState<string | null>(null)

  const sessionQuery = useCountSession(id, { page, pageSize: 25 })
  const session = sessionQuery.data

  const identitiesQuery = useStockIdentities({
    storeLocationId: session?.storeLocationId,
    page: 1,
    pageSize: 100,
  })

  const addLineMutation = useAddCountLine()
  const approveMutation = useApproveCountSession()

  const storeIdentityOptions = useMemo(() => {
    return (identitiesQuery.data?.items ?? []).map((item) => ({
      value: item.id,
      label: `موضع: ${item.id.slice(0, 8)}... (${item.stockStatus}) - رصيد حالي: ${item.quantityDisplay || item.quantity || '0'}`,
    }))
  }, [identitiesQuery.data?.items])

  const handleAddLineSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!id) return
    setAddLineError(null)

    if (!selectedStockIdentityId) {
      setAddLineError('يرجى اختيار الصنف / موضع المخزون.')
      return
    }

    if (!countedQuantityText.trim()) {
      setAddLineError('الكمية الفعلية المعدودة مطلوبة.')
      return
    }

    try {
      await addLineMutation.mutateAsync({
        sessionId: id,
        request: {
          stockIdentityId: selectedStockIdentityId,
          countedQuantityText: countedQuantityText.trim(),
        },
      })

      setCountedQuantityText('')
      setSelectedStockIdentityId('')
    } catch (err) {
      const parsed = parseInventoryError(err, 'تعذر تسجيل سطر الجرد.')
      setAddLineError(parsed.message)
    }
  }

  const handleApproveSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!session || !id) return
    setApproveError(null)
    setApproveSuccess(null)

    if (!approveReason.trim()) {
      setApproveError('سبب اعتماد وترحيل الجرد مطلوب.')
      return
    }

    try {
      await approveMutation.mutateAsync({
        sessionId: id,
        request: {
          concurrencyToken: session.concurrencyToken,
          reason: approveReason.trim(),
        },
      })

      setIsApproveOpen(false)
      setApproveSuccess('تم اعتماد الجرد وترحيل الفروق بنجاح وتحديث أرصدة المخزون.')
      setApproveReason('')
    } catch (err) {
      const parsed = parseInventoryError(err, 'تعذر اعتماد جلسة الجرد وترحيل الفروق.')
      setApproveError(parsed.message)
    }
  }

  const columns: ColumnDef<StockCountLine>[] = [
    {
      id: 'identity',
      header: 'هوية المخزون',
      cell: ({ row }) => (
        <span className="font-mono text-xs font-semibold text-slate-800">
          <BidiText>{row.stockIdentityId}</BidiText>
        </span>
      ),
    },
    {
      id: 'counted',
      header: 'الكمية الفعلية المعدودة',
      cell: ({ row }) => (
        <span className="font-mono text-sm font-bold text-slate-900">
          <BidiText>{row.countedQuantityText}</BidiText>
        </span>
      ),
    },
    {
      id: 'expected',
      header: 'الرصيد المتوقع بالنظام',
      cell: ({ row }) => (
        <span className="font-mono text-xs text-slate-600">
          <BidiText>{row.expectedQuantity ?? 'غير محدد'}</BidiText>
        </span>
      ),
    },
    {
      id: 'variance',
      header: 'فرق الجرد',
      cell: ({ row }) => {
        const variance = row.varianceQuantity
        if (!variance) return <span className="text-xs text-slate-400">—</span>
        const isZero = variance === '0' || variance === '0.00'
        const isPositive = !variance.startsWith('-') && !isZero
        return (
          <span
            className={`font-mono text-xs font-bold ${
              isZero ? 'text-slate-600' : isPositive ? 'text-emerald-700' : 'text-rose-700'
            }`}
          >
            <BidiText>{isPositive ? `+${variance}` : variance}</BidiText>
          </span>
        )
      },
    },
    {
      id: 'reviewState',
      header: 'حالة السطر',
      cell: ({ row }) => (
        <Badge variant={row.reviewState === 'POSTED' ? 'success' : 'secondary'} size="sm">
          {row.reviewState === 'POSTED' ? 'مرحّل' : 'قيد المراجعة'}
        </Badge>
      ),
    },
  ]

  if (sessionQuery.isLoading) {
    return (
      <div className="flex min-h-[350px] items-center justify-center text-sm text-slate-500">
        <ClipboardCheck className="me-2 size-5 animate-pulse text-emerald-600" />
        جاري تحميل جلسة الجرد...
      </div>
    )
  }

  if (sessionQuery.isError || !session) {
    const error = parseInventoryError(sessionQuery.error, 'تعذر تحميل جلسة الجرد.')
    return (
      <div className="space-y-4">
        <Button variant="ghost" size="sm" onClick={() => navigate('/inventory/counts')}>
          <ArrowLeft className="me-1.5 size-4" />
          العودة لقائمة الجرد
        </Button>
        <Card className="border-rose-200 bg-rose-50 p-6 text-rose-900">
          <h3 className="font-bold">{error.title}</h3>
          <p className="mt-1 text-sm">{error.message}</p>
        </Card>
      </div>
    )
  }

  const isPosted = session.status === 'Posted'

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <div className="space-y-1">
          <Button variant="ghost" size="sm" className="mb-1 text-xs text-slate-500" onClick={() => navigate('/inventory/counts')}>
            <ArrowLeft className="me-1 size-3.5" />
            العودة لجلسات الجرد
          </Button>
          <PageHeader
            title={`جلسة جرد المخزن: ${session.storeLocationId}`}
            subtitle={
              <span>
                نطاق الجرد: {session.scopeReference || 'شامل'} · تاريخ البدء:{' '}
                <BidiText>{new Date(session.createdAtUtc).toLocaleDateString('ar-EG')}</BidiText>
              </span>
            }
          />
        </div>

        <div className="flex items-center gap-2">
          <Badge
            variant={isPosted ? 'success' : 'warning'}
            size="lg"
            className="text-sm font-semibold"
          >
            {isPosted ? 'مرحّل ومكتمل' : 'جاري الجرد'}
          </Badge>

          {!isPosted && canReconcile && session.lines.length > 0 && (
            <Button
              size="sm"
              className="bg-emerald-600 hover:bg-emerald-700"
              onClick={() => {
                setIsApproveOpen(true)
                setApproveError(null)
              }}
            >
              <ShieldCheck className="me-1.5 size-4" />
              اعتماد الجرد وترحيل الفروق
            </Button>
          )}
        </div>
      </div>

      {approveSuccess && (
        <Card className="border-emerald-200 bg-emerald-50 p-4 text-emerald-900">
          <div className="flex items-center gap-2 font-semibold">
            <CheckCircle className="size-5 text-emerald-600" />
            {approveSuccess}
          </div>
        </Card>
      )}

      {/* Add Count Line Card (Only when not posted) */}
      {!isPosted && canPerform && (
        <Card className="border-slate-200 bg-white shadow-xs">
          <CardHeader className="pb-3">
            <CardTitle className="flex items-center gap-2 text-base">
              <Plus className="size-4 text-emerald-600" />
              تسجيل كمية معدودة
            </CardTitle>
          </CardHeader>
          <CardContent>
            <form onSubmit={handleAddLineSubmit} className="space-y-3">
              {addLineError && (
                <div className="rounded-md border border-rose-200 bg-rose-50 p-3 text-xs text-rose-800">
                  {addLineError}
                </div>
              )}

              <div className="grid gap-3 sm:grid-cols-3">
                <div className="sm:col-span-2">
                  <FormField label="الصنف وموضع المخزون" required>
                    <Combobox
                      options={storeIdentityOptions}
                      value={selectedStockIdentityId}
                      onChange={setSelectedStockIdentityId}
                      placeholder="اختر الصنف في هذا المخزن..."
                    />
                  </FormField>
                </div>
                <div>
                  <FormField label="الكمية المعدودة فعلياً" required hint="كنص عشري، مثال: 12 أو 0.5">
                    <Input
                      value={countedQuantityText}
                      onChange={(e) => setCountedQuantityText(e.target.value)}
                      placeholder="الكمية..."
                      required
                    />
                  </FormField>
                </div>
              </div>

              <div className="flex justify-end pt-2">
                <Button type="submit" size="sm" disabled={addLineMutation.isPending}>
                  {addLineMutation.isPending ? 'جاري التسجيل...' : 'تسجيل في كشف الجرد'}
                </Button>
              </div>
            </form>
          </CardContent>
        </Card>
      )}

      {/* Count Lines Table */}
      <Card className="border-slate-200 bg-white shadow-xs">
        <CardHeader>
          <CardTitle className="flex items-center justify-between text-base">
            <span className="flex items-center gap-2">
              <PackageCheck className="size-5 text-emerald-600" />
              كشف الأصناف والفروق الجردية
            </span>
            <span className="text-xs font-normal text-slate-500">
              إجمالي الأصناف: <BidiText className="font-bold font-mono">{session.lineCount}</BidiText>
            </span>
          </CardTitle>
        </CardHeader>
        <CardContent>
          <DataTable
            columns={columns}
            data={session.lines}
            emptyTitle="لا توجد أصناف مسجلة في هذه الجلسة بعد"
            emptyDescription="استخدم نموذج التسجيل أعلاه لإضافة الكميات المعدودة فعلياً."
          />

          {session.linesTotalPages > 1 && (
            <div className="mt-4">
              <Pagination
                pageIndex={page - 1}
                pageSize={25}
                totalCount={session.lineCount}
                onPageChange={(next) => setPage(next + 1)}
              />
            </div>
          )}
        </CardContent>
      </Card>

      {/* Approve and Post Count Dialog */}
      <Dialog open={isApproveOpen} onOpenChange={setIsApproveOpen}>
        <DialogContent className="max-w-md">
          <DialogHeader>
            <DialogTitle className="flex items-center gap-2 text-emerald-700">
              <ShieldCheck className="size-5" />
              اعتماد وترحيل فروق الجرد
            </DialogTitle>
            <DialogDescription>
              سيتم إنشاء حركات تسوية مخزنية آلية لكل صنف به فرق بين الرصيد المتوقع والمعدود وتحديث أرصدة الصيدلية.
            </DialogDescription>
          </DialogHeader>

          <form onSubmit={handleApproveSubmit} className="space-y-4 py-2">
            {approveError && (
              <div className="rounded-md border border-rose-200 bg-rose-50 p-3 text-xs text-rose-800">
                {approveError}
              </div>
            )}

            <div className="rounded-md border border-slate-200 bg-slate-50 p-3 text-xs text-slate-700">
              <p>عدد الأصناف في الجلسة: <BidiText className="font-mono font-bold">{session.lineCount}</BidiText></p>
              <p className="mt-1">
                ⚠️ في حالة حدوث حركة بيع أو صرف متزامنة غيرت الرصيد المتوقع أثناء الجرد، سيتم إعلامك بالتعارض لإعادة المراجعة دون فقد الكميات المدخلة.
              </p>
            </div>

            <FormField label="سبب الاعتماد والترحيل" required hint="سجل سبب إغلاق وترحيل الجرد للتدقيق">
              <Input
                value={approveReason}
                onChange={(e) => setApproveReason(e.target.value)}
                placeholder="مثال: اعتماد نتائج الجرد الدوري للفرع وترحيل الفروق..."
                required
              />
            </FormField>

            <DialogFooter className="mt-4">
              <Button type="button" variant="outline" onClick={() => setIsApproveOpen(false)}>
                إلغاء
              </Button>
              <Button type="submit" disabled={approveMutation.isPending} className="bg-emerald-600 hover:bg-emerald-700">
                {approveMutation.isPending ? 'جاري الاعتماد والترحيل...' : 'تأكيد وترحيل الجرد'}
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>
    </div>
  )
}
