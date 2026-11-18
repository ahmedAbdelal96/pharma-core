import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Badge, Button, Card, CardContent, CardHeader, CardTitle, ConfirmDialog, ErrorState, PageHeader } from '@/common/components'
import { useCurrentUser } from '../hooks/use-auth'
import { useSessions } from '../hooks/use-identity'
import { identityApi } from '../services/identity.api'
import type { SessionResponse } from '../types/identity.types'

export function SessionsPage() {
  const user = useCurrentUser()
  const sessions = useSessions(user.data?.userId)
  const [selected, setSelected] = useState<SessionResponse>()
  const queryClient = useQueryClient()
  const revoke = useMutation({ mutationFn: (sessionId: string) => identityApi.revokeSession(sessionId), onSuccess: () => { setSelected(undefined); queryClient.invalidateQueries({ queryKey: ['identity', 'sessions'] }) } })
  if (user.isError || !user.data) return <ErrorState onRetry={() => void user.refetch()} />
  return <div className="space-y-5"><PageHeader title="جلسات الدخول" subtitle="راجع الأجهزة النشطة وألغِ أي جلسة غير معروفة." /><Card><CardHeader><CardTitle>الجلسات الحالية</CardTitle></CardHeader><CardContent className="space-y-3">{sessions.isLoading && <p>جاري تحميل الجلسات...</p>}{sessions.isError && <ErrorState onRetry={() => void sessions.refetch()} />}{!sessions.isLoading && !sessions.isError && sessions.data?.length === 0 && <p className="text-sm text-muted-foreground">لا توجد جلسات محفوظة.</p>}{sessions.data?.map((session) => <div key={session.id} className="flex flex-wrap items-center justify-between gap-3 rounded-lg border border-border p-3"><div><p className="font-semibold">{session.workstationName ?? 'جهاز غير مسمى'} {session.isCurrent && <Badge variant="success">الجلسة الحالية</Badge>} {session.isRevoked && <Badge variant="warning">منتهية</Badge>}</p><p className="text-xs text-muted-foreground">{session.ipAddress ?? 'عنوان غير متاح'} · آخر نشاط {new Date(session.lastSeenAtUtc).toLocaleString('ar-EG')}</p></div>{!session.isCurrent && !session.isRevoked && <Button variant="destructive" size="sm" onClick={() => setSelected(session)}>إلغاء الجلسة</Button>}</div>)}</CardContent></Card>{revoke.isError && <p className="text-sm text-destructive">تعذر إلغاء الجلسة. حدّث القائمة وحاول مرة أخرى.</p>}<ConfirmDialog open={Boolean(selected)} onOpenChange={(open) => !open && setSelected(undefined)} title="إلغاء جلسة الدخول؟" message="سيتم إنهاء الجلسة المحددة فورًا ولن يمكن استخدامها مرة أخرى." onConfirm={() => selected && revoke.mutate(selected.id)} isLoading={revoke.isPending} /></div>
}
