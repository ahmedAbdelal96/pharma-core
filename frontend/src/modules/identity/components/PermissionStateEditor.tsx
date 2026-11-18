import { useState } from 'react'
import { Button, Card, CardContent, Badge, Input } from '@/common/components'
import { usePermissionEditor, useSetPermission } from '../hooks/use-identity'
import type { PermissionEditorItem } from '../types/identity.types'

export function PermissionStateEditor({ userId }: { readonly userId: string }) {
  const [search, setSearch] = useState('')
  const { data, isLoading, isError, refetch } = usePermissionEditor(userId)
  const mutation = useSetPermission()
  const items = (data ?? []).filter((item) => `${item.code} ${item.nameAr}`.toLowerCase().includes(search.toLowerCase()))
  if (isLoading) return <p className="text-sm text-muted-foreground">جاري تحميل مصفوفة الصلاحيات...</p>
  if (isError) return <p className="text-sm text-destructive">تعذر تحميل الصلاحيات. <Button variant="link" size="sm" onClick={() => void refetch()}>إعادة المحاولة</Button></p>
  return <div className="space-y-3" aria-live="polite">
    <Input value={search} onChange={(event) => setSearch(event.target.value)} placeholder="ابحث في الصلاحيات" aria-label="البحث في الصلاحيات" />
    <div className="space-y-2">
      {items.length === 0 && <p className="rounded-lg border border-dashed border-border p-4 text-sm text-muted-foreground">لا توجد صلاحيات مطابقة للبحث.</p>}
      {items.map((item) => <PermissionRow key={item.permissionId} item={item} busy={mutation.isPending} onChange={(isGranted) => mutation.mutate({ userId, permissionId: item.permissionId, request: { isGranted, reason: 'تعديل من شاشة إدارة المستخدم' } })} />)}
    </div>
  </div>
}

function PermissionRow({ item, busy, onChange }: { readonly item: PermissionEditorItem; readonly busy: boolean; readonly onChange: (value?: boolean) => void }) {
  const direct = item.directState === 'GRANT' ? true : item.directState === 'DENY' ? false : undefined
  const inherited = item.inheritedState === 'GRANT' ? 'سماح من الدور' : 'لا يوجد سماح من الدور'
  const effective = item.effectiveState === 'GRANT' ? 'مسموح فعليًا' : 'ممنوع فعليًا'
  return <Card><CardContent className="flex flex-wrap items-center justify-between gap-3 py-3">
    <div><p className="font-semibold">{item.nameAr}</p><p className="font-mono text-xs text-muted-foreground" dir="ltr">{item.code}</p><div className="mt-1 flex flex-wrap gap-2"><Badge variant="outline" size="sm">{item.module}</Badge><Badge variant="secondary" size="sm">{item.sensitivity}</Badge><span className="text-xs text-muted-foreground">{inherited} · {effective}</span>{item.scopeStatus === 'SCOPE_BLOCKED' && <Badge variant="warning" size="sm">نطاق المخزن غير مفعل</Badge>}</div></div>
    <div className="flex items-center gap-2"><Button aria-pressed={direct === true} size="sm" variant={direct === true ? 'default' : 'outline'} disabled={busy || item.scopeStatus === 'SCOPE_BLOCKED'} onClick={() => onChange(direct === true ? undefined : true)}>سماح مباشر</Button><Button aria-pressed={direct === false} size="sm" variant={direct === false ? 'destructive' : 'outline'} disabled={busy || item.scopeStatus === 'SCOPE_BLOCKED'} onClick={() => onChange(direct === false ? undefined : false)}>منع مباشر</Button></div>
  </CardContent></Card>
}
