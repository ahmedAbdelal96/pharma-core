import { useEffect, useMemo, useState } from 'react'
import { ArrowLeft, CheckCircle2 } from 'lucide-react'
import { useNavigate, useSearchParams } from 'react-router-dom'
import {
  Badge,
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
import { useInventoryStockDetail, usePostMovement, useStockIdentities } from '../hooks/use-inventory'
import { parseInventoryError } from '../utils/inventory-error'

export function InventoryAdjustmentsPage() {
  const navigate = useNavigate()
  const [searchParams] = useSearchParams()
  const preselectedProductId = searchParams.get('productId')
  const preselectedIdentityId = searchParams.get('stockIdentityId')

  const { data: currentUser } = useCurrentUser()
  const permissions = useMemo(() => new Set(currentUser?.permissions ?? []), [currentUser?.permissions])
  const canAdjust = permissions.has('inventory.stock.adjust')

  const identitiesQuery = useStockIdentities({ page: 1, pageSize: 100 })
  const identities = identitiesQuery.data?.items ?? []

  const [selectedIdentityId, setSelectedIdentityId] = useState(preselectedIdentityId || '')
  const [quantityText, setQuantityText] = useState('')
  const [reason, setReason] = useState('')
  const [sourceDocumentId, setSourceDocumentId] = useState(`ADJ-${new Date().toISOString().slice(0, 10).replace(/-/g, '')}`)
  const [error, setError] = useState<string | null>(null)
  const [successMessage, setSuccessMessage] = useState<string | null>(null)

  // Auto-select identity if preselected or preselected productId
  useEffect(() => {
    if (preselectedIdentityId && identities.some((i) => i.id === preselectedIdentityId)) {
      setSelectedIdentityId(preselectedIdentityId)
    } else if (preselectedProductId && !selectedIdentityId) {
      const match = identities.find((i) => i.catalogProductId === preselectedProductId)
      if (match) setSelectedIdentityId(match.id)
    }
  }, [preselectedIdentityId, preselectedProductId, identities, selectedIdentityId])

  const selectedIdentity = useMemo(() => {
    return identities.find((i) => i.id === selectedIdentityId)
  }, [identities, selectedIdentityId])

  const productDetailQuery = useInventoryStockDetail(selectedIdentity?.catalogProductId)
  const packaging = productDetailQuery.data?.approvedPackaging

  const postMutation = usePostMovement()

  const identityOptions = useMemo(() => {
    return identities.map((item) => ({
      value: item.id,
      label: `موضع: ${item.id.slice(0, 8)}... (${item.stockStatus}) - رصيد: ${item.quantityDisplay || item.quantity || '0'}`,
    }))
  }, [identities])

  const unitOptions = useMemo(() => {
    if (!packaging?.levels) {
      if (selectedIdentity) {
        return [{ value: selectedIdentity.unitDefinitionId, label: 'الوحدة المعتمدة للهوية' }]
      }
      return []
    }
    return packaging.levels.map((level) => ({
      value: level.unit.id,
      label: `${level.unit.nameAr} (معامل: ${level.unitsPerReferenceUnit})`,
    }))
  }, [packaging, selectedIdentity])

  const [selectedUnitId, setSelectedUnitId] = useState(selectedIdentity?.unitDefinitionId || '')

  useEffect(() => {
    if (selectedIdentity && !selectedUnitId) {
      setSelectedUnitId(selectedIdentity.unitDefinitionId)
    }
  }, [selectedIdentity, selectedUnitId])

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault()
    setError(null)
    setSuccessMessage(null)

    if (!selectedIdentityId || !selectedIdentity) {
      setError('يرجى اختيار موضع المخزون المراد تعديله.')
      return
    }

    if (!quantityText.trim()) {
      setError('كمية التعديل مطلوبة (استخدم قيمة موجبة للزيادة أو سالبة للعجز).')
      return
    }

    if (!reason.trim()) {
      setError('سبب تعديل الرصيد مطلوب في سجل التدقيق.')
      return
    }

    const idempotencyKey = `adj-${selectedIdentityId}-${Date.now()}`

    try {
      await postMutation.mutateAsync({
        stockIdentityId: selectedIdentityId,
        unitDefinitionId: selectedUnitId || selectedIdentity.unitDefinitionId,
        movementType: 'Adjustment',
        quantityText: quantityText.trim(),
        sourceModule: 'inventory',
        sourceDocumentId: sourceDocumentId.trim(),
        idempotencyKey,
        reason: reason.trim(),
        postingVersion: 1,
      })

      setSuccessMessage('تم ترحيل تسوية الرصيد بنجاح وتحديث أرصدة المخزن.')
      setQuantityText('')
      setReason('')
    } catch (err) {
      const parsed = parseInventoryError(err, 'تعذر ترحيل تعديل الرصيد.')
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
        title="تعديل الرصيد (تسوية مخزنية)"
        subtitle="تسجيل تسوية جردية أو عجز أو تلف برصيد الصنف المعتمد مع حفظ الأثر الدقيق في الحسابات والمخزن."
      />

      {successMessage && (
        <Card className="border-emerald-200 bg-emerald-50 p-4 text-emerald-900">
          <div className="flex items-center gap-2 font-semibold">
            <CheckCircle2 className="size-5 text-emerald-600" />
            {successMessage}
          </div>
          <div className="mt-3 flex gap-2">
            <Button size="sm" onClick={() => navigate(`/inventory/stock/${selectedIdentity?.catalogProductId}`)}>
              عرض تفاصيل الصنف المحدثة
            </Button>
            <Button variant="outline" size="sm" onClick={() => setSuccessMessage(null)}>
              تسوية أخرى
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
          title="1. اختيار موضع وهوية المخزون"
          description="حدد الصنف والمخزن والتشغيلة التي تريد إجراء التسوية عليها."
        >
          <FormField label="موضع المخزون" required hint="اختر الصنف والموقع">
            <Combobox
              options={identityOptions}
              value={selectedIdentityId}
              onChange={setSelectedIdentityId}
              placeholder="اختر موضع المخزون..."
            />
          </FormField>

          {selectedIdentity && (
            <div className="rounded-xl border border-slate-200 bg-slate-50 p-4">
              <p className="text-xs font-semibold text-slate-500">الرصيد الفعلي الحالي:</p>
              <div className="mt-1 text-base font-bold text-slate-900">
                <PackQuantityDisplay
                  display={selectedIdentity.quantityDisplay}
                  quantity={selectedIdentity.quantity}
                  exactNumerator={selectedIdentity.exactQuantityNumerator}
                  exactDenominator={selectedIdentity.exactQuantityDenominator}
                  isUnestablished={selectedIdentity.stockStatus === 'NotEstablished' || selectedIdentity.quantity === null}
                  unestablishedMessage="الرصيد غير مُثبت"
                />
              </div>
              <div className="mt-2 flex gap-4 text-xs text-slate-600">
                <span>المصدر: <Badge variant="outline">{selectedIdentity.provenance}</Badge></span>
                <span>الحالة: <Badge variant="secondary">{selectedIdentity.stockStatus}</Badge></span>
              </div>
            </div>
          )}
        </FormSection>

        <FormSection
          title="2. تفاصيل كمية ووحدة التسوية"
          description="أدخل مقدار التعديل (قيمة موجبة للتسوية بالزيادة، أو سالبة للعجز والتلف)."
        >
          <FormField label="وحدة القياس" required hint="اختر وحدة من دليل العبوة المعتمد">
            <Combobox
              options={unitOptions}
              value={selectedUnitId}
              onChange={setSelectedUnitId}
              placeholder="اختر وحدة التسوية..."
            />
          </FormField>

          <FormField
            label="كمية التعديل (كنص عشري)"
            required
            hint="مثال: +1 أو -2 أو 0.5 (استخدم - للعجز والتلف)"
          >
            <Input
              value={quantityText}
              onChange={(e) => setQuantityText(e.target.value)}
              placeholder="مثال: +1 أو -1..."
              required
            />
          </FormField>

          <FormField label="رقم المستند المرجعي" required>
            <Input
              value={sourceDocumentId}
              onChange={(e) => setSourceDocumentId(e.target.value)}
              placeholder="مثال: ADJ-20261123..."
              required
            />
          </FormField>

          <FormField label="سبب التعديل" required hint="سجل سبب التسوية بالتفصيل للمطابقة والتدقيق">
            <Input
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              placeholder="مثال: تسوية عجز جردي / كسر في العبوة أثناء الرص..."
              required
            />
          </FormField>
        </FormSection>

        <FormActions
          canSubmit={canAdjust}
          isSubmitting={postMutation.isPending}
          submitLabel="تأكيد وترحيل التسوية"
          onCancel={() => navigate('/inventory/stock')}
        />
      </form>
    </div>
  )
}
