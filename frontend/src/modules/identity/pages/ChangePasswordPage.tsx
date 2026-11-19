import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import {
  AlertCircle,
  CheckCircle2,
  Eye,
  EyeOff,
  KeyRound,
  Lock,
  Save,
  Shield,
  ShieldAlert,
} from 'lucide-react'
import {
  Button,
  Card,
  CardContent,
  CardHeader,
  CardTitle,
  FormField,
  Input,
  PageHeader,
} from '@/common/components'
import { useChangePassword } from '../hooks/use-auth'

export function ChangePasswordPage() {
  const navigate = useNavigate()
  const mutation = useChangePassword()

  const [currentPassword, setCurrent] = useState('')
  const [newPassword, setNew] = useState('')
  const [confirmPassword, setConfirm] = useState('')

  const [showCurrent, setShowCurrent] = useState(false)
  const [showNew, setShowNew] = useState(false)
  const [showConfirm, setShowConfirm] = useState(false)

  const handleSubmit = (event: React.FormEvent) => {
    event.preventDefault()
    mutation.mutate(
      { currentPassword, newPassword, confirmPassword },
      { onSuccess: () => navigate('/platform') }
    )
  }

  // Password basic strength checks
  const hasMinLength = newPassword.length >= 8
  const hasLettersAndNumbers =
    /[a-zA-Z]/.test(newPassword) && /[0-9]/.test(newPassword)
  const isMatched = newPassword.length > 0 && newPassword === confirmPassword

  return (
    <div className="mx-auto max-w-4xl space-y-6">
      <PageHeader
        title="تغيير كلمة المرور"
        subtitle="تحديث بيانات المرور الخاصة بحسابك لحماية سرية الوصول والمعاملات الصيدلية."
      />

      <div className="grid grid-cols-1 gap-6 lg:grid-cols-12">
        {/* Form Card (7 Cols) */}
        <div className="lg:col-span-7">
          <Card className="border-slate-200/90 bg-white shadow-xs">
            <CardHeader className="border-b border-slate-100 pb-4">
              <div className="flex items-center gap-2 text-emerald-700">
                <KeyRound className="size-5" />
                <CardTitle className="text-base font-bold text-slate-900">
                  إدخال بيانات المرور الجديدة
                </CardTitle>
              </div>
            </CardHeader>
            <CardContent className="p-6">
              <form className="space-y-4.5" onSubmit={handleSubmit}>
                {/* Current Password */}
                <FormField label="كلمة المرور الحالية" required>
                  <div className="relative">
                    <Input
                      type={showCurrent ? 'text' : 'password'}
                      value={currentPassword}
                      onChange={(e) => setCurrent(e.target.value)}
                      autoComplete="current-password"
                      placeholder="••••••••••••"
                      className="ps-10 pe-10"
                      disabled={mutation.isPending}
                      autoFocus
                    />
                    <div className="pointer-events-none absolute inset-y-0 start-0 flex items-center ps-3 text-slate-400">
                      <Lock className="size-4" />
                    </div>
                    <button
                      type="button"
                      onClick={() => setShowCurrent(!showCurrent)}
                      className="absolute inset-y-0 end-0 flex items-center pe-3 text-slate-400 hover:text-slate-600 transition-colors"
                      tabIndex={-1}
                    >
                      {showCurrent ? <EyeOff className="size-4" /> : <Eye className="size-4" />}
                    </button>
                  </div>
                </FormField>

                {/* New Password */}
                <FormField
                  label="كلمة المرور الجديدة"
                  required
                  hint="8 أحرف على الأقل، وتحتوي على حروف وأرقام."
                >
                  <div className="relative">
                    <Input
                      type={showNew ? 'text' : 'password'}
                      value={newPassword}
                      onChange={(e) => setNew(e.target.value)}
                      autoComplete="new-password"
                      placeholder="••••••••••••"
                      className="ps-10 pe-10"
                      disabled={mutation.isPending}
                    />
                    <div className="pointer-events-none absolute inset-y-0 start-0 flex items-center ps-3 text-slate-400">
                      <Lock className="size-4" />
                    </div>
                    <button
                      type="button"
                      onClick={() => setShowNew(!showNew)}
                      className="absolute inset-y-0 end-0 flex items-center pe-3 text-slate-400 hover:text-slate-600 transition-colors"
                      tabIndex={-1}
                    >
                      {showNew ? <EyeOff className="size-4" /> : <Eye className="size-4" />}
                    </button>
                  </div>
                </FormField>

                {/* Confirm Password */}
                <FormField label="تأكيد كلمة المرور الجديدة" required>
                  <div className="relative">
                    <Input
                      type={showConfirm ? 'text' : 'password'}
                      value={confirmPassword}
                      onChange={(e) => setConfirm(e.target.value)}
                      autoComplete="new-password"
                      placeholder="••••••••••••"
                      className="ps-10 pe-10"
                      disabled={mutation.isPending}
                    />
                    <div className="pointer-events-none absolute inset-y-0 start-0 flex items-center ps-3 text-slate-400">
                      <Lock className="size-4" />
                    </div>
                    <button
                      type="button"
                      onClick={() => setShowConfirm(!showConfirm)}
                      className="absolute inset-y-0 end-0 flex items-center pe-3 text-slate-400 hover:text-slate-600 transition-colors"
                      tabIndex={-1}
                    >
                      {showConfirm ? <EyeOff className="size-4" /> : <Eye className="size-4" />}
                    </button>
                  </div>
                </FormField>

                {/* Error Banner */}
                {mutation.isError && (
                  <div
                    className="flex items-start gap-2.5 rounded-lg border border-rose-200 bg-rose-50 p-3 text-xs text-rose-800 animate-in fade-in duration-200"
                    role="alert"
                  >
                    <AlertCircle className="size-4 shrink-0 text-rose-600 mt-0.5" />
                    <p className="leading-relaxed font-medium">
                      تعذر تغيير كلمة المرور. تأكد من إدخال كلمة المرور الحالية بشكل صحيح وتطابق كلمتي المرور الجديدتين وقوتهما.
                    </p>
                  </div>
                )}

                {/* Action Button */}
                <div className="pt-2">
                  <Button
                    className="w-full gap-2 py-2.5 font-bold shadow-xs bg-emerald-600 hover:bg-emerald-700 text-white"
                    type="submit"
                    disabled={mutation.isPending}
                  >
                    {mutation.isPending ? (
                      'جاري الحفظ والتشفير...'
                    ) : (
                      <>
                        <Save className="size-4" />
                        <span>حفظ واعتماد كلمة المرور</span>
                      </>
                    )}
                  </Button>
                </div>
              </form>
            </CardContent>
          </Card>
        </div>

        {/* Informative Security Tips Card (5 Cols) */}
        <div className="space-y-4 lg:col-span-5">
          <Card className="border-slate-200/90 bg-white shadow-xs">
            <CardHeader className="border-b border-slate-100 pb-3">
              <div className="flex items-center gap-2 text-slate-900 font-bold text-sm">
                <Shield className="size-4 text-emerald-600" />
                <span>إرشادات أمان الحساب</span>
              </div>
            </CardHeader>
            <CardContent className="space-y-3 p-5 text-xs">
              <div className="flex items-start gap-2">
                <CheckCircle2
                  className={`size-4 shrink-0 mt-0.5 ${
                    hasMinLength ? 'text-emerald-600' : 'text-slate-300'
                  }`}
                />
                <span className={hasMinLength ? 'text-slate-800 font-medium' : 'text-slate-500'}>
                  الطول لا يقل عن 8 خانات كحد أدنى.
                </span>
              </div>

              <div className="flex items-start gap-2">
                <CheckCircle2
                  className={`size-4 shrink-0 mt-0.5 ${
                    hasLettersAndNumbers ? 'text-emerald-600' : 'text-slate-300'
                  }`}
                />
                <span className={hasLettersAndNumbers ? 'text-slate-800 font-medium' : 'text-slate-500'}>
                  مزيج من الحروف الإنجليزية والأرقام.
                </span>
              </div>

              <div className="flex items-start gap-2">
                <CheckCircle2
                  className={`size-4 shrink-0 mt-0.5 ${
                    isMatched ? 'text-emerald-600' : 'text-slate-300'
                  }`}
                />
                <span className={isMatched ? 'text-slate-800 font-medium' : 'text-slate-500'}>
                  تطابق حقل التأكيد مع كلمة المرور الجديدة.
                </span>
              </div>

              <div className="mt-4 rounded-lg border border-amber-200 bg-amber-50/70 p-3 text-amber-900 leading-relaxed">
                <div className="flex items-center gap-1.5 font-bold mb-1">
                  <ShieldAlert className="size-3.5 text-amber-700" />
                  <span>تنبيه أمان الجلسات</span>
                </div>
                سيؤدي حفظ كلمة المرور الجديدة إلى إنهاء كافة الجلسات النشطة لحسابك على الأجهزة ونقاط البيع الأخرى لحمايتك.
              </div>
            </CardContent>
          </Card>
        </div>
      </div>
    </div>
  )
}
