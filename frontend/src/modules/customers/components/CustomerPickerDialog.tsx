import { useEffect, useState } from 'react'
import { Search, Plus } from 'lucide-react'
import {
  Badge,
  Button,
  DataTable,
  Dialog,
  DialogCancelButton,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
  Input,
  Pagination,
} from '@/common/components'
import type { ColumnDef } from '@/common/types/grid.types'
import { useCreateCustomer, useCustomers } from '../hooks/use-customers'
import type { Customer } from '../types/customers.types'

interface CustomerPickerDialogProps { readonly open: boolean; readonly onOpenChange: (open: boolean) => void; readonly onSelect: (customer: Customer) => void; readonly canCreate?: boolean }
export function CustomerPickerDialog({ open, onOpenChange, onSelect, canCreate = false }: CustomerPickerDialogProps) {
  const [search, setSearch] = useState(''); const [query, setQuery] = useState(''); const [page, setPage] = useState(1); const [creating, setCreating] = useState(false)
  const [nameAr, setNameAr] = useState(''); const [code, setCode] = useState(''); const [phone, setPhone] = useState(''); const [creditEligible, setCreditEligible] = useState(false); const [creditLimitText, setCreditLimitText] = useState('')
  useEffect(() => { const timer = window.setTimeout(() => { setQuery(search.trim()); setPage(1) }, 250); return () => window.clearTimeout(timer) }, [search])
  const customers = useCustomers({ page, pageSize: 15, search: query }); const create = useCreateCustomer()
  const columns: ColumnDef<Customer>[] = [
    { id: 'customer', header: 'العميل', cell: ({ row }) => <div><p className="font-bold">{row.nameAr}</p><p className="text-xs text-muted-foreground">{row.code} {row.phone ? `· ${row.phone}` : ''}</p></div> },
    { id: 'credit', header: 'الآجل', cell: ({ row }) => <Badge variant={row.creditEligible ? 'info' : 'secondary'}>{row.creditEligible ? (row.creditLimitText ? `ياخد آجل لحد ${row.creditLimitText} ج.م` : 'ياخد آجل بدون حد') : 'نقدي فقط'}</Badge> },
    { id: 'select', header: '', align: 'end', cell: ({ row }) => <Button size="sm" onClick={() => { onSelect(row); onOpenChange(false) }}>اختيار</Button> },
  ]
  const submit = () => { if (!nameAr.trim() || !code.trim()) return; create.mutate({ nameAr: nameAr.trim(), code: code.trim(), phone: phone.trim() || null, creditEligible, creditLimitText: creditLimitText.trim() || null }, { onSuccess: (customer) => { onSelect(customer); onOpenChange(false); setCreating(false); setNameAr(''); setCode(''); setPhone(''); setCreditEligible(false); setCreditLimitText('') } }) }
  return <Dialog open={open} onOpenChange={onOpenChange} size="2xl"><DialogHeader onClose={() => onOpenChange(false)}><DialogTitle>اختيار عميل</DialogTitle><DialogDescription>العميل اختياري. لا تستخدم اسمًا أو رقمًا تجريبيًا بدل هوية العميل.</DialogDescription></DialogHeader><DialogContent>{creating ? <div className="grid gap-3"><Input value={code} onChange={(e) => setCode(e.target.value)} placeholder="كود العميل" /><Input value={nameAr} onChange={(e) => setNameAr(e.target.value)} placeholder="اسم العميل" /><Input value={phone} onChange={(e) => setPhone(e.target.value)} placeholder="رقم التليفون (اختياري)" /><label className="flex items-center gap-2 text-xs font-bold"><input type="checkbox" checked={creditEligible} onChange={(e) => setCreditEligible(e.target.checked)} className="size-4" />يسمح ياخد آجل</label><Input value={creditLimitText} onChange={(e) => setCreditLimitText(e.target.value)} placeholder="أقصى مبلغ يبقى عليه (اختياري — سيبها فاضية لو مفيش حد)" inputMode="decimal" dir="ltr" aria-label="أقصى مبلغ يبقى على العميل" /><Button onClick={submit} disabled={create.isPending || !code.trim() || !nameAr.trim()}>{create.isPending ? 'جاري الحفظ...' : 'حفظ واختيار العميل'}</Button></div> : <><div className="flex gap-2"><Input value={search} onChange={(e) => setSearch(e.target.value)} placeholder="اسم العميل أو الكود أو التليفون..." startIcon={<Search className="size-4" />} autoFocus />{canCreate && <Button type="button" variant="outline" onClick={() => setCreating(true)}><Plus className="size-4" />عميل جديد</Button>}</div><DataTable columns={columns} data={customers.data?.items ?? []} isLoading={customers.isLoading} error={customers.isError ? 'تعذر تحميل العملاء.' : null} onRetry={() => void customers.refetch()} emptyTitle="لا يوجد عملاء مطابقون" emptyDescription="يمكنك إنشاء عميل جديد إذا كانت صلاحيتك تسمح." /><Pagination pageIndex={page - 1} pageSize={15} totalCount={customers.data?.totalCount ?? 0} onPageChange={(next) => setPage(next + 1)} /></>}</DialogContent><DialogFooter><DialogCancelButton onClick={() => onOpenChange(false)}>إلغاء</DialogCancelButton></DialogFooter></Dialog>
}
