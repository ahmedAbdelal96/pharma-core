import { useEffect, useMemo, useState } from 'react'
import { Activity, Boxes, ChartNoAxesCombined, Clock3, Heart, Search, Stethoscope } from 'lucide-react'
import { Link } from 'react-router-dom'
import { Button, Card, CardContent, ErrorState, PageHeader, SearchField } from '@/common/components'
import { useCurrentUser } from '@/modules/identity'
import { useReportCatalog } from '../hooks/use-reports'
import type { ReportDefinition } from '../types/reports.types'

const iconByKey = { chart: ChartNoAxesCombined, boxes: Boxes, history: Clock3 } as const
const titleByGroup: Record<string, string> = { sales: 'البيع والعملاء', inventory: 'الأصناف والمخزون', history: 'بيانات النظام القديم' }
const iconFor = (key: string) => iconByKey[key as keyof typeof iconByKey] ?? Activity
function readIds(key: string) { try { const parsed: unknown = JSON.parse(localStorage.getItem(key) ?? '[]'); return Array.isArray(parsed) ? parsed.filter((item): item is string => typeof item === 'string') : [] } catch { return [] } }

export function ReportsCenterPage() {
  const user = useCurrentUser()
  const catalog = useReportCatalog()
  const preferenceKey = `pharmacore:reports:${user.data?.userId ?? 'current'}`
  const [favoriteIds, setFavoriteIds] = useState<string[]>(() => readIds(`${preferenceKey}:favorites`))
  const [recentIds, setRecentIds] = useState<string[]>(() => readIds(`${preferenceKey}:recent`))
  const [search, setSearch] = useState('')
  useEffect(() => { setFavoriteIds(readIds(`${preferenceKey}:favorites`)); setRecentIds(readIds(`${preferenceKey}:recent`)) }, [preferenceKey])
  useEffect(() => { localStorage.setItem(`${preferenceKey}:favorites`, JSON.stringify(favoriteIds)) }, [favoriteIds, preferenceKey])
  useEffect(() => { localStorage.setItem(`${preferenceKey}:recent`, JSON.stringify(recentIds.slice(0, 8))) }, [recentIds, preferenceKey])
  const reports = catalog.data ?? []
  const canViewDashboard = user.data?.permissions.includes('reports.operational.view') ?? false
  const filtered = useMemo(() => reports.filter(report => `${report.titleAr} ${report.titleEn} ${report.purposeAr}`.toLocaleLowerCase('ar').includes(search.trim().toLocaleLowerCase('ar'))), [reports, search])
  const groups = useMemo(() => {
    const grouped = new Map<string, ReportDefinition[]>()
    for (const report of filtered) grouped.set(report.category, [...(grouped.get(report.category) ?? []), report])
    return [...grouped.entries()]
  }, [filtered])
  const toggleFavorite = (id: string) => setFavoriteIds(current => current.includes(id) ? current.filter(value => value !== id) : [...current, id])
  const visit = (id: string) => setRecentIds(current => [id, ...current.filter(value => value !== id)].slice(0, 8))
  const reportLink = (report: ReportDefinition, compact = false) => {
    const Icon = iconFor(report.icon)
    return <div key={report.id} className="group flex items-start gap-3 border-b border-border/70 py-3 last:border-0">
      <Icon className="mt-0.5 size-4 shrink-0 text-primary" aria-hidden="true"/>
      <Link to={report.route} onClick={() => visit(report.id)} className="min-w-0 flex-1 rounded-sm focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring">
        <span className="block text-sm font-semibold text-foreground group-hover:text-primary">{report.titleAr}</span>
        {!compact && <span className="mt-1 block text-xs leading-5 text-muted-foreground">{report.purposeAr}</span>}
      </Link>
      <Button variant="ghost" size="sm" aria-label={favoriteIds.includes(report.id) ? `إزالة ${report.titleAr} من المفضلة` : `إضافة ${report.titleAr} للمفضلة`} aria-pressed={favoriteIds.includes(report.id)} className="size-8 shrink-0 p-0 text-muted-foreground hover:text-primary" onClick={() => toggleFavorite(report.id)}><Heart className={`size-4 ${favoriteIds.includes(report.id) ? 'fill-primary text-primary' : ''}`}/></Button>
    </div>
  }
  const byId = new Map(reports.map(report => [report.id, report]))
  const favorites = favoriteIds.map(id => byId.get(id)).filter((item): item is ReportDefinition => Boolean(item))
  const recent = recentIds.map(id => byId.get(id)).filter((item): item is ReportDefinition => Boolean(item))

  return <main className="mx-auto w-full max-w-[1440px] space-y-5 p-4 md:p-6">
    <PageHeader title="مركز التقارير" subtitle="اختار المعلومة اللي محتاجها، وراجع النتائج بنفس فلاتر كل تقرير." secondaryActions={canViewDashboard ? <Link to="/reports/dashboard" className="inline-flex h-9 items-center rounded-md border border-input px-3 text-sm font-medium hover:bg-muted"><ChartNoAxesCombined className="me-2 size-4"/>ملخص الصيدلية</Link> : undefined}/>
    <div className="flex flex-wrap items-center justify-between gap-3"><div><p className="text-sm font-semibold text-foreground">دور على تقرير</p><p className="mt-1 text-xs text-muted-foreground">التقارير الظاهرة متاحة حسب صلاحيات حسابك.</p></div><SearchField value={search} onChange={setSearch} placeholder="اسم التقرير أو المعلومة" shortcut="F2" className="max-w-md"/></div>
    {catalog.isError && <ErrorState title="تعذر تحميل التقارير" message={(catalog.error as Error).message} onRetry={() => void catalog.refetch()}/>}
    {!catalog.isError && catalog.isLoading && <Card><CardContent className="py-6 text-sm text-muted-foreground">جاري تحميل التقارير المتاحة…</CardContent></Card>}
    {favorites.length > 0 && <section aria-labelledby="report-favorites"><h2 id="report-favorites" className="mb-2 flex items-center gap-2 text-sm font-bold"><Heart className="size-4 text-primary"/>تقاريرك المفضلة</h2><Card><CardContent className="py-1">{favorites.map(report => reportLink(report, true))}</CardContent></Card></section>}
    {recent.length > 0 && <section aria-labelledby="report-recent"><h2 id="report-recent" className="mb-2 flex items-center gap-2 text-sm font-bold"><Clock3 className="size-4 text-muted-foreground"/>آخر تقارير فتحتها</h2><div className="flex flex-wrap gap-2">{recent.map(report => <Link key={report.id} to={report.route} onClick={() => visit(report.id)} className="rounded-full border border-border bg-card px-3 py-1.5 text-xs font-medium text-foreground hover:border-primary/50 hover:text-primary">{report.titleAr}</Link>)}</div></section>}
    {groups.length > 0 ? <div className="grid gap-4 lg:grid-cols-2">{groups.map(([category, groupReports]) => { const Icon = category === 'inventory' ? Boxes : category === 'history' ? Stethoscope : ChartNoAxesCombined; return <section key={category} className="rounded-lg border border-border bg-card px-4"><h2 className="flex items-center gap-2 border-b border-border py-3 text-sm font-bold text-foreground"><Icon className="size-4 text-primary"/>{titleByGroup[category] ?? category}</h2>{groupReports.map(report => reportLink(report))}</section> })}</div> : !catalog.isLoading && <Card><CardContent className="py-10 text-center"><Search className="mx-auto mb-3 size-5 text-muted-foreground"/><p className="text-sm font-semibold">{reports.length === 0 ? 'مفيش تقارير متاحة للصلاحيات الحالية' : 'مفيش تقارير مطابقة'}</p>{reports.length > 0 && <Button variant="ghost" size="sm" className="mt-2" onClick={() => setSearch('')}>مسح البحث</Button>}</CardContent></Card>}
    <p className="flex items-center gap-2 text-xs text-muted-foreground"><Stethoscope className="size-4"/>السجلات القديمة معروضة كدليل مصدر منفصل؛ الأرقام غير المصنفة لا تظهر كرصيد أو إيراد.</p>
  </main>
}
