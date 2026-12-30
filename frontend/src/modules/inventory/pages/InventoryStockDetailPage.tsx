import { formatFullDateTime } from '@/common/utils/date-formatter'
import { useMemo, useState } from 'react'
import {
  ArrowLeft,
  ArrowLeftRight,
  Boxes,
  Clock,
  Layers,
  PackageOpen,
  PackageSearch,
  Plus,
  ShieldAlert,
  SlidersHorizontal,
  Truck,
} from 'lucide-react'
import { useNavigate, useParams } from 'react-router-dom'
import {
  Badge,
  BatchDisplay,
  BidiText,
  Button,
  Card,
  CardContent,
  CardHeader,
  CardTitle,
  DataTable,
  ExpiryBadge,
  PackQuantityDisplay,
  PageHeader,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { CreateStockPositionDialog } from '../components/CreateStockPositionDialog'
import { useInventoryStockDetail, useInventoryStores } from '../hooks/use-inventory'
import type { StockIdentity } from '../types/inventory.types'
import { parseInventoryError } from '../utils/inventory-error'

export function InventoryStockDetailPage() {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const { data: currentUser } = useCurrentUser()
  const permissions = useMemo(() => new Set(currentUser?.permissions ?? []), [currentUser?.permissions])
  const [isCreatePositionOpen, setIsCreatePositionOpen] = useState(false)

  const detailQuery = useInventoryStockDetail(id)
  const detail = detailQuery.data

  const storesQuery = useInventoryStores({ page: 1, pageSize: 100 })
  const storeMap = useMemo(() => {
    const map = new Map<string, string>()
    for (const store of storesQuery.data?.items ?? []) {
      map.set(store.id, `${store.nameAr} (${store.code})`)
    }
    return map
  }, [storesQuery.data?.items])

  const positionColumns: ColumnDef<StockIdentity>[] = [
    {
      id: 'store',
      header: 'المخزن',
      cell: ({ row }) => (
        <span className="font-semibold text-slate-800">
          {storeMap.get(row.storeLocationId) ?? 'المخزن'}
        </span>
      ),
    },
    {
      id: 'unit',
      header: 'الوحدة',
      cell: ({ row }) => {
        const level = detail?.approvedPackaging?.levels?.find((l) => l.unit.id === row.unitDefinitionId)
        return <Badge variant="secondary">{level?.unit.nameAr ?? 'وحدة معتمدة'}</Badge>
      },
    },
    {
      id: 'batch',
      header: 'التشغيلة والصلاحية',
      cell: ({ row }) => (
        <div className="flex flex-col gap-1">
          {row.expiryDate && <ExpiryBadge expiryDate={row.expiryDate} />}
          {row.batchReference ? (
            <BatchDisplay batchNumber={row.batchReference} expiryDate={row.expiryDate ?? undefined} />
          ) : (
            <span className="text-[11px] text-slate-400">
              {row.batchIdentityStatus === 'ExpiryOnly' ? 'صلاحية فقط بدون رقم تشغيلة' : row.batchIdentityStatus === 'Absent' ? 'بدون تشغيلة' : 'غير مسجلة'}
            </span>
          )}
        </div>
      ),
    },
    {
      id: 'quantity',
      header: 'الرصيد الفعلي',
      cell: ({ row }) => (
        <PackQuantityDisplay
          display={row.quantityDisplay}
          quantity={row.quantity}
          exactNumerator={row.exactQuantityNumerator}
          exactDenominator={row.exactQuantityDenominator}
          isUnestablished={row.stockStatus === 'NotEstablished' || row.quantity === null}
          unestablishedMessage="الرصيد غير مُثبت"
        />
      ),
    },
    {
      id: 'provenance',
      header: 'المصدر',
      cell: ({ row }) => (
        <Badge variant={row.provenance === 'MODERN' ? 'success' : 'warning'}>
          {row.provenance === 'MODERN' ? 'نظام حديث' : 'سجل سابق (Legacy)'}
        </Badge>
      ),
    },
    {
      id: 'actions',
      header: 'إجراءات',
      align: 'end',
      cell: ({ row }) => (
        <div className="flex items-center justify-end gap-1.5">
          {permissions.has('inventory.stock.adjust') && (
            <Button
              variant="outline"
              size="sm"
              className="h-7 text-xs"
              onClick={() => navigate(`/inventory/adjustments?stockIdentityId=${row.id}`)}
            >
              تعديل
            </Button>
          )}
          {permissions.has('inventory.transfer.create') && (
            <Button
              variant="outline"
              size="sm"
              className="h-7 text-xs text-blue-700"
              onClick={() => navigate(`/inventory/transfers?sourceStockIdentityId=${row.id}`)}
            >
              تحويل
            </Button>
          )}
        </div>
      ),
    },
  ]

  if (detailQuery.isLoading) {
    return (
      <div className="flex min-h-[350px] items-center justify-center text-sm text-slate-500">
        <Boxes className="me-2 size-5 animate-pulse text-emerald-600" />
        جاري تحميل تفاصيل رصيد الصنف...
      </div>
    )
  }

  if (detailQuery.isError || !detail) {
    const error = parseInventoryError(detailQuery.error, 'تعذر تحميل تفاصيل رصيد الصنف.')
    return (
      <div className="space-y-4">
        <Button variant="ghost" size="sm" onClick={() => navigate('/inventory/stock')}>
          <ArrowLeft className="me-1.5 size-4" />
          العودة لقائمة المخزون
        </Button>
        <Card className="border-rose-200 bg-rose-50 p-6 text-rose-900">
          <h3 className="font-bold">{error.title}</h3>
          <p className="mt-1 text-sm">{error.message}</p>
          <Button variant="outline" size="sm" className="mt-4" onClick={() => void detailQuery.refetch()}>
            إعادة المحاولة
          </Button>
        </Card>
      </div>
    )
  }

  const item = detail.item
  const isEstablished = detail.historyStatus === 'ESTABLISHED'
  const packaging = detail.approvedPackaging

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
        <div className="space-y-1">
          <Button variant="ghost" size="sm" className="mb-1 text-xs text-slate-500" onClick={() => navigate('/inventory/stock')}>
            <ArrowLeft className="me-1 size-3.5" />
            العودة للرصيد والمخزون
          </Button>
          <PageHeader
            title={item.nameAr}
            subtitle={
              item.nameEn ? (
                <span>
                  <BidiText>{item.nameEn}</BidiText> · كود الصنف: <BidiText className="font-mono">{item.primaryIdentifier || 'بدون كود'}</BidiText>
                </span>
              ) : (
                <span>كود الصنف: <BidiText className="font-mono">{item.primaryIdentifier || 'بدون كود'}</BidiText></span>
              )
            }
          />
        </div>
        <div className="flex flex-wrap items-center gap-2">
          {permissions.has('inventory.stock.adjust') && (
            <Button size="sm" onClick={() => navigate(`/inventory/adjustments?productId=${item.productId}`)}>
              <SlidersHorizontal className="me-1.5 size-4" />
              تعديل الرصيد
            </Button>
          )}
          {permissions.has('inventory.transfer.create') && (
            <Button variant="outline" size="sm" onClick={() => navigate(`/inventory/transfers?productId=${item.productId}`)}>
              <Truck className="me-1.5 size-4" />
              تحويل لمخزن آخر
            </Button>
          )}
          {permissions.has('inventory.history.view') && (
            <Button variant="outline" size="sm" onClick={() => navigate(`/inventory/movements?catalogProductId=${item.productId}&productName=${encodeURIComponent(item.nameAr)}`)}>
              <ArrowLeftRight className="me-1.5 size-4" />
              سجل الحركات
            </Button>
          )}
        </div>
      </div>

      {/* Overview Cards */}
      <div className="grid gap-4 md:grid-cols-3">
        <Card className="border-slate-200 bg-white shadow-xs">
          <CardHeader className="pb-2">
            <CardTitle className="text-xs font-semibold text-slate-500">حالة الرصيد الإجمالية</CardTitle>
          </CardHeader>
          <CardContent>
            <div className="space-y-2">
              <Badge variant={isEstablished ? 'success' : 'warning'} dot size="lg">
                {isEstablished ? 'رصيد مثبت ومعتمد' : 'لم يُعتمد رصيد لهذا الصنف'}
              </Badge>
              <div className="pt-2">
                <p className="text-xs text-slate-500">الرصيد الفعلي المتوفر:</p>
                <div className="mt-1 text-lg font-bold text-slate-900">
                  <PackQuantityDisplay
                    display={item.quantityDisplay}
                    quantity={item.quantity}
                    exactNumerator={item.exactQuantityNumerator}
                    exactDenominator={item.exactQuantityDenominator}
                    isUnestablished={!isEstablished}
                    unestablishedMessage="لم يُعتمد رصيد لهذا الصنف"
                  />
                </div>
              </div>
            </div>
          </CardContent>
        </Card>

        <Card className="border-slate-200 bg-white shadow-xs">
          <CardHeader className="pb-2">
            <CardTitle className="text-xs font-semibold text-slate-500">مصدر الدليل وحالة الوحدة</CardTitle>
          </CardHeader>
          <CardContent className="space-y-2 text-sm">
            <div>
              <span className="text-xs text-slate-500">مصدر الدليل:</span>
              <p className="font-semibold text-slate-800">
                {item.evidenceSource === 'POSTED_MOVEMENTS'
                  ? 'حركات مخزون مرحلة'
                  : item.evidenceSource === 'NO_APPROVED_OPENING_BALANCE'
                  ? 'لا يوجد رصيد افتتاحي معتمد'
                  : item.evidenceSource}
              </p>
            </div>
            <div>
              <span className="text-xs text-slate-500">حالة وحدة الصنف:</span>
              <p className="font-semibold text-slate-800">
                <Badge variant={item.unitEvidenceStatus === 'Approved' ? 'info' : 'secondary'}>
                  {item.unitEvidenceStatus === 'Approved' ? 'معتمدة للاستخدام' : 'غير محسومة'}
                </Badge>
              </p>
            </div>
          </CardContent>
        </Card>

        <Card className="border-slate-200 bg-white shadow-xs">
          <CardHeader className="pb-2">
            <CardTitle className="text-xs font-semibold text-slate-500">تاريخ آخر حركة وتحديث</CardTitle>
          </CardHeader>
          <CardContent className="space-y-2 text-sm">
            <div className="flex items-center gap-1.5 text-slate-700">
              <Clock className="size-4 text-slate-400" />
              <span>
                {item.asOfUtc ? (
                  <BidiText>{formatFullDateTime(item.asOfUtc)}</BidiText>
                ) : (
                  'لا توجد حركات تشغيلية مسجلة في PharmaCore'
                )}
              </span>
            </div>
            <p className="text-xs text-slate-500">{detail.historyMessage}</p>
          </CardContent>
        </Card>
      </div>

      {/* Unresolved reasons / Decision Gates if open */}
      {detail.decisionGates && detail.decisionGates.length > 0 && !isEstablished && (
        <Card className="border-amber-200 bg-amber-50/70 p-4">
          <div className="flex items-start gap-3">
            <ShieldAlert className="mt-0.5 size-5 text-amber-700" />
            <div className="space-y-1">
              <h4 className="font-bold text-amber-900 text-sm">بوابات القرار واستيراد البيانات التاريخية (Cutover)</h4>
              <p className="text-xs text-amber-800">
                بوابات القرار المفتوحة تخص استيراد ومطابقة البيانات التاريخية السابقة (Legacy Data). بالنسبة للأصناف المعرفة حديثاً في الكتالوج مع عبوة معتمدة، يمكن إنشاء موضع مخزون وتسجيل رصيد بداية تشغيلي معتمد فورياً.
              </p>
              <div className="mt-2 grid gap-2 sm:grid-cols-2">
                {detail.decisionGates.map((gate) => (
                  <div key={gate.code} className="rounded-md border border-amber-200 bg-white p-2.5 text-xs">
                    <span className="font-mono font-bold text-amber-900">{gate.code}</span>: {gate.message}
                  </div>
                ))}
              </div>
            </div>
          </div>
        </Card>
      )}

      {/* Approved Packaging Snapshot */}
      {packaging ? (
        <Card className="border-slate-200 bg-white shadow-xs">
          <CardHeader>
            <CardTitle className="flex items-center gap-2 text-base">
              <PackageOpen className="size-5 text-emerald-600" />
              دليل العبوة والوحدات المعتمدة للصنف
              <Badge variant="outline" className="ms-2">
                الإصدار <BidiText>v{packaging.versionNumber}</BidiText>
              </Badge>
            </CardTitle>
          </CardHeader>
          <CardContent className="space-y-4">
            <div className="grid gap-3 sm:grid-cols-3">
              {packaging.levels.map((level) => (
                <div key={level.id} className="rounded-xl border border-slate-200 bg-slate-50/50 p-4">
                  <div className="flex items-center justify-between">
                    <span className="text-xs font-semibold text-slate-500">المستوى {level.levelOrder}</span>
                    <Badge variant={level.levelOrder === 1 ? 'info' : 'secondary'} size="sm">
                      {level.levelOrder === 1 ? 'الوحدة المرجعية' : 'وحدة تجزئة'}
                    </Badge>
                  </div>
                  <p className="mt-2 text-lg font-bold text-slate-900">{level.unit.nameAr}</p>
                  <p className="mt-1 text-xs text-slate-600">
                    المعامل بالنسبة للعلبة: <BidiText className="font-mono font-semibold">{level.unitsPerReferenceUnit}</BidiText>
                  </p>
                  <div className="mt-3 flex gap-2 text-[11px] text-slate-500">
                    {level.sellable && <span className="text-emerald-700">✓ قابلة للبيع</span>}
                    {level.purchasable && <span className="text-blue-700">✓ قابلة للشراء</span>}
                  </div>
                </div>
              ))}
            </div>
            <p className="text-xs text-slate-500">
              تُستخدم هذه اللقطة المعتمدة كمرجع لتحويل الكميات بين العلبة والشريط والقرص، ولا تثبت بمفردها رصيداً دون حركة مخزون معتمدة.
            </p>
          </CardContent>
        </Card>
      ) : (
        <Card className="border-slate-200 bg-white p-5 text-center text-sm text-slate-500">
          <PackageSearch className="mx-auto mb-2 size-8 text-slate-400" />
          لم يتم اعتماد تعريف عبوة لهذا الصنف بعد في كتالوج الأصناف.
        </Card>
      )}

      {/* Stock Positions */}
      <Card className="border-slate-200 bg-white shadow-xs">
        <CardHeader className="flex flex-row items-center justify-between pb-3">
          <CardTitle className="flex items-center gap-2 text-base">
            <Layers className="size-5 text-emerald-600" />
            مواضع وأرصدة المخزون حسب المخزن والتشغيلة
          </CardTitle>
          {permissions.has('inventory.reconcile') && (
            <Button
              size="sm"
              variant="outline"
              className="gap-1.5 text-xs text-emerald-700 hover:text-emerald-800"
              onClick={() => setIsCreatePositionOpen(true)}
            >
              <Plus className="size-3.5" />
              إضافة موضع مخزون
            </Button>
          )}
        </CardHeader>
        <CardContent>
          <DataTable
            columns={positionColumns}
            data={detail.positions ?? []}
            emptyTitle="لا توجد مواضع مخزون مسجلة لهذا الصنف"
            emptyDescription="يمكنك تسجيل رصيد بداية أو إضافة موضع مخزون جديد من خلال شاشات الإدارة."
          />
        </CardContent>
      </Card>

      <CreateStockPositionDialog
        open={isCreatePositionOpen}
        onOpenChange={setIsCreatePositionOpen}
        initialProductId={id}
      />
    </div>
  )
}
