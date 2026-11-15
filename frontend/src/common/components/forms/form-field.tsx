import type { ReactNode } from 'react'
import { AlertCircle } from 'lucide-react'
import { cn } from '@/common/utils/cn'

export interface FormFieldProps {
  readonly label: string
  readonly required?: boolean
  readonly error?: string
  readonly hint?: string
  readonly children: ReactNode
  readonly htmlFor?: string
  readonly className?: string
}

/**
 * Accessible Form Field wrapper.
 * Displays label, required asterisk, input control, helper hint, and validation error.
 */
export function FormField({
  label,
  required,
  error,
  hint,
  children,
  htmlFor,
  className,
}: FormFieldProps) {
  return (
    <div className={cn('flex flex-col space-y-1.5 w-full', className)}>
      <label
        htmlFor={htmlFor}
        className="flex items-center gap-1 text-xs font-semibold text-slate-700 select-none"
      >
        <span>{label}</span>
        {required && <span className="text-red-500 font-bold" aria-hidden="true">*</span>}
      </label>

      {children}

      {hint && !error && <p className="text-[11px] text-slate-400">{hint}</p>}

      {error && (
        <div className="flex items-center gap-1 text-xs text-red-600 font-medium animate-in fade-in">
          <AlertCircle className="size-3.5 shrink-0" aria-hidden="true" />
          <span>{error}</span>
        </div>
      )}
    </div>
  )
}
