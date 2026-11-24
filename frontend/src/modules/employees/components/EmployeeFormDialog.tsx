import { useState } from 'react'
import { Button, Combobox, Dialog, DialogCancelButton, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle, FormField, Input } from '@/common/components'
import type { EmployeeRequest, EmployeeResponse, JobResponse } from '../types/employees.types'

export function EmployeeFormDialog({
  open,
  employee,
  jobs,
  isPending,
  hasError,
  onClose,
  onSave,
}: {
  readonly open: boolean
  readonly employee?: EmployeeResponse
  readonly jobs: JobResponse[]
  readonly isPending: boolean
  readonly hasError: boolean
  readonly onClose: () => void
  readonly onSave: (request: EmployeeRequest) => void
}) {
  const [nameAr, setNameAr] = useState(employee?.nameAr ?? '')
  const [code, setCode] = useState(employee?.employeeCode ?? '')
  const [nameEn, setNameEn] = useState(employee?.nameEn ?? '')
  const [phoneNumber, setPhoneNumber] = useState(employee?.phoneNumber ?? '')
  const [hiredOn, setHiredOn] = useState(employee?.hiredOn ?? '')
  const [jobId, setJobId] = useState<string | null>(employee?.job?.id ?? null)

  const save = () =>
    onSave({
      nameAr,
      employeeCode: code,
      nameEn: nameEn || null,
      phoneNumber: employee?.phoneNumber !== undefined ? phoneNumber : undefined,
      hiredOn: hiredOn || null,
      jobId,
    })

  return (
    <Dialog open={open} onOpenChange={onClose}>
      <DialogHeader onClose={onClose}>
        <DialogTitle>{employee ? 'تعديل بيانات الموظف' : 'إضافة موظف جديد'}</DialogTitle>
        <DialogDescription>
          لا يتم إنشاء حساب دخول تلقائيًا للموظف؛ ربط الحساب خطوة منفصلة وتخضع لسياسات الهوية.
        </DialogDescription>
      </DialogHeader>
      <DialogContent>
        <div className="space-y-4">
          <FormField label="الاسم بالعربية" required>
            <Input value={nameAr} onChange={(e) => setNameAr(e.target.value)} placeholder="مثال: أحمد محمد علي" />
          </FormField>
          <FormField label="كود الموظف" required>
            <Input value={code} onChange={(e) => setCode(e.target.value)} dir="ltr" placeholder="مثال: EMP-001" />
          </FormField>
          <FormField label="الاسم بالإنجليزية">
            <Input value={nameEn} onChange={(e) => setNameEn(e.target.value)} dir="ltr" placeholder="مثال: Ahmed Mohamed" />
          </FormField>
          {employee?.phoneNumber !== undefined && (
            <FormField label="رقم الهاتف">
              <Input value={phoneNumber} onChange={(e) => setPhoneNumber(e.target.value)} dir="ltr" placeholder="مثال: 01012345678" />
            </FormField>
          )}
          <FormField label="تاريخ التعيين">
            <Input type="date" value={hiredOn} onChange={(e) => setHiredOn(e.target.value)} dir="ltr" />
          </FormField>
          <FormField label="الوظيفة">
            <Combobox
              value={jobId}
              onChange={setJobId}
              options={jobs.map((job) => ({
                value: job.id,
                label: job.nameAr ?? job.code,
                description: job.nameAr ? job.code : undefined,
              }))}
              placeholder="اختر الوظيفة إن كانت معروفة"
            />
          </FormField>
          {hasError && (
            <p className="text-sm text-destructive" role="alert">
              تعذر حفظ الموظف. راجع كود الموظف وتأكد من عدم تكراره ومن صلاحياتك ثم حاول مرة أخرى.
            </p>
          )}
        </div>
      </DialogContent>
      <DialogFooter>
        <DialogCancelButton onClick={onClose}>
          إلغاء
        </DialogCancelButton>
        <Button
          disabled={isPending || !nameAr.trim() || !code.trim()}
          onClick={save}
          className="bg-emerald-600 hover:bg-emerald-700"
        >
          {isPending ? 'جاري الحفظ...' : 'حفظ بيانات الموظف'}
        </Button>
      </DialogFooter>
    </Dialog>
  )
}
