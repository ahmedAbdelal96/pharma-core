import {
  AlertCircle,
  ArrowLeftRight,
  Boxes,
  CheckCircle2,
  ClipboardCheck,
  FileSpreadsheet,
  Info,
  Scale,
  ShieldAlert,
} from 'lucide-react'
import { Badge, BidiText, Card, CardContent, CardHeader, CardTitle, KpiCard, PageHeader } from '@/common/components'
import { useInventoryReconciliation } from '../hooks/use-inventory'
import { parseInventoryError } from '../utils/inventory-error'

const DECISION_GATES_INFO: Record<string, { title: string; desc: string }> = {
  'INV-D03': {
    title: 'اعتماد مصدر رصيد البداية ومطابقة الـ Cutover',
    desc: 'يمنع تفعيل أو نقل أرصدة البداية القديمة كأرصدة تشغيلية تلقائية دون محضر جرد معتمد وفحص تطابق الهويات.',
  },
  'INV-D04': {
    title: 'سياسة الدقة والتحويل التشغيلي',
    desc: 'ضمان الحفاظ على الكسور الدقيقة والوحدات المرجعية (علبة/شريط/قرص) دون تقريب عشري أو فقد بيانات.',
  },
  'INV-D06': {
    title: 'سياسة إثبات الوحدة والتشغيلة والصلاحية',
    desc: 'يجب أن تنتمي وحدة كل حركة إلى تعريف العبوة المعتمد، وتوثيق أرقام التشغيلات وتواريخ الصلاحية الحقيقية.',
  },
  'INV-D09': {
    title: 'نطاق الفروع والمخازن التشغيلية',
    desc: 'المخازن المستوردة من النظام القديم تظل محجوبة كأدلة حتى يتم تعيينها واعتماد فروعها التشغيلية.',
  },
  'INV-D12': {
    title: 'حماية وتكامل حركات التحويل المزدوج',
    desc: 'حركات التحويل المزدوج بين المخازن تعامل كوحدة ذرية واحدة، وتمنع عكس أو تشغيل ساق واحدة بشكل منفصل.',
  },
}

