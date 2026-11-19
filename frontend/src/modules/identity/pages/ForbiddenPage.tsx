import { Link } from 'react-router-dom'
import { ArrowRight, Home, ShieldAlert } from 'lucide-react'
import { Button, Card, CardContent } from '@/common/components'

export function ForbiddenPage() {
  return (
    <div className="flex min-h-[60vh] items-center justify-center p-4">
      <Card className="max-w-md border border-slate-200/80 bg-white text-center shadow-sm">
        <CardContent className="space-y-5 pt-8 pb-8">
          <div className="mx-auto flex size-14 items-center justify-center rounded-2xl bg-rose-50 text-rose-600 ring-8 ring-rose-50/50">
            <ShieldAlert className="size-7" />
          </div>

          <div className="space-y-2">
            <h1 className="text-xl font-bold tracking-tight text-slate-900">
              صلاحية غير كافية
            </h1>
            <p className="text-sm leading-relaxed text-slate-500">
              أنت لا تملك الصلاحية اللازمة للوصول إلى هذه الشاشة أو تنفيذ هذا الإجراء.
            </p>
          </div>

          <div className="rounded-xl border border-slate-100 bg-slate-50 p-3.5 text-xs text-slate-600">
            إذا كنت بحاجة إلى هذه الصلاحية لأداء مهام عملك، تواصل مع مدير النظام لمنح دورك الصلاحية المعتمدة.
          </div>

          <div className="flex justify-center gap-3 pt-2">
            <Button asChild variant="default" className="gap-2 bg-emerald-600 hover:bg-emerald-700">
              <Link to="/platform">
                <Home className="size-4" />
                الرئيسية
              </Link>
            </Button>
            <Button asChild variant="outline" className="gap-2 border-slate-200 text-slate-700 hover:bg-slate-50" onClick={() => window.history.back()}>
              <Link to="#">
                <ArrowRight className="size-4" />
                رجوع
              </Link>
            </Button>
          </div>
        </CardContent>
      </Card>
    </div>
  )
}
