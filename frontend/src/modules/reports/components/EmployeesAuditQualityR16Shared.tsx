import { Link } from 'react-router-dom'
import { ArrowUpRight } from 'lucide-react'
import type { R16Action } from '../types/employees-audit-quality-r16.types'
import { r9Money, r9Number } from './SalesR9Shared'

export const maskedMoney = (value: string | null) =>
  value == null ? 'محجوب بالصلاحية' : r9Money(value)
export const maskedNumber = (value: number | null) =>
  value == null ? 'محجوب بالصلاحية' : r9Number(value)

export function R16Actions({ actions }: { actions: R16Action[] }) {
  return <span className="flex flex-wrap gap-2">
    {actions.map(action => <Link key={`${action.kind}-${action.path}`} to={action.path}
      className="inline-flex items-center gap-1 font-semibold text-primary hover:underline">
      {action.labelAr}<ArrowUpRight className="size-3.5" /></Link>)}
  </span>
}

export function R16Basis({ text }: { text: string }) {
  return <p className="rounded-md border bg-muted/40 px-3 py-2 text-xs text-muted-foreground">{text}</p>
}
