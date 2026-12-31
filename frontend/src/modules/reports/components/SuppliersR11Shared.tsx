import { Combobox } from '@/common/components'
import { reportsApi, type ReportFilters } from '../services/reports.api'
import { useReportStores } from '../hooks/use-reports'
import type { R11UnitQuantity } from '../types/suppliers-r11.types'

export const r11Masked = 'محجوب بالصلاحية'
export const r11ShiftDate = (date: string, delta: number) => {
  const value = new Date(`${date}T00:00:00Z`)
  value.setUTCDate(value.getUTCDate() + delta)
  return value.toISOString().slice(0, 10)
}
export const r11Qty = (quantities?: R11UnitQuantity[] | null) =>
  !quantities?.length ? '—' : quantities.map(x => `${x.quantityText} ${x.unitNameAr}`).join(' · ')
export const r11Percent = (value?: string | null) => value == null ? '—' : `${value}%`

/** Searchable comboboxes only — never type a supplier/product/unit name or id. */
export function R11PartyFilters({ idPrefix, filters, update, canViewSuppliers, canViewEmployees,
  showStore = true, showSupplier = true, showProduct = false, showUnit = false, showEmployee = false }: {
  idPrefix: string; filters: ReportFilters; update: (changes: Partial<ReportFilters>) => void
  canViewSuppliers: boolean; canViewEmployees: boolean
  showStore?: boolean; showSupplier?: boolean; showProduct?: boolean; showUnit?: boolean; showEmployee?: boolean
}) {
  const stores = useReportStores()
  return <>
    {showStore && <Combobox id={`${idPrefix}-store`} className="w-48" label="المخزن"
      value={filters.storeId ?? null} onChange={value => update({ storeId: value ?? undefined })}
      options={[{ value: '', label: 'كل المخازن' }, ...(stores.data ?? []).map(store => ({ value: store.id, label: `${store.nameAr}${store.isPrimary ? ' · الرئيسي' : ''}` }))] }
      placeholder="كل المخازن" searchPlaceholder="ابحث عن مخزن" />}
    {showSupplier && canViewSuppliers && <Combobox id={`${idPrefix}-supplier`} className="w-56" label="المورد"
      value={filters.supplierId ?? null} onChange={value => update({ supplierId: value ?? undefined })}
      asyncSearch={async term => (await reportsApi.supplierOptions(term, filters.supplierId)).map(supplier => ({
        value: supplier.id, label: supplier.nameAr,
        description: supplier.lifecycle === 'Active' ? supplier.code : `${supplier.code} · ${supplier.lifecycle === 'Blocked' ? 'محظور' : 'غير نشط'}`,
      }))}
      placeholder="كل الموردين" searchPlaceholder="ابحث بالاسم أو الكود" emptyMessage="مفيش موردين مطابقين" />}
    {showProduct && <Combobox id={`${idPrefix}-product`} className="w-56" label="الصنف"
      value={filters.productId ?? null} onChange={value => update({ productId: value ?? undefined })}
      asyncSearch={async term => (await reportsApi.productOptions(term, filters.productId)).map(product => ({
        value: product.id, label: product.nameAr, description: product.nameEn ?? undefined,
      }))}
      placeholder="كل الأصناف" searchPlaceholder="ابحث باسم الصنف" emptyMessage="مفيش أصناف مطابقة" />}
    {showUnit && <Combobox id={`${idPrefix}-unit`} className="w-44" label="الوحدة"
      value={filters.unitId ?? null} onChange={value => update({ unitId: value ?? undefined })}
      asyncSearch={async term => (await reportsApi.unitOptions(term, filters.unitId)).map(unit => ({
        value: unit.id, label: unit.nameAr,
      }))}
      placeholder="كل الوحدات" searchPlaceholder="ابحث عن وحدة" emptyMessage="مفيش وحدات مطابقة" />}
    {showEmployee && canViewEmployees && <Combobox id={`${idPrefix}-employee`} className="w-52" label="الموظف"
      value={filters.employeeUserId ?? null} onChange={value => update({ employeeUserId: value ?? undefined })}
      asyncSearch={async term => (await reportsApi.employeeOptions(term, filters.employeeUserId)).map(employee => ({
        value: employee.userId, label: employee.name,
        description: employee.status === 'Active' ? employee.username : `${employee.username} · حساب غير نشط`,
      }))}
      placeholder="كل الموظفين" searchPlaceholder="ابحث بالاسم أو اسم المستخدم" emptyMessage="مفيش موظفين مطابقين" />}
  </>
}
