import { formatFullDateTime } from '@/common/utils/date-formatter'
import { useEffect, useMemo, useState } from 'react'
import { CheckCircle2, FileSpreadsheet, Lock, Play, Plus } from 'lucide-react'
import { useSearchParams } from 'react-router-dom'
import {
  Badge,
  BidiText,
  Button,
  Card,
  Combobox,
  DataTable,
  Dialog,
  DialogCancelButton,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  FilterBar,
  FormField,
  Input,
  PageHeader,
  Pagination,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { StockPositionSelector } from '../components/StockPositionSelector'
import {
  useActivateOpeningBaseline,
  useApproveOpeningBaseline,
  useCreateOpeningBaseline,
  useOpeningBaselines,
  useStockIdentities,
} from '../hooks/use-inventory'
import type { OpeningBaseline, OpeningBaselineStatus, ReconciliationStatus } from '../types/inventory.types'
import { parseInventoryError } from '../utils/inventory-error'
import { isValidPositiveQuantity } from '../utils/packaging-quantity'

const statusOptions = [
  { value: '', label: 'كل الحالات' },
  { value: 'Draft', label: 'قيد المراجعة' },
  { value: 'Approved', label: 'معتمد' },
  { value: 'Activated', label: 'نشط في المخزن' },
  { value: 'Blocked', label: 'محجوب' },
  { value: 'Rejected', label: 'مرفوض' },
]

export function InventoryOpeningBalancesPage() {
  const [searchParams] = useSearchParams()
  const { data: currentUser } = useCurrentUser()
  const permissions = useMemo(() => new Set(currentUser?.permissions ?? []), [currentUser?.permissions])
  const canPrepare = permissions.has('inventory.opening.prepare')
  const canApprove = permissions.has('inventory.opening.approve')

  const initialStockIdentityId = searchParams.get('stockIdentityId') ?? ''
  const initialProductId = searchParams.get('productId') ?? ''

  const [status, setStatus] = useState<OpeningBaselineStatus | ''>('')
  const [reconciliationStatus, setReconciliationStatus] = useState<ReconciliationStatus | ''>('')
  const [page, setPage] = useState(1)

  // Create baseline dialog state
  const [isCreateOpen, setIsCreateOpen] = useState(Boolean(initialStockIdentityId))
  const [selectedStockIdentityId, setSelectedStockIdentityId] = useState(initialStockIdentityId)
  const [selectedIdentityDetails, setSelectedIdentityDetails] = useState<{
    productId: string
    storeId: string
    unitId: string
    unitName?: string
  } | null>(null)
  const [rawQuantityText, setRawQuantityText] = useState('')
  const mappingVersion = 'manual-modern-v1'
  const [reason, setReason] = useState('')
  const [createError, setCreateError] = useState<string | null>(null)
  const [idempotencyKey, setIdempotencyKey] = useState(
    () => `opening-${Date.now()}-${Math.random().toString(36).slice(2, 7)}`
  )

  useEffect(() => {
    if (initialStockIdentityId) {
      setSelectedStockIdentityId(initialStockIdentityId)
      setIsCreateOpen(true)
    }
  }, [initialStockIdentityId])

  // Approve / Activate baseline modal state
  const [actionBaseline, setActionBaseline] = useState<OpeningBaseline | null>(null)
  const [actionType, setActionType] = useState<'approve' | 'activate'>('approve')
  const [actionReason, setActionReason] = useState('')
  const [actionError, setActionError] = useState<string | null>(null)

  const baselinesQuery = useOpeningBaselines({
    page,
    pageSize: 25,
    status: status ? (status as OpeningBaselineStatus) : undefined,
    reconciliationStatus: reconciliationStatus ? (reconciliationStatus as ReconciliationStatus) : undefined,
  })

  // Fallback identity query if details not passed through selector
  const fallbackIdentityQuery = useStockIdentities(
    selectedStockIdentityId ? { page: 1, pageSize: 1 } : undefined
  )

  const createMutation = useCreateOpeningBaseline()
  const approveMutation = useApproveOpeningBaseline()
  const activateMutation = useActivateOpeningBaseline()

  const handleOpenCreate = () => {
    setIdempotencyKey(`opening-${Date.now()}-${Math.random().toString(36).slice(2, 7)}`)
    setCreateError(null)
    setIsCreateOpen(true)
  }

  const handleCreateSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setCreateError(null)

    if (!selectedStockIdentityId) {
      setCreateError('يرجى اختيار موضع المخزون أو الصنف.')
      return
    }

    const unitId =
      selectedIdentityDetails?.unitId ??
      (fallbackIdentityQuery.data?.items ?? []).find((id) => id.id === selectedStockIdentityId)?.unitDefinitionId

    if (!unitId) {
      setCreateError('تعذر تحديد وحدة المخزون للموضع المختار.')
      return
    }

    if (!rawQuantityText.trim() || !isValidPositiveQuantity(rawQuantityText)) {
      setCreateError('الكمية الافتتاحية مطلوبة ويجب أن تكون كمية صحيحة أكبر من الصفر.')
      return
    }

    try {
      await createMutation.mutateAsync({
        stockIdentityId: selectedStockIdentityId,
        unitDefinitionId: unitId,
        sourceType: 'ManualModern',
        rawQuantityText: rawQuantityText.trim(),
        mappingVersion: mappingVersion.trim() || 'manual-modern-v1',
        idempotencyKey,
        reason: reason.trim() || null,
      })
      setIsCreateOpen(false)
      setSelectedStockIdentityId('')
      setSelectedIdentityDetails(null)
      setRawQuantityText('')
      setReason('')
      setIdempotencyKey(`opening-${Date.now()}-${Math.random().toString(36).slice(2, 7)}`)
    } catch (err) {
      const parsed = parseInventoryError(err, 'تعذر إنشاء رصيد البداية.')
      setCreateError(parsed.message)
    }
  }

  const handleActionSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    if (!actionBaseline) return
    setActionError(null)

    if (!actionReason.trim()) {
      setActionError('سبب الإجراء مطلوب.')
      return
    }

    try {
      if (actionType === 'approve') {
        await approveMutation.mutateAsync({
          baselineId: actionBaseline.id,
          request: {
            concurrencyToken: actionBaseline.concurrencyToken,
            reason: actionReason.trim(),
          },
        })
      } else {
        await activateMutation.mutateAsync({
          baselineId: actionBaseline.id,
          request: {
            concurrencyToken: actionBaseline.concurrencyToken,
            reason: actionReason.trim(),
          },
        })
      }
      setActionBaseline(null)
      setActionReason('')
    } catch (err) {
      const parsed = parseInventoryError(err, `تعذر ${actionType === 'approve' ? 'اعتماد' : 'تفعيل'} رصيد البداية.`)
      setActionError(parsed.message)
    }
  }

  const columns: ColumnDef<OpeningBaseline>[] = [
    {
      id: 'sourceType',
      header: 'نوع المصدر',
      cell: ({ row }) => (
        <Badge variant={row.sourceType === 'ManualModern' ? 'info' : 'warning'}>
          {row.sourceType === 'ManualModern' ? 'يدوي حديث' : 'لقطة سابقة (Legacy)'}
        </Badge>
      ),
    },
    {
      id: 'quantity',
      header: 'الكمية المسجلة',
      cell: ({ row }) => (
        <div className="font-mono text-sm font-bold text-slate-900">
          <BidiText>{row.rawQuantityText}</BidiText>
        </div>
      ),
    },
    {
      id: 'status',
      header: 'الحالة',
      cell: ({ row }) => {
        const variant =
          row.status === 'Activated'
            ? 'success'
            : row.status === 'Approved'
            ? 'info'
            : row.status === 'Draft'
            ? 'warning'
            : 'secondary'
        const label =
          row.status === 'Activated'
            ? 'نشط بالمخزن'
            : row.status === 'Approved'
            ? 'معتمد'
            : row.status === 'Draft'
            ? 'قيد المراجعة'
            : row.status === 'Blocked'
            ? 'محجوب'
            : 'مرفوض'
        return <Badge variant={variant}>{label}</Badge>
      },
    },
    {
      id: 'reconciliation',
      header: 'المطابقة',
      cell: ({ row }) => {
        const label =
          row.reconciliationStatus === 'Matched'
            ? 'مطابق'
            : row.reconciliationStatus === 'Pending'
            ? 'قيد المراجعة'
            : row.reconciliationStatus === 'Discrepant'
            ? 'يوجد فرق'
            : row.reconciliationStatus
        return <span className="text-xs text-slate-600">{label}</span>
      },
    },
    {
      id: 'decisionCodes',
      header: 'بوابات القرار',
      cell: ({ row }) =>
        row.decisionCodes.length > 0 ? (
          <div className="flex flex-wrap gap-1">
            {row.decisionCodes.map((code) => (
              <Badge key={code} variant="outline" size="sm" className="font-mono text-[10px]">
                {code}
              </Badge>
            ))}
          </div>
        ) : (
          <span className="text-xs text-slate-400">—</span>
        ),
    },
    {
      id: 'date',
      header: 'تاريخ الإنشاء',
      cell: ({ row }) => (
        <span className="text-xs text-slate-500">
          <BidiText>{formatFullDateTime(row.createdAtUtc)}</BidiText>
        </span>
      ),
    },
    {
      id: 'actions',
      header: 'إجراءات',
      align: 'end',
      cell: ({ row }) => {
        if (row.sourceType !== 'ManualModern') {
          return (
            <span className="flex items-center gap-1 text-[11px] text-amber-700">
              <Lock className="size-3" />
              محجوب (INV-D03/D12)
            </span>
          )
        }

        if (row.status === 'Draft' && canApprove) {
          return (
            <Button
              variant="outline"
              size="sm"
              className="h-7 text-xs text-blue-700 hover:bg-blue-50"
              onClick={() => {
                setActionBaseline(row)
                setActionType('approve')
                setActionReason('')
                setActionError(null)
              }}
            >
              <CheckCircle2 className="me-1 size-3.5" />
              اعتماد
            </Button>
          )
        }

        if (row.status === 'Approved' && canApprove) {
          return (
            <Button
              variant="outline"
              size="sm"
              className="h-7 text-xs text-emerald-700 hover:bg-emerald-50"
              onClick={() => {
                setActionBaseline(row)
                setActionType('activate')
                setActionReason('')
                setActionError(null)
              }}
            >
              <Play className="me-1 size-3.5" />
              تفعيل الرصيد
            </Button>
          )
        }

        if (row.status === 'Activated') {
          return <span className="text-xs font-semibold text-emerald-700">✓ تم التفعيل</span>
        }

        return <span className="text-xs text-slate-400">—</span>
      },
    },
  ]

  const activeFilterCount = (status ? 1 : 0) + (reconciliationStatus ? 1 : 0)
  const parsedError = baselinesQuery.error ? parseInventoryError(baselinesQuery.error) : null

  return (
    <div className="space-y-5">
      <PageHeader
        title="أرصدة البداية"
        subtitle="تسجيل واعتماد رصيد بداية المخزن للأصناف مع إثبات التشغيلة وتاريخ الصلاحية."
        primaryAction={
          canPrepare
            ? {
                label: 'إضافة رصيد بداية',
                icon: <Plus className="size-4 shrink-0" />,
                onClick: handleOpenCreate,
              }
            : undefined
        }
      />

      <Card className="border border-slate-200 bg-white p-4 shadow-xs">
        <FilterBar activeFilterCount={activeFilterCount} onResetFilters={() => { setStatus(''); setReconciliationStatus(''); setPage(1) }}>
          <div className="flex flex-wrap items-center gap-3">
            <div className="w-44">
              <Combobox
                options={statusOptions}
                value={status}
                onChange={(val) => {
                  setStatus(val as OpeningBaselineStatus | '')
                  setPage(1)
                }}
                placeholder="حالة رصيد البداية..."
              />
            </div>
          </div>
        </FilterBar>
      </Card>

      <DataTable
        columns={columns}
        data={baselinesQuery.data?.items ?? []}
        isLoading={baselinesQuery.isLoading}
        error={parsedError ? parsedError.message : null}
        onRetry={() => void baselinesQuery.refetch()}
        isFiltered={activeFilterCount > 0}
        onResetFilters={() => { setStatus(''); setPage(1) }}
        emptyTitle="لا توجد أرصدة بداية مسجلة"
        emptyDescription="يمكنك تسجيل رصيد بداية تشغيلي يدوي حديث من خلال زر الإضافة."
      />

      <Pagination
        pageIndex={page - 1}
        pageSize={25}
        totalCount={baselinesQuery.data?.totalCount ?? 0}
        onPageChange={(next) => setPage(next + 1)}
      />

      {/* Create Opening Baseline Dialog */}
      <Dialog open={isCreateOpen} onOpenChange={setIsCreateOpen}>
        <DialogContent className="max-w-xl" dir="rtl">
          <DialogHeader>
            <DialogTitle className="flex items-center gap-2">
              <FileSpreadsheet className="size-5 text-emerald-600" />
              إضافة رصيد بداية لصنف
            </DialogTitle>
            <DialogDescription>
              سجل الكمية الفعلية للصنف في المخزن تمهيداً لمراجعتها واعتمادها كرصيد متاح.
            </DialogDescription>
          </DialogHeader>

          <form onSubmit={handleCreateSubmit} noValidate className="space-y-4 py-2">
            {createError && (
              <div className="rounded-md border border-rose-200 bg-rose-50 p-3 text-xs text-rose-800">
                {createError}
              </div>
            )}

            <StockPositionSelector
              value={selectedStockIdentityId}
              initialProductId={initialProductId || undefined}
              onChange={(id, details) => {
                setSelectedStockIdentityId(id)
                if (details) setSelectedIdentityDetails(details)
                setCreateError(null)
              }}
              required
              globalScanner
              scannerScope="dialog"
              hint="امسح باركود الصنف من أي مكان في النافذة، أو اختر موضع المخزون الذي سيتم ربط الرصيد الافتتاحي به"
            />

            <FormField label="الكمية الافتتاحية" required hint="أدخل الكمية بالعبوة المعتمدة، مثال: 10 أو 5">
              <Input
                value={rawQuantityText}
                onChange={(e) => setRawQuantityText(e.target.value)}
                placeholder="أدخل الكمية، مثال: 10..."
                className="font-bold text-base"
                required
              />
            </FormField>

            <FormField label="السبب أو الملاحظات">
              <Input
                value={reason}
                onChange={(e) => setReason(e.target.value)}
                placeholder="مثال: رصيد افتتاحي معتمد عند بدء تشغيل الفرع..."
              />
            </FormField>

            <DialogFooter className="mt-4">
              <DialogCancelButton onClick={() => setIsCreateOpen(false)}>
                إلغاء
              </DialogCancelButton>
              <Button type="submit" disabled={createMutation.isPending}>
                {createMutation.isPending ? 'جاري الحفظ...' : 'حفظ الرصيد'}
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>

      {/* Action Dialog (Approve / Activate) */}
      <Dialog open={Boolean(actionBaseline)} onOpenChange={(open) => !open && setActionBaseline(null)}>
        <DialogContent className="max-w-md">
          <DialogHeader>
            <DialogTitle className="flex items-center gap-2">
              {actionType === 'approve' ? (
                <CheckCircle2 className="size-5 text-blue-600" />
              ) : (
                <Play className="size-5 text-emerald-600" />
              )}
              {actionType === 'approve' ? 'اعتماد رصيد البداية' : 'تفعيل رصيد البداية التشغيلي'}
            </DialogTitle>
            <DialogDescription>
              {actionType === 'approve'
                ? 'اعتماد رصيد البداية بعد مراجعة دقة الكمية وتطابقها مع تعريف العبوة المعتمد.'
                : 'تفعيل رصيد البداية ينشئ الرصيد الفعلي في المخزن ويبدأ احتساب الحركات التشغيلية عليه.'}
            </DialogDescription>
          </DialogHeader>

          <form onSubmit={handleActionSubmit} className="space-y-4 py-2">
            {actionError && (
              <div className="rounded-md border border-rose-200 bg-rose-50 p-3 text-xs text-rose-800">
                {actionError}
              </div>
            )}

            <div className="rounded-md border border-slate-200 bg-slate-50 p-3 text-xs text-slate-700">
              <p>الكمية: <BidiText className="font-mono font-bold">{actionBaseline?.rawQuantityText}</BidiText></p>
              <p className="mt-1">المصدر: {actionBaseline?.sourceType}</p>
            </div>

            <FormField label="سبب الإجراء" required hint="سجل سبب الاعتماد أو التفعيل في سجل التدقيق">
              <Input
                value={actionReason}
                onChange={(e) => setActionReason(e.target.value)}
                placeholder="أدخل سبب الاعتماد/التفعيل..."
                required
              />
            </FormField>

            <DialogFooter className="mt-4">
              <DialogCancelButton onClick={() => setActionBaseline(null)}>
                إلغاء
              </DialogCancelButton>
              <Button
                type="submit"
                disabled={actionType === 'approve' ? approveMutation.isPending : activateMutation.isPending}
              >
                {actionType === 'approve'
                  ? approveMutation.isPending
                    ? 'جاري الاعتماد...'
                    : 'تأكيد الاعتماد'
                  : activateMutation.isPending
                  ? 'جاري التفعيل...'
                  : 'تأكيد التفعيل'}
              </Button>
            </DialogFooter>
          </form>
        </DialogContent>
      </Dialog>
    </div>
  )
}
