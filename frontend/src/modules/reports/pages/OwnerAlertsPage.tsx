import { Link } from 'react-router-dom'
import { AlertTriangle, BellRing, CheckCircle2, ExternalLink } from 'lucide-react'
import { ApiError } from '@/common/api/api-error'
import { Badge, Button, Card, CardContent, CardHeader, CardTitle, EmptyState, ErrorState, KpiCard, PageHeader } from '@/common/components'
import { useOwnerAlerts } from '../hooks/use-owner-alerts'

const severity = (value:string) => value.toLowerCase().includes('critical') ? {label:'عاجل',variant:'destructive' as const} : value.toLowerCase().includes('warn') ? {label:'محتاج متابعة',variant:'warning' as const} : {label:'للعلم',variant:'info' as const}
export function OwnerAlertsPage(){
 const query=useOwnerAlerts()
 if(query.isLoading) return <div className="p-8 text-sm text-muted-foreground" dir="rtl">جاري تجميع تنبيهات المالك…</div>
 if(query.isError||!query.data){const forbidden=query.error instanceof ApiError&&query.error.status===403;return <div dir="rtl"><PageHeader title="تنبيهات المالك" subtitle="الحاجات اللي محتاجة قرار أو متابعة."/><ErrorState title={forbidden?'مش متاح لحسابك':'تعذر تحميل التنبيهات'} message={forbidden?'التنبيهات دي للمالك فقط.':query.error instanceof Error?query.error.message:'حاول تاني.'} onRetry={()=>void query.refetch()}/></div>}
 const data=query.data
 return <div className="space-y-5" dir="rtl">
  <PageHeader title="تنبيهات المالك" subtitle={`لحد تاريخ الشغل ${data.businessDate} (${data.timeZoneId}). التنبيه بيختفي لوحده لما المشكلة تتحل، ومفيش تكلفة أو ربح بيظهر هنا.`} secondaryActions={<Button type="button" variant="outline" onClick={()=>void query.refetch()}>تحديث</Button>}/>
  <div className="grid gap-3 sm:grid-cols-3"><KpiCard title="كل التنبيهات" value={data.totalCount} icon={<BellRing className="size-5"/>}/><KpiCard title="عاجل" value={data.criticalCount} accent="destructive" icon={<AlertTriangle className="size-5"/>}/><KpiCard title="محتاج متابعة" value={data.warningCount} accent="amber"/></div>
  {data.sections.length===0?<EmptyState icon={<CheckCircle2 className="size-7"/>} title="مفيش تنبيهات دلوقتي" description="مفيش صلاحية منتهية أو نواقص أو فواتير معلقة قديمة أو فروق ورديات محتاجة متابعة حسب صلاحياتك."/>:<div className="grid gap-4 xl:grid-cols-2">{data.sections.map(section=>{const meta=severity(section.severity);return <Card key={section.code}><CardHeader className="space-y-2"><div className="flex flex-wrap items-center justify-between gap-2"><CardTitle className="flex items-center gap-2"><BellRing className="size-5 text-primary"/>{section.titleAr}</CardTitle><span className="flex gap-2"><Badge variant={meta.variant}>{meta.label}</Badge><Badge variant="secondary">{section.count}</Badge></span></div><p className="text-sm text-muted-foreground">{section.summaryAr}</p></CardHeader><CardContent className="space-y-3">
   {section.items.length===0?<p className="text-sm text-muted-foreground">افتح الشاشة عشان تشوف التفاصيل.</p>:<ul className="divide-y divide-border">{section.items.map(item=>{const itemMeta=severity(item.severity);return <li key={item.id} className="flex flex-wrap items-start justify-between gap-3 py-3"><div className="min-w-0 flex-1"><div className="flex flex-wrap items-center gap-2"><p className="font-bold">{item.titleAr}</p><Badge variant={itemMeta.variant}>{itemMeta.label}</Badge></div><p className="mt-1 text-sm leading-6 text-muted-foreground">{item.detailAr}</p>{item.occurredAtUtc&&<p className="mt-1 text-xs text-muted-foreground">{new Date(item.occurredAtUtc).toLocaleString('ar-EG')}</p>}</div>{item.href&&<Button asChild type="button" size="sm" variant="outline"><Link to={item.href}>افتح<ExternalLink className="ms-1 size-3.5"/></Link></Button>}</li>})}</ul>}
   <Button asChild type="button" variant="outline"><Link to={section.href}>افتح {section.titleAr}</Link></Button>
  </CardContent></Card>})}</div>}
 </div>
}
