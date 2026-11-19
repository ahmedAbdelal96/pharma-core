import { useState } from 'react'
import { useLocation, useNavigate } from 'react-router-dom'
import { Button, Card, CardContent, CardHeader, CardTitle, FormField, Input } from '@/common/components'
import { useLogin } from '../hooks/use-auth'
import { ApiError } from '@/common/api/api-error'

export function LoginPage() {
  const navigate = useNavigate(); const location = useLocation(); const login = useLogin()
  const [username, setUsername] = useState(''); const [password, setPassword] = useState('')
  const developmentPreset = import.meta.env.DEV && import.meta.env.VITE_DEV_LOGIN_USERNAME && import.meta.env.VITE_DEV_LOGIN_PASSWORD ? { username: import.meta.env.VITE_DEV_LOGIN_USERNAME, password: import.meta.env.VITE_DEV_LOGIN_PASSWORD } : null
  const message = login.error instanceof ApiError ? login.error.message : login.error ? 'تعذر تسجيل الدخول. راجع البيانات وحاول مرة أخرى.' : undefined
  const submit = (event: React.FormEvent) => { event.preventDefault(); login.mutate({ username, password }, { onSuccess: (user) => navigate(user.mustChangePassword ? '/identity/me/password' : (location.state as { from?: string } | null)?.from ?? '/platform', { replace: true }) }) }
  return <main className="flex min-h-screen items-center justify-center bg-muted/30 p-4" dir="rtl"><Card className="w-full max-w-md"><CardHeader><CardTitle>تسجيل الدخول إلى PharmaCore</CardTitle><p className="text-xs text-muted-foreground">استخدم حساب النظام. الجلسة تُدار بواسطة Cookie آمنة.</p></CardHeader><CardContent><form className="space-y-4" onSubmit={submit}><FormField label="اسم المستخدم" required><Input value={username} onChange={(event) => setUsername(event.target.value)} autoComplete="username" /></FormField><FormField label="كلمة المرور" required error={message}><Input type="password" value={password} onChange={(event) => setPassword(event.target.value)} autoComplete="current-password" /></FormField><Button className="w-full" type="submit" disabled={login.isPending}>{login.isPending ? 'جاري تسجيل الدخول...' : 'تسجيل الدخول'}</Button></form>{developmentPreset ? <section className="mt-5 rounded-lg border border-dashed border-border bg-muted/20 p-3" aria-label="بيانات دخول التطوير"><p className="text-sm font-medium">دخول سريع للتطوير</p><p className="mt-1 text-xs text-muted-foreground">متاح محليًا في مرحلة التطوير فقط.</p><Button className="mt-3 w-full" type="button" variant="outline" disabled={login.isPending} onClick={() => { setUsername(developmentPreset.username); setPassword(developmentPreset.password) }}>استخدام حساب التطوير</Button></section> : null}</CardContent></Card></main>
}
