import { useState } from 'react'
import { useLocation, useNavigate } from 'react-router-dom'
import { Button, Card, CardContent, CardHeader, CardTitle, FormField, Input } from '@/common/components'
import { useLogin } from '../hooks/use-auth'
import { ApiError } from '@/common/api/api-error'

export function LoginPage() {
  const navigate = useNavigate(); const location = useLocation(); const login = useLogin()
  const [username, setUsername] = useState(''); const [password, setPassword] = useState('')
  const message = login.error instanceof ApiError ? login.error.message : login.error ? 'تعذر تسجيل الدخول. راجع البيانات وحاول مرة أخرى.' : undefined
  const submit = (event: React.FormEvent) => { event.preventDefault(); login.mutate({ username, password }, { onSuccess: (user) => navigate(user.mustChangePassword ? '/identity/me/password' : (location.state as { from?: string } | null)?.from ?? '/platform', { replace: true }) }) }
  return <main className="flex min-h-screen items-center justify-center bg-muted/30 p-4" dir="rtl"><Card className="w-full max-w-md"><CardHeader><CardTitle>تسجيل الدخول إلى PharmaCore</CardTitle><p className="text-xs text-muted-foreground">استخدم حساب النظام. الجلسة تُدار بواسطة Cookie آمنة.</p></CardHeader><CardContent><form className="space-y-4" onSubmit={submit}><FormField label="اسم المستخدم" required><Input value={username} onChange={(event) => setUsername(event.target.value)} autoComplete="username" /></FormField><FormField label="كلمة المرور" required error={message}><Input type="password" value={password} onChange={(event) => setPassword(event.target.value)} autoComplete="current-password" /></FormField><Button className="w-full" type="submit" disabled={login.isPending}>{login.isPending ? 'جاري تسجيل الدخول...' : 'تسجيل الدخول'}</Button></form></CardContent></Card></main>
}
