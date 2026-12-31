import { useMemo, useState } from 'react'
import { Activity, Boxes, ChartNoAxesCombined, Clock3, Heart, Search, Stethoscope, PackageX, Wallet, WalletCards } from 'lucide-react'
import { Link } from 'react-router-dom'
import { Button, Card, CardContent, ErrorState, PageHeader, SearchField } from '@/common/components'
import { useCurrentUser } from '@/modules/identity'
import { useReportCatalog, useReportPreferences, useUpdateReportPreferences } from '../hooks/use-reports'
import type { ReportDefinition, ReportPreferences } from '../types/reports.types'

const iconByKey = { chart: ChartNoAxesCombined, boxes: Boxes, history: Clock3, loss: PackageX, wallet: Wallet, 'wallet-cards': WalletCards } as const
const titleByGroup: Record<string, string> = { management: 'الصيدلية كلها النهارده؟', sales: 'بعتنا قد إيه وكسبنا؟', customers: 'مين عليه ومين له؟', suppliers: 'علينا لمين ولنا عند مين؟', purchases: 'اشترينا من مين وبكام؟', products: 'كل صنف عامل إيه؟', inventory: 'المخزون والنواقص والصلاحية؟', financial: 'الفلوس فين وراحت فين؟', history: 'بيانات النظام القديم؟' }
const groupOrder = ['management', 'sales', 'customers', 'suppliers', 'purchases', 'products', 'inventory', 'financial', 'history']
const iconFor = (key: string) => iconByKey[key as keyof typeof iconByKey] ?? Activity
export function ReportsCenterPage() {
  const user = useCurrentUser()
  const catalog = useReportCatalog()
  const preferences = useReportPreferences()
  const savePreferences = useUpdateReportPreferences()
  const favoriteIds = preferences.data?.favoriteReportIds ?? []
  const recentIds = preferences.data?.recentReportIds ?? []
  const [search, setSearch] = useState('')
  const reports = catalog.data ?? []
  const canViewDashboard = user.data?.permissions.includes('reports.operational.view') ?? false
  const canViewOwnerAlerts = user.data?.permissions.includes('reports.owner-alerts.view') ?? false
  const filtered = useMemo(() => reports.filter(report => `${report.titleAr} ${report.titleEn} ${report.purposeAr}`.toLocaleLowerCase('ar').includes(search.trim().toLocaleLowerCase('ar'))), [reports, search])
  const groups = useMemo(() => {
    const grouped = new Map<string, ReportDefinition[]>()
    for (const report of filtered) grouped.set(report.category, [...(grouped.get(report.category) ?? []), report])
    return [...grouped.entries()].sort((a, b) => (groupOrder.indexOf(a[0]) + 100) % 100 - ((groupOrder.indexOf(b[0]) + 100) % 100))
  }, [filtered])
  const update = (next: Pick<ReportPreferences, 'favoriteReportIds' | 'recentReportIds' | 'savedViews' | 'defaultColumnsByReport'>) => {
    if (!preferences.data || savePreferences.isPending) return
    savePreferences.mutate({ ...next, concurrencyToken: preferences.data.concurrencyToken })
  }
  const toggleFavorite = (id: string) => update({ favoriteReportIds: favoriteIds.includes(id) ? favoriteIds.filter(value => value !== id) : [...favoriteIds, id], recentReportIds: recentIds, savedViews: preferences.data?.savedViews ?? [], defaultColumnsByReport: preferences.data?.defaultColumnsByReport ?? {} })
  const visit = (id: string) => update({ favoriteReportIds: favoriteIds, recentReportIds: [id, ...recentIds.filter(value => value !== id)].slice(0, 8), savedViews: preferences.data?.savedViews ?? [], defaultColumnsByReport: preferences.data?.defaultColumnsByReport ?? {} })
  const reportLink = (report: ReportDefinition, compact = false) => {
    const Icon = iconFor(report.icon)
    return <div key={report.id} className="group flex items-start gap-3 border-b border-border/70 py-3 last:border-0">
      <Icon className="mt-0.5 size-4 shrink-0 text-primary" aria-hidden="true"/>
      <Link to={report.route} onClick={() => visit(report.id)} className="min-w-0 flex-1 rounded-sm focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring">
        <span className="block text-sm font-semibold text-foreground group-hover:text-primary">{report.titleAr}</span>
        {!compact && <span className="mt-1 block text-xs leading-5 text-muted-foreground">{report.purposeAr}</span>}
      </Link>
      <Button variant="ghost" size="sm" disabled={!preferences.data || savePreferences.isPending} aria-label={favoriteIds.includes(report.id) ? `إزالة ${report.titleAr} من المفضلة` : `إضافة ${report.titleAr} للمفضلة`} aria-pressed={favoriteIds.includes(report.id)} className="size-8 shrink-0 p-0 text-muted-foreground hover:text-primary" onClick={() => toggleFavorite(report.id)}><Heart className={`size-4 ${favoriteIds.includes(report.id) ? 'fill-primary text-primary' : ''}`}/></Button>
    </div>
  }
  const byId = new Map(reports.map(report => [report.id, report]))
  const favorites = favoriteIds.map(id => byId.get(id)).filter((item): item is ReportDefinition => Boolean(item))
  const recent = recentIds.map(id => byId.get(id)).filter((item): item is ReportDefinition => Boolean(item))

  return <main className="mx-auto w-full max-w-[1440px] space-y-5 p-4 md:p-6">
    <PageHeader title="مركز التقارير" subtitle="كل سؤال عن الصيدلية له تقريره: اختار السؤال، وكل رقم يفتح تفاصيله بنفس الفترة والفلاتر." secondaryActions={<span className="flex flex-wrap gap-2">{canViewOwnerAlerts && <Link to="/reports/alerts" className="inline-flex h-9 items-center rounded-md border border-input px-3 text-sm font-medium hover:bg-muted">تنبيهات المالك</Link>}{canViewDashboard && <Link to="/reports/dashboard" className="inline-flex h-9 items-center rounded-md border border-input px-3 text-sm font-medium hover:bg-muted"><ChartNoAxesCombined className="me-2 size-4"/>ملخص الصيدلية</Link>}</span>}/>
    <div className="flex flex-wrap items-center justify-between gap-3"><div><p className="text-sm font-semibold text-foreground">دور على تقرير</p><p className="mt-1 text-xs text-muted-foreground">التقارير الظاهرة متاحة حسب صلاحيات حسابك.</p></div><SearchField value={search} onChange={setSearch} placeholder="اسم التقرير أو المعلومة" shortcut="F2" className="max-w-md"/></div>
    {catalog.isError && <ErrorState title="تعذر تحميل التقارير" message={(catalog.error as Error).message} onRetry={() => void catalog.refetch()}/>}
    {!catalog.isError && catalog.isLoading && <Card><CardContent className="py-6 text-sm text-muted-foreground">جاري تحميل التقارير المتاحة…</CardContent></Card>}
    {(favorites.length > 0 || recent.length > 0) && <section aria-label="تقاريرك السريعة" className="flex flex-wrap items-center gap-x-5 gap-y-2 rounded-md border border-border bg-card px-3 py-2">
      {favorites.length > 0 && <div className="flex flex-wrap items-center gap-1.5"><h2 className="me-1 flex items-center gap-1.5 text-xs font-bold"><Heart className="size-3.5 text-primary"/>المفضلة</h2>{favorites.map(report => <div key={report.id} className="flex items-center rounded border border-border bg-background"><Link to={report.route} onClick={() => visit(report.id)} className="px-2.5 py-1.5 text-xs font-medium hover:text-primary">{report.titleAr}</Link><Button variant="ghost" size="sm" disabled={!preferences.data || savePreferences.isPending} aria-label={`إزالة ${report.titleAr} من المفضلة`} className="size-7 p-0 text-muted-foreground hover:text-primary" onClick={() => toggleFavorite(report.id)}><Heart className="size-3 fill-primary text-primary"/></Button></div>)}</div>}
      {recent.length > 0 && <div className="flex flex-wrap items-center gap-1.5"><h2 className="me-1 flex items-center gap-1.5 text-xs font-bold"><Clock3 className="size-3.5 text-muted-foreground"/>آخر ما فتحته</h2>{recent.map(report => <Link key={report.id} to={report.route} onClick={() => visit(report.id)} className="rounded border border-border bg-background px-2.5 py-1.5 text-xs hover:border-primary/50 hover:text-primary">{report.titleAr}</Link>)}</div>}
    </section>}
    {groups.length > 0 ? <div className="grid items-start gap-3 sm:grid-cols-2 xl:grid-cols-3">{groups.map(([category, groupReports]) => { const Icon = category === 'inventory' ? Boxes : category === 'history' ? Stethoscope : ChartNoAxesCombined; return <section key={category} className="rounded-lg border border-border bg-card px-4"><h2 className="flex items-center gap-2 border-b border-border py-3 text-sm font-bold text-foreground"><Icon className="size-4 text-primary"/>{titleByGroup[category] ?? category}</h2>{groupReports.map(report => reportLink(report))}</section> })}</div> : !catalog.isLoading && <Card><CardContent className="py-10 text-center"><Search className="mx-auto mb-3 size-5 text-muted-foreground"/><p className="text-sm font-semibold">{reports.length === 0 ? 'مفيش تقارير متاحة للصلاحيات الحالية' : 'مفيش تقارير مطابقة'}</p>{reports.length > 0 && <Button variant="ghost" size="sm" className="mt-2" onClick={() => setSearch('')}>مسح البحث</Button>}</CardContent></Card>}
    <p className="flex items-center gap-2 text-xs text-muted-foreground"><Stethoscope className="size-4"/>السجلات القديمة معروضة كدليل مصدر منفصل؛ الأرقام غير المصنفة لا تظهر كرصيد أو إيراد.</p>
  </main>
}
