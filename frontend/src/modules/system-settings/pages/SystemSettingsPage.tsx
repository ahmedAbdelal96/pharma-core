import { useEffect, useMemo, useState, type MouseEvent } from 'react'
import { Link, useLocation, useNavigate } from 'react-router-dom'
import { ApiError } from '@/common/api/api-error'
import { Alert, AlertDescription, AlertTitle, Card, CardContent, CardHeader, CardTitle, ErrorState, PageHeader, Skeleton } from '@/common/components'
import { useCurrentUser } from '@/modules/identity'
import { useBarcodeLabelConfig, usePharmacyProfile, useReceiptPrintConfig } from '../hooks/use-system-settings'
import { BarcodeLabelForm, PharmacyProfileForm, ReceiptPrintForm } from '../components/SettingsForms'
import { ScannerTestPanel } from '../components/ScannerTestPanel'
import { Settings, MonitorCog, Printer, ScanBarcode, Building2, Info } from 'lucide-react'

const tabs = [
  { id: 'profile', label: 'بيانات الصيدلية', icon: Building2 },
  { id: 'printing', label: 'إعدادات الطباعة', icon: Printer },
  { id: 'barcode', label: 'طباعة الباركود', icon: ScanBarcode },
  { id: 'devices', label: 'الأجهزة والطباعة', icon: MonitorCog },
  { id: 'scanner', label: 'اختبار قارئ الباركود', icon: Settings },
] as const

export function SystemSettingsPage() {
  const location = useLocation()
  const section = location.pathname.split('/').pop() ?? 'profile'
  const current = tabs.some((tab) => tab.id === section) ? section : 'profile'
  const user = useCurrentUser()
  const profile = usePharmacyProfile()
  const receipt = useReceiptPrintConfig()
  const barcode = useBarcodeLabelConfig()
  const isInitialLoading = profile.isLoading || receipt.isLoading || barcode.isLoading
  const fatalQuery = [profile, receipt, barcode].find((query) => query.isError && !(query.error instanceof ApiError && query.error.status === 404))
  const permissions = useMemo(() => new Set(user.data?.permissions ?? []), [user.data?.permissions])
  const canEditProfile = permissions.has('settings.profile.edit')
  const canEditPrinting = permissions.has('settings.printing.edit')
  const canEditBarcode = permissions.has('settings.barcode.edit')
  const [dirtySection, setDirtySection] = useState<string>()

  useEffect(() => {
    if (!dirtySection) return undefined
    const beforeUnload = (event: BeforeUnloadEvent) => { event.preventDefault(); event.returnValue = '' }
    window.addEventListener('beforeunload', beforeUnload)
    return () => window.removeEventListener('beforeunload', beforeUnload)
  }, [dirtySection])

  const navigateToSection = (event: MouseEvent<HTMLAnchorElement>, nextSection: string) => {
    if (dirtySection && dirtySection !== nextSection) {
      if (!window.confirm('عندك تعديلات لسه متحفظتش. هل تريد الانتقال بدون حفظ؟')) event.preventDefault()
      else setDirtySection(undefined)
    }
  }

  if (isInitialLoading) return <div className="space-y-4"><Skeleton className="h-28 w-full" /><Skeleton className="h-96 w-full" /></div>
  if (fatalQuery) return <ErrorState title="تعذر تحميل إعدادات النظام" message="حصلت مشكلة في قراءة الإعدادات. جرّب التحميل مرة تانية." onRetry={() => void fatalQuery.refetch()} />

  return <div className="space-y-5"><PageHeader title="إعدادات النظام" subtitle="اضبط بيانات الصيدلية والطباعة والباركود من مكان واحد، مع توضيح حدود المتصفح والأجهزة." status={<span className="rounded-full border border-emerald-200 bg-emerald-50 px-2.5 py-1 text-xs font-semibold text-emerald-700">إعدادات آمنة للمتصفح</span>} /><div className="grid gap-5 lg:grid-cols-[240px_minmax(0,1fr)]"><aside className="h-fit rounded-xl border border-slate-200 bg-white p-2 shadow-xs" aria-label="أقسام إعدادات النظام"><p className="px-3 py-2 text-xs font-bold text-slate-500">أقسام الإعدادات</p>{tabs.map((tab) => { const Icon = tab.icon; return <Link key={tab.id} to={`/settings/${tab.id}`} onClick={(event) => navigateToSection(event, tab.id)} className={`flex items-center gap-2 rounded-lg px-3 py-2.5 text-sm font-semibold transition-colors ${current === tab.id ? 'bg-emerald-50 text-emerald-800 ring-1 ring-emerald-200' : 'text-slate-600 hover:bg-slate-50 hover:text-slate-900'}`}><Icon className="size-4" />{tab.label}</Link> })}</aside><section className="min-w-0">{current === 'profile' && <PharmacyProfileForm data={profile.data} canEdit={canEditProfile} onDirtyChange={(dirty) => setDirtySection(dirty ? 'profile' : undefined)} />}{current === 'printing' && <ReceiptPrintForm data={receipt.data} canEdit={canEditPrinting} onDirtyChange={(dirty) => setDirtySection(dirty ? 'printing' : undefined)} />}{current === 'barcode' && <BarcodeLabelForm data={barcode.data} canEdit={canEditBarcode} onDirtyChange={(dirty) => setDirtySection(dirty ? 'barcode' : undefined)} />}{current === 'devices' && <DevicesPanel />}{current === 'scanner' && <ScannerTestPanel />}</section></div></div>
}

function DevicesPanel() {
  const navigate = useNavigate()
  return <div className="space-y-4"><Card className="border-slate-200 bg-white shadow-xs"><CardHeader><CardTitle className="flex items-center gap-2"><MonitorCog className="size-5 text-emerald-600" /> الطابعات والأجهزة</CardTitle><p className="text-xs text-slate-500">إرشادات تشغيل حقيقية من غير وعود بإمكانيات المتصفح.</p></CardHeader><CardContent className="grid gap-4 md:grid-cols-2"><DeviceCard title="طابعة الفواتير" description="اختار الطابعة من مربع الطباعة اللي بيفتحه المتصفح." onTest={() => navigate('/settings/printing')} /><DeviceCard title="طابعة الليبلات" description="المعاينة متاحة من داخل إعدادات الليبل؛ الطباعة الفعلية تحتاج اختبار الجهاز والورق." onTest={() => navigate('/settings/barcode')} /></CardContent></Card><Alert variant="info"><Info className="me-2 inline size-4" /><AlertTitle className="inline">حدود التشغيل في المتصفح</AlertTitle><AlertDescription className="mt-1">مش بنعرض قائمة طابعات ويندوز، ومش بنخزن اسم طابعة وهمي، ومش بنقول إن الطابعة جاهزة أو طبعت فعليًا. المتاح هنا هو المعاينة وطلب مربع الطباعة فقط.</AlertDescription></Alert></div>
}

function DeviceCard({ title, description, onTest }: { readonly title: string; readonly description: string; readonly onTest: () => void }) {
  return <div className="rounded-xl border border-slate-200 bg-slate-50/80 p-4"><div className="flex items-center gap-2"><span className="size-2 rounded-full bg-blue-500" /><h3 className="font-bold text-slate-900">{title}</h3></div><p className="mt-2 text-xs leading-6 text-slate-600">{description}</p><button type="button" onClick={onTest} className="mt-3 text-xs font-bold text-emerald-700 underline underline-offset-4">فتح إعدادات الاختبار</button></div>
}
