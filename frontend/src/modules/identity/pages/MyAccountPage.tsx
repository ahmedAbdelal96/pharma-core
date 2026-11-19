import { useState } from 'react'
import { Link } from 'react-router-dom'
import { KeyRound, Shield, ShieldCheck, UserCheck } from 'lucide-react'
import { Badge, BidiText, Button, Card, CardContent, CardHeader, CardTitle, ErrorState, PageHeader, SearchField } from '@/common/components'
import { useCurrentUser } from '../hooks/use-auth'

export function MyAccountPage() {
  const { data, isLoading, isError, refetch } = useCurrentUser()
  const [search, setSearch] = useState('')

  if (isLoading) {
    return (
      <div className="flex min-h-64 items-center justify-center">
        <div className="flex items-center gap-3 text-sm text-slate-500">
          <span className="size-4 animate-spin rounded-full border-2 border-emerald-600 border-t-transparent" />
          جاري تحميل بيانات الحساب...
        </div>
      </div>
    )
  }

  if (isError || !data) {
    return <ErrorState onRetry={() => void refetch()} />
  }

  const filteredPermissions = data.permissions.filter(p =>
    p.toLowerCase().includes(search.toLowerCase())
  )

  return (
    <div className="mx-auto max-w-5xl space-y-6">
      <PageHeader
        title="ملف الحساب الشخصي"
        subtitle="بيانات حسابك الحالي والأدوار الممنوحة لك ومصفوفة الصلاحيات الفعالة."
        primaryAction={{
          label: 'تغيير كلمة المرور',
          icon: <KeyRound className="size-4" />,
          onClick: () => {
            window.location.href = '/identity/me/password'
          },
        }}
      />

      <div className="grid gap-6 md:grid-cols-3">
        {/* Profile Card */}
        <Card className="border border-slate-200/80 bg-white shadow-xs md:col-span-1">
          <CardHeader className="border-b border-slate-100 bg-slate-50/50 pb-4">
            <div className="flex items-center gap-3">
              <div className="flex size-12 items-center justify-center rounded-2xl bg-gradient-to-br from-emerald-500 to-emerald-700 text-lg font-bold text-white shadow-sm">
                {data.displayName.charAt(0) || 'U'}
              </div>
              <div className="min-w-0 flex-1">
                <CardTitle className="truncate text-base font-bold text-slate-900">
                  {data.displayName}
                </CardTitle>
                <p className="font-mono text-xs text-slate-500" dir="ltr">
                  <BidiText>{data.username}</BidiText>
                </p>
              </div>
            </div>
          </CardHeader>
          <CardContent className="space-y-4 pt-4">
            <div className="space-y-2">
              <span className="text-xs font-semibold text-slate-500">الحالة</span>
              <div>
                <Badge variant={data.status === 'Active' ? 'success' : 'warning'}>
                  <span className="me-1.5 size-1.5 rounded-full bg-emerald-500" />
                  {data.status === 'Active' ? 'حساب نشط' : data.status}
                </Badge>
              </div>
            </div>

            <div className="space-y-2">
              <span className="text-xs font-semibold text-slate-500">الأدوار الممنوحة</span>
              <div className="flex flex-wrap gap-1.5">
                {data.roles.length > 0 ? (
                  data.roles.map((role) => (
                    <Badge key={role.id} variant="teal" className="gap-1">
                      <Shield className="size-3" />
                      {role.nameAr}
                    </Badge>
                  ))
                ) : (
                  <span className="text-xs text-slate-400">بدون أدوار معينة</span>
                )}
              </div>
            </div>

            <div className="pt-2">
              <Button asChild variant="outline" className="w-full gap-2 border-slate-200 text-slate-700 hover:bg-slate-50">
                <Link to="/identity/me/password">
                  <KeyRound className="size-4 text-emerald-600" />
                  تغيير كلمة المرور
                </Link>
              </Button>
            </div>
          </CardContent>
        </Card>

        {/* Effective Permissions Panel */}
        <Card className="border border-slate-200/80 bg-white shadow-xs md:col-span-2">
          <CardHeader className="border-b border-slate-100 bg-slate-50/50 pb-3">
            <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
              <div className="flex items-center gap-2">
                <ShieldCheck className="size-5 text-emerald-600" />
                <CardTitle className="text-base font-bold text-slate-900">
                  الصلاحيات الفعالة
                </CardTitle>
                <Badge variant="secondary" className="font-mono text-xs">
                  {data.permissions.length}
                </Badge>
              </div>
              <div className="w-full sm:w-60">
                <SearchField
                  value={search}
                  onChange={setSearch}
                  placeholder="ابحث في الصلاحيات..."
                />
              </div>
            </div>
          </CardHeader>
          <CardContent className="pt-4">
            {filteredPermissions.length > 0 ? (
              <div className="flex flex-wrap gap-1.5 max-h-96 overflow-y-auto p-1">
                {filteredPermissions.map((permission) => (
                  <Badge
                    key={permission}
                    variant="outline"
                    className="border-slate-200 bg-slate-50/60 font-mono text-[11px] font-medium text-slate-700 hover:border-emerald-300"
                    dir="ltr"
                  >
                    <UserCheck className="me-1 size-3 text-emerald-600" />
                    {permission}
                  </Badge>
                ))}
              </div>
            ) : (
              <div className="py-8 text-center text-sm text-slate-400">
                لا توجد صلاحيات تطابق البحث
              </div>
            )}
          </CardContent>
        </Card>
      </div>
    </div>
  )
}
