import { cloneElement, isValidElement, useId, type ReactNode } from 'react'
import { AlertCircle } from 'lucide-react'
import { cn } from '@/common/utils/cn'

export interface FormFieldProps {
  readonly label: string
  readonly required?: boolean
  readonly error?: string
  readonly hint?: string
  readonly children: ReactNode
  readonly id?: string
  readonly htmlFor?: string
  readonly className?: string
}

/**
 * Accessible Form Field wrapper for PharmaCore.
 * Automatically links label, input ID, helper hint, and validation error via ARIA attributes.
 */
export function FormField({
  label,
  required = false,
  error,
  hint,
  children,
  id: propId,
  htmlFor,
  className,
}: FormFieldProps) {
  const generatedId = useId()
  const fieldId = htmlFor ?? propId ?? generatedId
  const hintId = hint ? `${fieldId}-hint` : undefined
  const errorId = error ? `${fieldId}-error` : undefined

  const describedBy = [errorId, hintId].filter(Boolean).join(' ') || undefined

  // Pass accessible props to child input/combobox if appropriate
  let renderedChild = children
  if (isValidElement(renderedChild)) {
    const childProps = renderedChild.props as Record<string, unknown>
    renderedChild = cloneElement(renderedChild, {
      id: childProps.id ?? fieldId,
      'aria-invalid': error ? true : childProps['aria-invalid'],
      'aria-describedby': childProps['aria-describedby'] ?? describedBy,
      'aria-required': required ? true : childProps['aria-required'],
    } as Record<string, unknown>)
  }

  return (
    <div className={cn('flex flex-col space-y-1.5 w-full', className)}>
      <label
        htmlFor={fieldId}
        className="flex items-center gap-1 text-xs font-semibold text-foreground/90 select-none"
      >
        <span>{label}</span>
        {required && (
          <span className="text-destructive font-bold" aria-hidden="true">
            *
          </span>
        )}
      </label>

      {renderedChild}

      {hint && !error && (
        <p id={hintId} className="text-[11px] text-muted-foreground">
          {hint}
        </p>
      )}

      {error && (
        <div
          id={errorId}
          role="alert"
          className="flex items-center gap-1 text-xs text-destructive font-medium animate-in fade-in"
        >
          <AlertCircle className="size-3.5 shrink-0" aria-hidden="true" />
          <span>{error}</span>
        </div>
      )}
    </div>
  )
}
