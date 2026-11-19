import { useState, useMemo } from 'react'
import {
  Badge,
  Card,
  CardContent,
  CardHeader,
  CardTitle,
  DataTable,
  PageHeader,
  SearchField,
  BidiText,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { usePermissions, useRoles } from '../hooks/use-identity'
import type { PermissionResponse, RoleResponse } from '../types/identity.types'
import {
  KeyRound,
  Layers,
  Search,
  Shield,
  ShieldCheck,
} from 'lucide-react'

export function RolesPage() {
  const roles = useRoles()
  const permissions = usePermissions()

  const [selectedModule, setSelectedModule] = useState<string>('ALL')
  const [searchQuery, setSearchQuery] = useState<string>('')

  // Roles columns for DataTable
  const roleColumns: ColumnDef<RoleResponse>[] = [
    {
      id: 'role',
      header: 'الدور واسم التعريف',
      cell: ({ row }) => (
        <div className="flex items-center gap-3">
          <div className="flex size-9 items-center justify-center rounded-xl bg-emerald-50 text-emerald-700 border border-emerald-200">
            <Shield className="size-4.5" />
          </div>
          <div>
            <p className="font-bold text-slate-900">{row.nameAr}</p>
            <p className="font-mono text-xs text-slate-400" dir="ltr">
              {row.code}
            </p>
          </div>
        </div>
      ),
    },
    {
      id: 'type',
      header: 'نوع الدور',
      cell: ({ row }) => (
        <Badge variant={row.isSystemRole ? 'teal' : 'outline'}>
          {row.isSystemRole ? 'دور نظامي أساسي' : 'دور مخصص'}
        </Badge>
      ),
    },
    {
      id: 'nameEn',
      header: 'الاسم اللاتيني (System Name)',
      cell: ({ row }) => (
        <span className="font-mono text-xs text-slate-500" dir="ltr">
          <BidiText>{row.nameEn}</BidiText>
        </span>
      ),
    },
    {
      id: 'permissionsCount',
      header: 'عدد الصلاحيات الممنوحة',
      cell: ({ row }) => (
        <span className="inline-flex items-center gap-1.5 rounded-full bg-slate-100 px-2.5 py-0.5 text-xs font-semibold text-slate-700">
          <KeyRound className="size-3 text-slate-500" />
          <span>{row.permissionCodes.length} صلاحية</span>
        </span>
      ),
    },
  ]

  // Filter modules list
  const allModules = useMemo(() => {
    const list = Array.from(
      new Set((permissions.data ?? []).map((p: PermissionResponse) => p.module))
    )
    return list.sort()
  }, [permissions.data])

  // Filter permissions
  const filteredPermissions = useMemo(() => {
    return (permissions.data ?? []).filter((p: PermissionResponse) => {
      const matchesModule =
        selectedModule === 'ALL' || p.module === selectedModule
      const matchesSearch =
        !searchQuery ||
        p.nameAr.toLowerCase().includes(searchQuery.toLowerCase()) ||
        p.nameEn.toLowerCase().includes(searchQuery.toLowerCase()) ||
        p.code.toLowerCase().includes(searchQuery.toLowerCase())
      return matchesModule && matchesSearch
    })
  }, [permissions.data, selectedModule, searchQuery])

  return (
    <div className="space-y-8">
      {/* 1. Header */}
      <PageHeader
        title="الأدوار والصلاحيات"
        subtitle="مراجعة قوالب الأدوار المعتمدة وكتالوج الصلاحيات المركزي لكافة وحدات المنظومة."
      />

      {/* 2. System Roles Section */}
      <div className="space-y-3">
        <div className="flex items-center justify-between">
          <div className="flex items-center gap-2">
            <div className="flex size-7 items-center justify-center rounded-lg bg-emerald-600 text-white">
              <ShieldCheck className="size-4" />
            </div>
            <h2 className="text-lg font-bold text-slate-900">
              قوالب الأدوار النظامية ({roles.data?.length ?? 0})
            </h2>
          </div>
          <span className="text-xs text-slate-500">
            الأدوار تمثل حزم الصلاحيات المعتمدة للوظائف الصيدلية
          </span>
        </div>

        <DataTable
          columns={roleColumns}
          data={roles.data ?? []}
          isLoading={roles.isLoading}
          error={roles.isError ? roles.error : null}
          onRetry={() => void roles.refetch()}
          emptyTitle="لا توجد أدوار مسجلة"
        />
      </div>

      {/* 3. Central Permission Catalog Section */}
      <Card className="border-slate-200 bg-white shadow-xs">
        <CardHeader className="border-b border-slate-100 p-5">
          <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
            <div className="flex items-center gap-2.5">
              <div className="flex size-9 items-center justify-center rounded-xl bg-slate-900 text-white">
                <Layers className="size-5" />
              </div>
              <div>
                <CardTitle className="text-base font-bold text-slate-900">
                  كتالوج الصلاحيات المركزي ({permissions.data?.length ?? 0})
                </CardTitle>
                <p className="text-xs text-slate-500">
                  الصلاحيات التفصيلية المنفذة على مستوى الخادم لضبط أمان العمليات
                </p>
              </div>
            </div>

            {/* Search Input */}
            <div className="w-full sm:w-72">
              <SearchField
                value={searchQuery}
                onChange={setSearchQuery}
                placeholder="ابحث باسم الصلاحية أو الرمز..."
              />
            </div>
          </div>

          {/* Module Filter Chips */}
          <div className="flex flex-wrap items-center gap-1.5 pt-4">
            <button
              type="button"
              onClick={() => setSelectedModule('ALL')}
              className={`rounded-lg px-3 py-1 text-xs font-semibold transition-colors ${
                selectedModule === 'ALL'
                  ? 'bg-slate-900 text-white shadow-2xs'
                  : 'bg-slate-100 text-slate-600 hover:bg-slate-200'
              }`}
            >
              الكل ({permissions.data?.length ?? 0})
            </button>
            {allModules.map((mod) => {
              const count = (permissions.data ?? []).filter(
                (p: PermissionResponse) => p.module === mod
              ).length
              const isSelected = selectedModule === mod
              return (
                <button
                  key={mod}
                  type="button"
                  onClick={() => setSelectedModule(mod)}
                  className={`rounded-lg px-2.5 py-1 text-xs font-semibold transition-colors ${
                    isSelected
                      ? 'bg-emerald-700 text-white shadow-2xs'
                      : 'bg-slate-100 text-slate-600 hover:bg-slate-200'
                  }`}
                >
                  {mod} ({count})
                </button>
              )
            })}
          </div>
        </CardHeader>

        <CardContent className="p-5">
          {filteredPermissions.length === 0 ? (
            <div className="py-12 text-center text-slate-400">
              <Search className="mx-auto size-8 opacity-40 mb-2" />
              <p className="text-sm font-medium">لا توجد صلاحيات تطابق خيارات البحث الحالية.</p>
            </div>
          ) : (
            <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
              {filteredPermissions.map((permission: PermissionResponse) => (
                <PermissionCard key={permission.id} permission={permission} />
              ))}
            </div>
          )}
        </CardContent>
      </Card>
    </div>
  )
}

function PermissionCard({ permission }: { permission: PermissionResponse }) {
  const sensitivityBadge = {
    CRITICAL: {
      label: 'حرجة للغاية',
      style: 'bg-rose-50 text-rose-800 border-rose-200',
      dot: 'bg-rose-600',
    },
    HIGH: {
      label: 'عالية الحساسية',
      style: 'bg-amber-50 text-amber-900 border-amber-200',
      dot: 'bg-amber-600',
    },
    MEDIUM: {
      label: 'متوسطة',
      style: 'bg-blue-50 text-blue-800 border-blue-200',
      dot: 'bg-blue-600',
    },
    LOW: {
      label: 'عادية',
      style: 'bg-slate-100 text-slate-700 border-slate-200',
      dot: 'bg-slate-400',
    },
  }[permission.sensitivity] ?? {
    label: permission.sensitivity,
    style: 'bg-slate-100 text-slate-700 border-slate-200',
    dot: 'bg-slate-400',
  }

  return (
    <div className="flex flex-col justify-between rounded-xl border border-slate-200/90 bg-white p-4 shadow-xs transition-shadow hover:shadow-sm">
      <div>
        <div className="flex items-start justify-between gap-2 mb-2">
          <span className="rounded bg-slate-100 px-2 py-0.5 text-[10px] font-bold text-slate-600 uppercase">
            {permission.module}
          </span>
          <span
            className={`inline-flex items-center gap-1.5 rounded-full border px-2 py-0.5 text-[10px] font-semibold ${sensitivityBadge.style}`}
          >
            <span className={`size-1.5 rounded-full ${sensitivityBadge.dot}`} />
            {sensitivityBadge.label}
          </span>
        </div>

        <h4 className="text-sm font-bold text-slate-900 leading-snug">
          {permission.nameAr}
        </h4>

        <div className="mt-1 font-mono text-[11px] text-emerald-700">
          <BidiText>{permission.code}</BidiText>
        </div>

        <p className="mt-2 text-xs text-slate-400 font-mono" dir="ltr">
          {permission.nameEn}
        </p>
      </div>
    </div>
  )
}