export function InventoryReconciliationPage() {
  const reconQuery = useInventoryReconciliation()
  const data = reconQuery.data

  if (reconQuery.isLoading) {
    return (
      <div className="flex min-h-[350px] items-center justify-center text-sm text-slate-500">
        <Scale className="me-2 size-5 animate-pulse text-emerald-600" />
        جاري تحميل تقرير مطابقة المخزون...
      </div>
    )
  }

  if (reconQuery.isError || !data) {
    const error = parseInventoryError(reconQuery.error, 'تعذر تحميل بيانات مطابقة المخزون.')
    return (
      <Card className="border-rose-200 bg-rose-50 p-6 text-rose-900">
        <h3 className="font-bold">{error.title}</h3>
        <p className="mt-1 text-sm">{error.message}</p>
      </Card>
    )
  }

  const isFullyModern = data.status === 'MODERN_OPERATIONAL'
  const isBlockedCutover = data.status.includes('LEGACY_CUTOVER_BLOCKED')

  return (
    <div className="space-y-6">
      <PageHeader
        title="مطابقة المخزون والترحيل"
        subtitle="تقرير تدقيق تنفيذي يوضح الأرصدة الحديثة المعتمدة ويفصلها بدقة عن أدلة ولقطات النظام السابق (Legacy)."
      />

      {/* KPI Cards Grid */}
      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        <KpiCard
          title="مواضع مخزون حديثة نشطة"
          value={<BidiText>{data.activeModernStockPositions}</BidiText>}
          icon={<Boxes className="size-5" />}
          subtitle="أرصدة معتمدة تشغيلياً تعمل بالحساب الدقيق"
          accent="green"
        />
        <KpiCard
          title="أرصدة بداية معلقة"
          value={<BidiText>{data.pendingOpeningEvidence}</BidiText>}
          icon={<FileSpreadsheet className="size-5" />}
          subtitle="مسودات أرصدة بداية تنتظر المراجعة والاعتماد"
          accent={data.pendingOpeningEvidence > 0 ? 'amber' : 'teal'}
        />
        <KpiCard
          title="حركات مخزون مرحلة"
          value={<BidiText>{data.postedMovements}</BidiText>}
          icon={<ArrowLeftRight className="size-5" />}
          subtitle="حركات بيع وشراء وتسوية وتحويل مؤكدة"
          accent="blue"
        />
        <KpiCard
          title="جلسات جرد جارية"
          value={<BidiText>{data.pendingCountSessions}</BidiText>}
          icon={<ClipboardCheck className="size-5" />}
          subtitle="جلسات جرد مفتوحة قيد المراجعة أو الإدخال"
          accent={data.pendingCountSessions > 0 ? 'amber' : 'teal'}
        />
        <KpiCard
          title="فروق جرد مسجلة"
          value={<BidiText>{data.countDiscrepancies}</BidiText>}
          icon={<AlertCircle className="size-5" />}
          subtitle="أصناف بها اختلاف بين المتوقع والفعلي"
          accent={data.countDiscrepancies > 0 ? 'destructive' : 'teal'}
        />
        <KpiCard
          title="أدلة سابقة غير محسومة (Legacy)"
          value={<BidiText>{data.unresolvedLegacyEvidence}</BidiText>}
          icon={<ShieldAlert className="size-5" />}
          subtitle="سجلات محفوظة كدليل ومحجوبة عن التشغيل"
          accent={data.unresolvedLegacyEvidence > 0 ? 'amber' : 'teal'}
        />
      </div>

      {/* Executive Status Card */}
      <Card
        className={`border p-5 shadow-xs ${
          isFullyModern
            ? 'border-emerald-200 bg-emerald-50/60'
            : isBlockedCutover
            ? 'border-amber-200 bg-amber-50/60'
            : 'border-slate-200 bg-white'
        }`}
      >
        <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
          <div className="flex items-center gap-3">
            {isFullyModern ? (
              <CheckCircle2 className="size-6 text-emerald-600" />
            ) : (
              <ShieldAlert className="size-6 text-amber-600" />
            )}
            <div>
              <span className="text-xs font-semibold text-slate-500">حالة المطابقة التشغيلية:</span>
              <div className="mt-0.5 flex items-center gap-2">
                <Badge
                  variant={isFullyModern ? 'success' : 'warning'}
                  dot
                  size="lg"
                  className="font-bold"
                >
                  {isFullyModern
                    ? 'نظام حديث تشغيلي متكامل'
                    : isBlockedCutover
                    ? 'نظام حديث تشغيلي + حجب الـ Legacy'
                    : data.status}
                </Badge>
              </div>
            </div>
          </div>
        </div>

        <p className="mt-4 text-sm leading-relaxed text-slate-800">
          <Info className="me-1.5 inline size-4 text-slate-500" />
          {data.message}
        </p>
      </Card>

      {/* Decision Gates & Policy Blockers Breakdown */}
      <Card className="border-slate-200 bg-white shadow-xs">
        <CardHeader>
          <CardTitle className="flex items-center gap-2 text-base">
            <Scale className="size-5 text-emerald-600" />
            بوابات القرار وحوكمة الترحيل (Decision Gates)
          </CardTitle>
        </CardHeader>
        <CardContent className="space-y-4">
          <p className="text-xs leading-relaxed text-slate-600">
            وفقاً لسياسة حماية بيانات الصيدلية، لا يتم نقل أي بيانات من النظام القديم كأرصدة بيع أو صرف مباشرة دون استيفاء الشروط التالية:
          </p>

          <div className="grid gap-3 sm:grid-cols-2">
            {Object.entries(DECISION_GATES_INFO).map(([code, info]) => {
              const isBlocking = data.decisionCodes.includes(code)
              return (
                <div
                  key={code}
                  className={`rounded-xl border p-4 transition-all ${
                    isBlocking
                      ? 'border-amber-200 bg-amber-50/40'
                      : 'border-slate-200 bg-slate-50/40'
                  }`}
                >
                  <div className="flex items-center justify-between">
                    <span className="font-mono font-bold text-slate-900 text-sm">{code}</span>
                    <Badge variant={isBlocking ? 'warning' : 'outline'} size="sm">
                      {isBlocking ? 'بوابة قائمة' : 'مستوفى'}
                    </Badge>
                  </div>
                  <h4 className="mt-2 text-sm font-semibold text-slate-800">{info.title}</h4>
                  <p className="mt-1 text-xs text-slate-600 leading-normal">{info.desc}</p>
                </div>
              )
            })}
          </div>
        </CardContent>
      </Card>
    </div>
  )
}
