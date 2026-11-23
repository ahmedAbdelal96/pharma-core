import { useEffect, useMemo, useState } from 'react'
import { ArrowLeft, CheckCircle2 } from 'lucide-react'
import { useNavigate, useSearchParams } from 'react-router-dom'
import {
  BidiText,
  Button,
  Card,
  Combobox,
  FormActions,
  FormField,
  FormSection,
  Input,
  PackQuantityDisplay,
  PageHeader,
} from '@/common/components'
import { useCurrentUser } from '@/modules/identity'
import { useInventoryStockDetail, usePostTransfer, useStockIdentities } from '../hooks/use-inventory'
import { parseInventoryError } from '../utils/inventory-error'

export function InventoryTransfersPage() {
  const navigate = useNavigate()
  const [searchParams] = useSearchParams()
  const preselectedSourceId = searchParams.get('sourceStockIdentityId')
  const preselectedProductId = searchParams.get('productId')

  const { data: currentUser } = useCurrentUser()
  const permissions = useMemo(() => new Set(currentUser?.permissions ?? []), [currentUser?.permissions])
  const canTransfer = permissions.has('inventory.transfer.create')

  const identitiesQuery = useStockIdentities({ page: 1, pageSize: 100 })
  const identities = identitiesQuery.data?.items ?? []

  const [sourceId, setSourceId] = useState(preselectedSourceId || '')
  const [destinationId, setDestinationId] = useState('')
  const [quantityText, setQuantityText] = useState('')
  const [reason, setReason] = useState('')
  const [sourceDocumentId, setSourceDocumentId] = useState(`TR-${new Date().toISOString().slice(0, 10).replace(/-/g, '')}`)
  const [error, setError] = useState<string | null>(null)
  const [successResult, setSuccessResult] = useState<{ transferId?: string; id?: string } | null>(null)

  useEffect(() => {
    if (preselectedSourceId && identities.some((i) => i.id === preselectedSourceId)) {
      setSourceId(preselectedSourceId)
    } else if (preselectedProductId && !sourceId) {
      const match = identities.find((i) => i.catalogProductId === preselectedProductId)
      if (match) setSourceId(match.id)
    }
  }, [preselectedSourceId, preselectedProductId, identities, sourceId])

  const sourceIdentity = useMemo(() => identities.find((i) => i.id === sourceId), [identities, sourceId])
  const destinationIdentity = useMemo(() => identities.find((i) => i.id === destinationId), [identities, destinationId])

  // Compatible destinations: same product, different store
  const compatibleDestinations = useMemo(() => {
    if (!sourceIdentity) return []
    return identities.filter(
      (item) =>
        item.catalogProductId === sourceIdentity.catalogProductId &&
        item.storeLocationId !== sourceIdentity.storeLocationId
    )
  }, [identities, sourceIdentity])

  const productDetailQuery = useInventoryStockDetail(sourceIdentity?.catalogProductId)
  const packaging = productDetailQuery.data?.approvedPackaging

  const sourceOptions = useMemo(() => {
    return identities.map((item) => ({
      value: item.id,
      label: `موضع: ${item.id.slice(0, 8)}... (${item.stockStatus}) - رصيد: ${item.quantityDisplay || item.quantity || '0'}`,
    }))
  }, [identities])

  const destinationOptions = useMemo(() => {
    return compatibleDestinations.map((item) => ({
      value: item.id,
      label: `وجهة: ${item.id.slice(0, 8)}... (${item.stockStatus}) - رصيد: ${item.quantityDisplay || item.quantity || '0'}`,
    }))
  }, [compatibleDestinations])

  const unitOptions = useMemo(() => {
    if (!packaging?.levels) {
      if (sourceIdentity) {
        return [{ value: sourceIdentity.unitDefinitionId, label: 'الوحدة المعتمدة' }]
      }
      return []
    }
    return packaging.levels.map((level) => ({
      value: level.unit.id,
      label: `${level.unit.nameAr} (معامل: ${level.unitsPerReferenceUnit})`,
    }))
  }, [packaging, sourceIdentity])

  const [selectedUnitId, setSelectedUnitId] = useState(sourceIdentity?.unitDefinitionId || '')

  useEffect(() => {
    if (sourceIdentity && !selectedUnitId) {
      setSelectedUnitId(sourceIdentity.unitDefinitionId)
    }
  }, [sourceIdentity, selectedUnitId])

  const transferMutation = usePostTransfer()

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setError(null)
    setSuccessResult(null)

    if (!sourceId || !sourceIdentity) {
      setError('يرجى اختيار موضع المخزون المصدر.')
      return
    }

    if (!destinationId || !destinationIdentity) {
      setError('يرجى اختيار موضع المخزون الوجهة.')
      return
    }

    if (sourceIdentity.storeLocationId === destinationIdentity.storeLocationId) {
      setError('مخزن المصدر والوجهة يجب أن يكونا مختلفين.')
      return
    }

    if (!quantityText.trim()) {
      setError('كمية التحويل مطلوبة.')
      return
    }

    const idempotencyKey = `transfer-${sourceId}-${destinationId}-${Date.now()}`

    try {
      const result = await transferMutation.mutateAsync({
        sourceStockIdentityId: sourceId,
        destinationStockIdentityId: destinationId,
        unitDefinitionId: selectedUnitId || sourceIdentity.unitDefinitionId,
        quantityText: quantityText.trim(),
        sourceModule: 'Inventory',
        sourceDocumentId: sourceDocumentId.trim(),
        reason: reason.trim() || 'تحويل بين المخازن',
        idempotencyKey,
      })

      setSuccessResult({ transferId: result.transferId ?? undefined, id: result.id })
      setQuantityText('')
      setReason('')
    } catch (err) {
      const parsed = parseInventoryError(err, 'تعذر تنفيذ عملية التحويل.')
      setError(parsed.message)
    }
  }

  return (
    <div className="mx-auto max-w-4xl space-y-6">
      <div className="flex items-center justify-between">
        <Button variant="ghost" size="sm" onClick={() => navigate('/inventory/stock')}>
          <ArrowLeft className="me-1.5 size-4" />
          العودة لقائمة المخزون
        </Button>
      </div>

      <PageHeader
        title="التحويل بين المخازن"
        subtitle="نقل أرصدة الأدوية بين مواقع التخزين كعملية مزدوجة ذرية تحافظ على توازن كلا المخزنين."
      />

      {successResult && (
        <Card className="border-emerald-200 bg-emerald-50 p-4 text-emerald-900">
          <div className="flex items-center gap-2 font-semibold">
            <CheckCircle2 className="size-5 text-emerald-600" />
            تم التحويل المزدوج بنجاح وترحيل حركتي الصرف والإيداع.
          </div>
          <p className="mt-1 text-xs text-emerald-800">
            معرّف التحويل المزدوج: <BidiText className="font-mono">{successResult.transferId || successResult.id}</BidiText>
          </p>
          <div className="mt-3 flex gap-2">
            <Button size="sm" onClick={() => navigate('/inventory/movements')}>
              عرض الحركات في سجل المخزون
            </Button>
            <Button variant="outline" size="sm" onClick={() => setSuccessResult(null)}>
              تحويل آخر
            </Button>
          </div>
        </Card>
      )}

      {error && (
        <Card className="border-rose-200 bg-rose-50 p-4 text-rose-900">
          <p className="font-semibold">{error}</p>
        </Card>
      )}

      <form onSubmit={handleSubmit} className="space-y-6">
        <FormSection
          title="1. تحديد مخزن المصدر والوجهة"
          description="اختر موضع المخزون المصدر (الذي سيتم الخصم منه) وموضع الوجهة (الذي سيتم الإيداع فيه)."
        >
          <div className="grid gap-4 sm:grid-cols-2">
            <div>
              <FormField label="موضع المصدر (خصم)" required>
                <Combobox
                  options={sourceOptions}
                  value={sourceId}
                  onChange={(val) => {
                    setSourceId(val)
                    setDestinationId('')
                  }}
                  placeholder="اختر موضع المصدر..."
                />
              </FormField>

              {sourceIdentity && (
                <div className="mt-2 rounded-lg border border-slate-200 bg-slate-50 p-3 text-xs">
                  <p className="text-slate-500">رصيد المصدر المتاح:</p>
                  <div className="mt-1 font-bold text-slate-900">
                    <PackQuantityDisplay
                      display={sourceIdentity.quantityDisplay}
                      quantity={sourceIdentity.quantity}
                      exactNumerator={sourceIdentity.exactQuantityNumerator}
                      exactDenominator={sourceIdentity.exactQuantityDenominator}
                    />
                  </div>
                </div>
              )}
            </div>

            <div>
              <FormField label="موضع الوجهة (إيداع)" required hint="يجب أن يكون في مخزن مختلف">
                <Combobox
                  options={destinationOptions}
                  value={destinationId}
                  onChange={setDestinationId}
                  placeholder="اختر موضع الوجهة..."
                  disabled={!sourceId || compatibleDestinations.length === 0}
                />
              </FormField>

              {destinationIdentity && (
                <div className="mt-2 rounded-lg border border-slate-200 bg-slate-50 p-3 text-xs">
                  <p className="text-slate-500">رصيد الوجهة الحالي:</p>
                  <div className="mt-1 font-bold text-slate-900">
                    <PackQuantityDisplay
                      display={destinationIdentity.quantityDisplay}
                      quantity={destinationIdentity.quantity}
                      exactNumerator={destinationIdentity.exactQuantityNumerator}
                      exactDenominator={destinationIdentity.exactQuantityDenominator}
                    />
                  </div>
                </div>
              )}
            </div>
          </div>
        </FormSection>

        <FormSection
          title="2. كمية ووحدة التحويل"
          description="حدد الوحدة والكمية المنقولة بدقة، ورقم المستند المرجعي."
        >
          <FormField label="وحدة التحويل" required hint="اختر وحدة من دليل العبوة المعتمد">
            <Combobox
              options={unitOptions}
              value={selectedUnitId}
              onChange={setSelectedUnitId}
              placeholder="اختر وحدة التحويل..."
            />
          </FormField>

          <FormField label="كمية التحويل (كنص عشري موجب)" required hint="مثال: 5 أو 2.5 (الكمية موجبة)">
            <Input
              value={quantityText}
              onChange={(e) => setQuantityText(e.target.value)}
              placeholder="مثال: 2..."
              required
            />
          </FormField>

          <FormField label="رقم إذن التحويل" required>
            <Input
              value={sourceDocumentId}
              onChange={(e) => setSourceDocumentId(e.target.value)}
              placeholder="مثال: TR-20261123-01..."
              required
            />
          </FormField>

          <FormField label="السبب أو الملاحظات">
            <Input
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              placeholder="مثال: تغذية رف البيع السريع من المخزن الرئيسي..."
            />
          </FormField>
        </FormSection>

        <FormActions
          canSubmit={canTransfer}
          isSubmitting={transferMutation.isPending}
          submitLabel="تأكيد التحويل المزدوج"
          onCancel={() => navigate('/inventory/stock')}
        />
      </form>
    </div>
  )
}
