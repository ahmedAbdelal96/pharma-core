import { useState } from 'react'
import { useLocation, useNavigate } from 'react-router-dom'
import {
  Activity,
  AlertCircle,
  ArrowLeft,
  CheckCircle2,
  Code2,
  Eye,
  EyeOff,
  Lock,
  Pill,
  ShieldCheck,
  Sparkles,
  User,
} from 'lucide-react'
import { Button, Card, CardContent, FormField, Input } from '@/common/components'
import { useLogin } from '../hooks/use-auth'
import { ApiError } from '@/common/api/api-error'

export function LoginPage() {
  const navigate = useNavigate()
  const location = useLocation()
  const login = useLogin()

  const [username, setUsername] = useState('')
  const [password, setPassword] = useState('')
  const [showPassword, setShowPassword] = useState(false)

  const developmentPreset =
    import.meta.env.DEV &&
    import.meta.env.VITE_DEV_LOGIN_USERNAME &&
    import.meta.env.VITE_DEV_LOGIN_PASSWORD
      ? {
          username: import.meta.env.VITE_DEV_LOGIN_USERNAME,
          password: import.meta.env.VITE_DEV_LOGIN_PASSWORD,
        }
      : null

  const errorMessage =
    login.error instanceof ApiError
      ? login.error.message
      : login.error
      ? 'بيانات الدخول غير صحيحة. راجع اسم المستخدم وكلمة المرور وحاول مرة أخرى.'
      : undefined

  const handleSubmit = (event: React.FormEvent) => {
    event.preventDefault()
    login.mutate(
      { username, password },
      {
        onSuccess: (user) => {
          const destination = user.mustChangePassword
            ? '/identity/me/password'
            : (location.state as { from?: string } | null)?.from ?? '/platform'
          navigate(destination, { replace: true })
        },
      }
    )
  }

  return (
    <main className="flex min-h-screen w-full bg-slate-50/80 antialiased" dir="rtl">
      {/* 1. Left/Center Form Side (45% on lg screens) */}
      <div className="flex w-full flex-col justify-between p-6 sm:p-10 lg:w-[45%] lg:p-14 xl:w-[40%]">
        {/* Mobile Header */}
        <div className="flex items-center gap-2.5 lg:hidden">
          <div className="flex size-9 items-center justify-center rounded-xl bg-emerald-600 text-white shadow-xs">
            <Activity className="size-5" />
          </div>
          <div>
            <span className="text-base font-bold tracking-tight text-slate-900">PharmaCore</span>
            <span className="ms-1.5 text-xs text-muted-foreground">منظومة الصيدليات</span>
          </div>
        </div>

        <div className="my-auto mx-auto w-full max-w-sm">
          {/* Card Container */}
          <div className="mb-6 space-y-1.5 text-start">
            <div className="hidden lg:inline-flex size-10 items-center justify-center rounded-xl bg-emerald-600 text-white shadow-xs mb-3">
              <Activity className="size-5.5" />
            </div>
            <h1 className="text-2xl font-extrabold tracking-tight text-slate-900 sm:text-3xl">
              تسجيل الدخول
            </h1>
            <p className="text-sm text-slate-500 leading-relaxed">
              أدخل بيانات حسابك المعتمد لبدء وردية العمل. الجلسة مشفرة وتُدار بأمان.
            </p>
          </div>

          <Card className="border-slate-200/90 bg-white shadow-xs">
            <CardContent className="p-6">
              <form className="space-y-4.5" onSubmit={handleSubmit}>
                {/* Username */}
                <FormField label="اسم المستخدم" required>
                  <div className="relative">
                    <Input
                      value={username}
                      onChange={(e) => setUsername(e.target.value)}
                      autoComplete="username"
                      placeholder="مثال: ahmed.sayed"
                      className="ps-10 text-start"
                      disabled={login.isPending}
                      autoFocus
                    />
                    <div className="pointer-events-none absolute inset-y-0 start-0 flex items-center ps-3 text-slate-400">
                      <User className="size-4" />
                    </div>
                  </div>
                </FormField>

                {/* Password */}
                <FormField label="كلمة المرور" required>
                  <div className="relative">
                    <Input
                      type={showPassword ? 'text' : 'password'}
                      value={password}
                      onChange={(e) => setPassword(e.target.value)}
                      autoComplete="current-password"
                      placeholder="••••••••••••"
                      className="ps-10 pe-10"
                      disabled={login.isPending}
                    />
                    <div className="pointer-events-none absolute inset-y-0 start-0 flex items-center ps-3 text-slate-400">
                      <Lock className="size-4" />
                    </div>
                    <button
                      type="button"
                      onClick={() => setShowPassword(!showPassword)}
                      className="absolute inset-y-0 end-0 flex items-center pe-3 text-slate-400 hover:text-slate-600 transition-colors"
                      tabIndex={-1}
                      title={showPassword ? 'إخفاء كلمة المرور' : 'عرض كلمة المرور'}
                    >
                      {showPassword ? <EyeOff className="size-4" /> : <Eye className="size-4" />}
                    </button>
                  </div>
                </FormField>

                {/* Error Banner */}
                {errorMessage && (
                  <div
                    className="flex items-start gap-2.5 rounded-lg border border-rose-200 bg-rose-50 p-3 text-xs text-rose-800 animate-in fade-in duration-200"
                    role="alert"
                  >
                    <AlertCircle className="size-4 shrink-0 text-rose-600 mt-0.5" />
                    <p className="leading-relaxed font-medium">{errorMessage}</p>
                  </div>
                )}

                {/* Submit Button */}
                <Button
                  className="w-full gap-2 py-2.5 font-bold shadow-xs bg-emerald-600 hover:bg-emerald-700 text-white"
                  type="submit"
                  disabled={login.isPending}
                >
                  {login.isPending ? (
                    'جاري التحقق والاتصال...'
                  ) : (
                    <>
                      <span>تسجيل الدخول للمنظومة</span>
                      <ArrowLeft className="size-4" />
                    </>
                  )}
                </Button>
              </form>

              {/* Fast Dev Switcher */}
              {developmentPreset && (
                <div className="mt-5 rounded-lg border border-dashed border-emerald-300 bg-emerald-50/50 p-3 text-start">
                  <div className="flex items-center justify-between">
                    <span className="flex items-center gap-1.5 text-xs font-semibold text-emerald-900">
                      <Code2 className="size-3.5 text-emerald-600" />
                      وضع التطوير المحلي
                    </span>
                    <span className="rounded bg-emerald-200/60 px-1.5 py-0.5 text-[10px] font-mono text-emerald-800">
                      {developmentPreset.username}
                    </span>
                  </div>
                  <p className="mt-1 text-[11px] text-emerald-700 leading-relaxed">
                    تعبئة بيانات حساب التطوير الافتراضي بنقرة واحدة.
                  </p>
                  <Button
                    className="mt-2.5 w-full text-xs border-emerald-300 text-emerald-800 hover:bg-emerald-100/70"
                    type="button"
                    variant="outline"
                    size="sm"
                    disabled={login.isPending}
                    onClick={() => {
                      setUsername(developmentPreset.username)
                      setPassword(developmentPreset.password)
                    }}
                  >
                    استخدام بيانات حساب المالك
                  </Button>
                </div>
              )}
            </CardContent>
          </Card>
        </div>

        {/* Form Footer */}
        <div className="text-center text-xs text-slate-400">
          PharmaCore Enterprise · نظام تشغيل الصيدليات وإدارة سلاسل الإمداد
        </div>
      </div>

      {/* 2. Right Branded Showcase Side (55% on lg screens, hidden on mobile) */}
      <div className="relative hidden w-[55%] flex-col justify-between overflow-hidden bg-gradient-to-br from-slate-950 via-slate-900 to-emerald-950 p-12 text-white lg:flex xl:w-[60%]">
        {/* Subtle geometric grid background */}
        <div
          className="pointer-events-none absolute inset-0 opacity-[0.04]"
          style={{
            backgroundImage: `radial-gradient(circle at 1px 1px, white 1px, transparent 0)`,
            backgroundSize: '24px 24px',
          }}
        />

        {/* Ambient Top Glow */}
        <div className="pointer-events-none absolute -top-40 -start-40 size-96 rounded-full bg-emerald-500/15 blur-3xl" />
        <div className="pointer-events-none absolute -bottom-40 -end-40 size-96 rounded-full bg-emerald-700/10 blur-3xl" />

        {/* Brand Top Header */}
        <div className="relative z-10 flex items-center gap-3">
          <div className="flex size-11 items-center justify-center rounded-xl bg-emerald-500 text-slate-950 shadow-md">
            <Activity className="size-6 font-bold" />
          </div>
          <div>
            <div className="flex items-center gap-2">
              <span className="text-xl font-extrabold tracking-tight">PharmaCore</span>
              <span className="rounded-full bg-emerald-400/20 px-2 py-0.5 text-[10px] font-semibold text-emerald-300">
                v2.0
              </span>
            </div>
            <p className="text-xs text-slate-400">منظومة الصيدليات ونقاط البيع السريعة</p>
          </div>
        </div>

        {/* Center Presentation Body */}
        <div className="relative z-10 my-auto max-w-lg space-y-6">
          <div className="inline-flex items-center gap-2 rounded-full border border-emerald-500/30 bg-emerald-500/10 px-3 py-1 text-xs font-medium text-emerald-300">
            <Sparkles className="size-3.5" />
            <span>بنية تحتية متطورة لسرعة الكاشير ودقة الجرد</span>
          </div>

          <h2 className="text-3xl font-black leading-snug tracking-tight text-white xl:text-4xl">
            إدارة صيدليتك باحترافية وسرعة فائقة في البيع والمخزون
          </h2>

          <p className="text-sm leading-relaxed text-slate-300">
            واجهة تفاعلية فورية مصممة خصيصاً لضغط ورديات الصيدلية، تدعم ماسحات الباركود، وإدارة التواريخ والتشغيلات، والتقفيل المالي اليومي بدقة كاملة.
          </p>

          {/* Feature Highlights Grid */}
          <div className="grid grid-cols-2 gap-3.5 pt-2">
            <div className="rounded-xl border border-white/10 bg-white/5 p-3.5 backdrop-blur-xs">
              <div className="flex items-center gap-2 text-emerald-400 mb-1">
                <ShieldCheck className="size-4" />
                <span className="text-xs font-bold text-white">جلسات آمنة</span>
              </div>
              <p className="text-[11px] text-slate-400 leading-normal">
                حماية تامة بملفات تعريف ارتباط مشفرة وتتبع فوري للعمليات.
              </p>
            </div>

            <div className="rounded-xl border border-white/10 bg-white/5 p-3.5 backdrop-blur-xs">
              <div className="flex items-center gap-2 text-emerald-400 mb-1">
                <Pill className="size-4" />
                <span className="text-xs font-bold text-white">صلاحيات وتواريخ</span>
              </div>
              <p className="text-[11px] text-slate-400 leading-normal">
                تنبيهات فورية للأصناف المنتهية وقرب الانتهاء والرواكد.
              </p>
            </div>
          </div>
        </div>

        {/* Footer Meta */}
        <div className="relative z-10 flex items-center justify-between border-t border-white/10 pt-4 text-xs text-slate-400">
          <div className="flex items-center gap-2">
            <CheckCircle2 className="size-4 text-emerald-400" />
            <span>الخادم متصل بقاعدة بيانات PostgreSQL</span>
          </div>
          <span className="font-mono text-[11px]">RTL Native Enterprise UI</span>
        </div>
      </div>
    </main>
  )
}
