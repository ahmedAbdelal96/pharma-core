import { Link } from 'react-router-dom'
import { Combobox, MoneyDisplay } from '@/common/components'
import type { ReportFilters } from '../services/reports.api'
import { reportsApi } from '../services/reports.api'
import { useReportStores } from '../hooks/use-reports'
import type { R14Action } from '../types/finance-r14.types'

export const r14Masked = 'محجوب بالصلاحية'
export const r14Unknown = 'غير محسوم'
export const r14Money = (value?: string | null, currency = 'EGP') =>
  value == null ? '—' : <MoneyDisplay value={value} currency={currency} size="sm" />

export const ACCOUNT_TYPE_OPTIONS = [
  { value: 'CashDrawer', label: 'درج النقدية' },
  { value: 'Safe', label: 'الخزنة' },
  { value: 'InstaPay', label: 'إنستاباي' },
  { value: 'VodafoneCash', label: 'فودافون كاش' },
  { value: 'Wallet', label: 'محفظة إلكترونية' },
  { value: 'BankAccount', label: 'حساب بنكي' },
  { value: 'CardSettlement', label: 'تسوية بطاقات' },
  { value: 'Other', label: 'أخرى' },
]

export const MOVEMENT_TYPE_OPTIONS = [
  { value: 'SaleTender', label: 'تسوية بيع فورية' },
  { value: 'CustomerCollection', label: 'تحصيل / توريد عميل' },
  { value: 'OtherIncome', label: 'إيراد آخر' },
  { value: 'SaleRefund', label: 'مردود نقدي لعميل' },
  { value: 'SupplierPayment', label: 'دفعة لمورد' },
  { value: 'SupplierRefund', label: 'رد نقدي من مورد' },
  { value: 'Expense', label: 'مصروف' },
  { value: 'PaymentProcessingFee', label: 'رسوم معالجة دفع' },
  { value: 'CashDeposit', label: 'إيداع نقدي' },
  { value: 'CashWithdrawal', label: 'سحب نقدي' },
  { value: 'InternalTransfer', label: 'تحويل داخلي' },
  { value: 'OwnerContribution', label: 'مساهمة مالك' },
  { value: 'OwnerWithdrawal', label: 'سحب مالك' },
  { value: 'OpeningBalance', label: 'رصيد افتتاحي معتمد' },
  { value: 'Adjustment', label: 'تسوية' },
  { value: 'Reversal', label: 'عكس حركة' },
]

export function R14Actions({ actions }: { actions?: R14Action[] | null }) {
  if (!actions?.length) return <span className="text-muted-foreground">—</span>
  return <span className="flex flex-wrap gap-1">
    {actions.map(action =>
      <Link key={`${action.kind}-${action.path}`} to={action.path}
        className="rounded-md bg-muted/60 px-1.5 py-0.5 text-[11px] font-medium text-primary hover:underline">
        {action.labelAr}
      </Link>)}
  </span>
}

type FilterProps = {
  idPrefix: string; filters: ReportFilters
  update: (changes: Partial<ReportFilters>) => void
}

export function R14StoreFilter({ idPrefix, filters, update }: FilterProps) {
  const stores = useReportStores()
  return <Combobox id={`${idPrefix}-store`} className="w-44" label="المخزن"
    value={filters.storeId ?? null} onChange={value => update({ storeId: value ?? undefined })}
    options={[{ value: '', label: 'كل المخازن' },
      ...(stores.data ?? []).map(store => ({ value: store.id, label: `${store.nameAr}${store.isPrimary ? ' · الرئيسي' : ''}` }))]}
    placeholder="كل المخازن" searchPlaceholder="ابحث عن مخزن" />
}

export function R14AccountFilter({ idPrefix, filters, update, label = 'الحساب' }: FilterProps & { label?: string }) {
  return <Combobox id={`${idPrefix}-account`} className="w-52" label={label}
    value={filters.accountId ?? null} onChange={value => update({ accountId: value ?? undefined })}
    asyncSearch={async term => (await reportsApi.accountOptions(term, filters.accountId)).map(account => ({
      value: account.id, label: account.name,
      description: `${account.accountTypeLabelAr} · ${account.currency}${account.isActive ? '' : ' · موقوف'} · ${account.storeNameAr}`,
    }))}
    placeholder="كل الحسابات" searchPlaceholder="ابحث عن حساب" emptyMessage="مفيش حسابات مطابقة" />
}

export function R14AccountTypeFilter({ idPrefix, filters, update }: FilterProps) {
  return <Combobox id={`${idPrefix}-account-type`} className="w-44" label="نوع الحساب"
    value={filters.accountType ?? null} onChange={value => update({ accountType: value ?? undefined })}
    options={[{ value: '', label: 'كل الأنواع' }, ...ACCOUNT_TYPE_OPTIONS]}
    placeholder="كل الأنواع" searchPlaceholder="ابحث عن نوع" />
}

export function R14EmployeeUserFilter({ idPrefix, filters, update }: FilterProps) {
  return <Combobox id={`${idPrefix}-employee-user`} className="w-52" label="الموظف"
    value={filters.employeeUserId ?? null} onChange={value => update({ employeeUserId: value ?? undefined })}
    asyncSearch={async term => (await reportsApi.employeeOptions(term, filters.employeeUserId)).map(employee => ({
      value: employee.userId, label: employee.name,
      description: employee.status === 'Active' ? employee.username : `${employee.username} · حساب غير نشط`,
    }))}
    placeholder="كل الموظفين" searchPlaceholder="ابحث بالاسم أو اسم المستخدم" emptyMessage="مفيش موظفين مطابقين" />
}

export function R14EmployeeFilter({ idPrefix, filters, update }: FilterProps) {
  return <Combobox id={`${idPrefix}-employee`} className="w-52" label="الموظف"
    value={filters.employeeId ?? null} onChange={value => update({ employeeId: value ?? undefined })}
    asyncSearch={async term => (await reportsApi.employeeEntityOptions(term, filters.employeeId)).map(employee => ({
      value: employee.id, label: employee.nameAr,
      description: [employee.employeeCode, employee.statusLabelAr].filter(Boolean).join(' · '),
    }))}
    placeholder="كل الموظفين" searchPlaceholder="ابحث بالاسم أو الكود" emptyMessage="مفيش موظفين مطابقين" />
}

export function R14CategoryFilter({ idPrefix, filters, update }: FilterProps) {
  return <Combobox id={`${idPrefix}-category`} className="w-52" label="التصنيف"
    value={filters.categoryId ?? null} onChange={value => update({ categoryId: value ?? undefined })}
    asyncSearch={async term => (await reportsApi.financialCategoryOptions(term, filters.categoryId)).map(category => ({
      value: category.id, label: category.nameAr,
      description: `${category.kindLabelAr}${category.isActive ? '' : ' · موقوف'}`,
    }))}
    placeholder="كل التصنيفات" searchPlaceholder="ابحث عن تصنيف" emptyMessage="مفيش تصنيفات مطابقة" />
}
