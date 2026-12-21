import { useEffect, useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { Eye, Plus } from 'lucide-react'
import { Badge, BidiText, Button, Combobox, DataTable, FilterBar, PageHeader, Pagination, SearchField } from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCurrentUser } from '@/modules/identity'
import { useCreateEmployee, useEmployeeJobs, useEmployees } from '../hooks/use-employees'
import type { EmploymentStatus, EmployeeListResponse, EmployeeRequest } from '../types/employees.types'
import { EmployeeFormDialog } from '../components/EmployeeFormDialog'

const statusLabels: Record<EmploymentStatus, string> = {
  Active: 'على رأس العمل',
  Suspended: 'موقوف مؤقتًا',
  Retired: 'منتهية خدمته',
  Deactivated: 'غير مفعل',
}

const statusVariants: Record<EmploymentStatus, 'success' | 'warning' | 'destructive' | 'secondary'> = {
  Active: 'success',
  Suspended: 'warning',
  Retired: 'destructive',
  Deactivated: 'secondary',
}

export function EmployeesPage() {
  const navigate = useNavigate()
  const [search, setSearch] = useState('')
  const [status, setStatus] = useState<EmploymentStatus | null>(null)
  const [jobId, setJobId] = useState<string | null>(null)
  const [page, setPage] = useState(1)
  const [formOpen, setFormOpen] = useState(false)
  const currentUser = useCurrentUser()
  const [userInitiatedQuery, setUserInitiatedQuery] = useState(false)

  const query = useEmployees(
    { page, pageSize: 25, search, status: status ?? undefined, jobId: jobId ?? undefined },
    userInitiatedQuery ? 'user' : 'background'
  )

  useEffect(() => {
    if (userInitiatedQuery && query.isFetched) setUserInitiatedQuery(false)
  }, [query.isFetched, userInitiatedQuery])

  const jobs = useEmployeeJobs()
  const create = useCreateEmployee()

  const reset = () => {
    setUserInitiatedQuery(true)
    setSearch('')
    setStatus(null)
    setJobId(null)
    setPage(1)
  }

  const openCreate = () => setFormOpen(true)

  const handleCreate = (request: EmployeeRequest) => {
    create.mutate(request, { onSuccess: () => setFormOpen(false) })
  }

  const columns: ColumnDef<EmployeeListResponse>[] = [
    {
      id: 'employee',
      header: 'الموظف',
      cell: ({ row }) => (
        <div>
          <p className="font-semibold text-slate-900">{row.nameAr}</p>
          <p className="text-xs text-muted-foreground font-mono" dir="ltr">
            <BidiText>{row.employeeCode ?? 'بدون كود'}</BidiText>
          </p>
        </div>
      ),
      sortable: true,
    },
    {
      id: 'job',
      header: 'الوظيفة',
      cell: ({ row }) => row.job?.nameAr ?? row.job?.code ?? 'غير محددة',
    },
    {
      id: 'status',
      header: 'الحالة',
      cell: ({ row }) => (
        <Badge variant={statusVariants[row.status]}>
          <span className="me-1.5 size-1.5 rounded-full bg-current" />
          {statusLabels[row.status]}
        </Badge>
      ),
    },
    {
      id: 'account',
      header: 'حساب الدخول',
      cell: ({ row }) =>
        row.account ? (
          <span className="font-medium text-slate-800">{row.account.displayName}</span>
        ) : (
          <span className="text-muted-foreground text-xs">بدون حساب</span>
        ),
    },
    {
      id: 'actions',
      header: 'إجراءات',
      align: 'end',
      cell: ({ row }) => (
        <Button
          size="sm"
          variant="outline"
          className="gap-1.5 border-slate-200 text-slate-700 hover:bg-slate-50"
          onClick={(event) => {
            event.stopPropagation()
            navigate(`/employees/${row.id}`)
          }}
        >
          <Eye className="size-4 text-emerald-600" />
          عرض الملف
        </Button>
      ),
    },
  ]
  if (currentUser.data?.permissions.includes('employees.salary.view')) {
    columns.splice(1, 0, { id: 'salary', header: 'الراتب الشهري', cell: ({ row }) => row.monthlySalaryText ? `${row.monthlySalaryText} ج.م` : <span className="text-muted-foreground">غير محدد</span> })
  }

  return (
    <div className="space-y-5">
      <PageHeader
        title="الموظفون"
        subtitle="بيانات الموظفين وحالتهم الوظيفية وربطهم بحسابات الدخول، مع الحفاظ على مرجع بيانات النظام القديم."
        primaryAction={
          currentUser.data?.permissions.includes('employees.create')
            ? {
                label: 'إضافة موظف',
                icon: <Plus className="size-4" />,
                onClick: openCreate,
              }
            : undefined
        }
      />

      {currentUser.data?.permissions.includes('employees.salary.view') && <div className="flex justify-end"><Button variant="outline" onClick={() => navigate('/employees/salaries')}>إدارة مرتبات الشهر</Button></div>}

      <FilterBar
        searchInput={
          <SearchField
            value={search}
            onChange={(value) => {
              setUserInitiatedQuery(true)
              setSearch(value)
              setPage(1)
            }}
            placeholder="ابحث باسم الموظف أو الكود أو الرقم القديم"
          />
        }
        activeFilterCount={(search ? 1 : 0) + (status ? 1 : 0) + (jobId ? 1 : 0)}
        onResetFilters={reset}
      >
        <Combobox
          className="max-w-52"
          value={status}
          onChange={(value) => {
            setUserInitiatedQuery(true)
            setStatus(value as EmploymentStatus | null)
            setPage(1)
          }}
          options={Object.entries(statusLabels).map(([val, label]) => ({
            value: val,
            label,
          }))}
          placeholder="كل الحالات"
          searchPlaceholder="ابحث في الحالات"
        />
        <Combobox
          className="max-w-64"
          value={jobId}
          onChange={(value) => {
            setUserInitiatedQuery(true)
            setJobId(value)
            setPage(1)
          }}
          options={(jobs.data ?? []).map((job) => ({
            value: job.id,
            label: job.nameAr ?? job.code,
            description: job.nameAr ? job.code : undefined,
          }))}
          placeholder="كل الوظائف"
          searchPlaceholder="ابحث في الوظائف"
        />
      </FilterBar>

      <DataTable
        columns={columns}
        data={query.data?.items ?? []}
        isLoading={query.isLoading}
        error={query.isError ? query.error : null}
        onRetry={() => void query.refetch()}
        isFiltered={Boolean(search || status || jobId)}
        onResetFilters={reset}
        emptyTitle="لا يوجد موظفون"
        emptyDescription="أضف الموظف الأول أو راجع بيانات الاستيراد المرحلي."
        onRowClick={(row) => navigate(`/employees/${row.id}`)}
      />

      <Pagination
        pageIndex={page - 1}
        pageSize={25}
        totalCount={query.data?.totalCount ?? 0}
        onPageChange={(next) => setPage(next + 1)}
      />

      <EmployeeFormDialog
        open={formOpen}
        jobs={jobs.data ?? []}
        isPending={create.isPending}
        hasError={create.isError}
        onClose={() => setFormOpen(false)}
        onSave={handleCreate}
      />
    </div>
  )
}
