import { Link } from 'react-router-dom'
import { Button, Card, CardContent, PageHeader } from '@/common/components'
export function ForbiddenPage() { return <div className="space-y-5"><PageHeader title="لا تملك الصلاحية" subtitle="هذا الإجراء غير متاح للدور الحالي." /><Card><CardContent className="space-y-4"><p className="text-sm">لو تعتقد أن الصلاحية ناقصة، تواصل مع مسؤول النظام بدلًا من مشاركة بيانات الدخول.</p><Button asChild><Link to="/platform">العودة للمنصة</Link></Button></CardContent></Card></div> }
